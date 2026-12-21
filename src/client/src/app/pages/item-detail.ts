import { Component, computed, effect, inject, input, OnDestroy, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { ApiClient } from '../api/api-client';
import { ApiError, apiMessage, firstFieldError } from '../api/api-error';
import { ItemDetails, PhotoDetails, PhotoSide } from '../api/models';
import { CapturedBag, releaseBag, toUpload } from '../camera/camera.service';
import { PhotoCapture } from '../camera/photo-capture';
import { PhotoPreviews } from '../camera/photo-previews';
import { CollectionBrowseState } from '../collection/collection-browse-state';
import { ItemFields } from '../collection/item-fields';
import { ItemForm } from '../collection/item-form';
import { CountryList } from '../countries/country-list';
import { I18n } from '../i18n/i18n';
import { Message } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ConfirmDialog } from '../shared/confirm-dialog';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';
import { PhotoPlaceholder } from '../shared/photo-placeholder';
import { PhotoViewer } from '../shared/photo-viewer';

@Component({
  selector: 'app-item-detail',
  imports: [RouterLink, ConfirmDialog, ErrorMessage, ItemFields, LoadingIndicator, PhotoCapture, PhotoPlaceholder, PhotoViewer, TPipe],
  templateUrl: './item-detail.html',
  styleUrl: './item-detail.css',
})
export class ItemDetail implements OnDestroy {
  /** From the address (`/items/:id`). */
  readonly id = input.required<string>();

  protected readonly api = inject(ApiClient);
  protected readonly state = inject(CollectionBrowseState);
  private readonly previews = inject(PhotoPreviews);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18n);

  protected readonly item = signal<ItemDetails | null>(null);
  protected readonly notFound = signal(false);
  protected readonly loadError = signal<Message | null>(null);
  protected readonly actionError = signal<Message | null>(null);

  protected readonly form = signal<ItemForm | null>(null);
  protected readonly saveError = signal<Message | null>(null);
  protected readonly saving = signal(false);

  protected readonly confirmDelete = signal(false);
  protected readonly photoToDelete = signal<PhotoDetails | null>(null);
  protected readonly deleting = signal(false);
  protected readonly viewerIndex = signal<number | null>(null);

  /** `label` is a key of the translation files. */
  protected readonly sideChoices: readonly { side: PhotoSide | null; label: string }[] = [
    { side: 'Front', label: 'item.front' },
    { side: 'Back', label: 'item.back' },
    { side: 'Other', label: 'item.sideOther' },
    { side: null, label: 'item.notSet' },
  ];
  protected readonly addingPhoto = signal(false);
  protected readonly newPhoto = signal<CapturedBag | null>(null);
  protected readonly newSide = signal<PhotoSide | null>(null);
  protected readonly addPhotoError = signal<Message | null>(null);
  protected readonly uploading = signal(false);

  protected readonly originals = computed(() => this.item()?.photos.map((p) => p.originalUrl) ?? []);

  protected readonly details = computed(() => {
    const item = this.item();
    if (!item) {
      return [];
    }
    // Label keys of the translation files, and values.
    return [
      ['fields.description', item.description],
      ['fields.from', item.from],
      ['fields.country', CountryList.name(item.countryCode, this.i18n.language())],
      ['fields.city', item.city],
      ['fields.year', item.yearAcquired == null ? null : String(item.yearAcquired)],
      ['fields.tags', item.tags],
      ['fields.added', this.i18n.date(item.createdAt)],
    ].filter((d): d is [string, string] => d[1] != null && d[1].trim() !== '');
  });

  constructor() {
    const title = inject(Title);
    effect(() => {
      const name = this.item()?.name;
      title.setTitle(name === undefined ? this.i18n.t('titles.itemLoading') : this.i18n.t('titles.item', { name }));
    });
    effect(() => {
      this.id();
      untracked(() => void this.load());
    });
  }

  ngOnDestroy(): void {
    this.previews.release(this.id());
    this.cancelAddPhoto();
  }

  protected async savePhoto(): Promise<void> {
    this.uploading.set(true);
    this.addPhotoError.set(null);
    try {
      this.item.set(await this.api.addPhoto(this.id(), toUpload(this.newPhoto()!), this.newSide()));
      // The item's thumbnail may change, so the list loads again.
      this.state.clear();
      this.cancelAddPhoto();
    } catch (e) {
      this.addPhotoError.set(firstFieldError(e) ?? apiMessage(e));
    } finally {
      this.uploading.set(false);
    }
  }

  protected cancelAddPhoto(): void {
    releaseBag(this.newPhoto());
    this.newPhoto.set(null);
    this.newSide.set(null);
    this.addPhotoError.set(null);
    this.addingPhoto.set(false);
  }

  /** Until the server has made its own cut-out, show the one the browser made (never the original with its background). */
  protected shownUrl(photo: PhotoDetails, index: number): string {
    const cutOut = photo.uprightUrl ?? photo.normalizedUrl;
    if (cutOut) {
      return cutOut;
    }
    const preview = photo.status === 'Pending' ? this.previews.get(this.id(), index) : null;
    return preview ?? photo.originalUrl;
  }

  /** A key of the translation files. */
  protected sideText(side: PhotoSide | null): string {
    switch (side) {
      case 'Front':
        return 'item.front';
      case 'Back':
        return 'item.back';
      case 'Other':
        return 'item.otherSide';
      default:
        return 'item.photo';
    }
  }

  protected async load(): Promise<void> {
    this.loadError.set(null);
    this.notFound.set(false);
    try {
      const item = await this.api.getItem(this.id());
      this.item.set(item);
      this.notFound.set(item === null);
    } catch (e) {
      this.loadError.set(apiMessage(e));
    }
  }

  protected startEdit(): void {
    this.form.set(ItemForm.of(this.item()!));
    this.saveError.set(null);
    this.actionError.set(null);
  }

  protected cancelEdit(): void {
    this.form.set(null);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form()!;
    if (!form.validate()) {
      return;
    }
    this.saving.set(true);
    this.saveError.set(null);
    try {
      const item = await this.api.updateItem(this.id(), form.toInput());
      this.item.set(item);
      this.showInList(item);
      this.form.set(null);
    } catch (e) {
      this.saveError.set(apiMessage(e));
      form.showServerErrors(e as ApiError);
    } finally {
      this.saving.set(false);
    }
  }

  protected async deleteItem(): Promise<void> {
    this.deleting.set(true);
    try {
      await this.api.deleteItem(this.id());
      const items = this.state.items();
      if (items.some((i) => i.id === this.id())) {
        this.state.items.set(items.filter((i) => i.id !== this.id()));
        this.state.total.update((t) => (t === null ? t : t - 1));
      }
      void this.router.navigateByUrl('/collection');
    } catch (e) {
      this.actionError.set(apiMessage(e));
      this.confirmDelete.set(false);
    } finally {
      this.deleting.set(false);
    }
  }

  protected async deletePhoto(): Promise<void> {
    this.deleting.set(true);
    try {
      await this.api.deletePhoto(this.photoToDelete()!.id);
      // The item's thumbnail may change, so the list loads again.
      this.state.clear();
      this.photoToDelete.set(null);
      await this.load();
    } catch (e) {
      this.actionError.set(apiMessage(e));
      this.photoToDelete.set(null);
    } finally {
      this.deleting.set(false);
    }
  }

  /** Shows the new name in the kept list, so "back" does not show the old one. */
  private showInList(item: ItemDetails): void {
    this.state.items.update((items) => items.map((i) => (i.id === item.id ? { ...i, name: item.name } : i)));
  }
}

