import { afterRenderEffect, Component, computed, inject, OnDestroy, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiClient } from '../api/api-client';
import { ApiError, apiMessage, firstFieldError } from '../api/api-error';
import { CheckResult, MatchedItem } from '../api/models';
import { CapturedBag, releaseBag, toUpload } from '../camera/camera.service';
import { CompareView } from '../camera/compare-view';
import { PhotoCapture } from '../camera/photo-capture';
import { PhotoPreviews } from '../camera/photo-previews';
import { revokeUrls } from '../camera/photo-tools';
import { CollectionBrowseState } from '../collection/collection-browse-state';
import { ItemFields } from '../collection/item-fields';
import { ItemForm } from '../collection/item-form';
import { Message, say } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';
import { PhotoPlaceholder } from '../shared/photo-placeholder';
import { TierBadge } from '../shared/tier-badge';

type Step = 'photo' | 'name' | 'checking' | 'results' | 'compare' | 'details' | 'morePhoto' | 'photosFailed' | 'duplicate';

/** The flow of requirements §6.1: photo (optional) → name → check → compare → decide → details. */
@Component({
  selector: 'app-add-item',
  imports: [RouterLink, CompareView, ErrorMessage, ItemFields, LoadingIndicator, PhotoCapture, PhotoPlaceholder, TierBadge, TPipe],
  templateUrl: './add-item.html',
  styleUrl: './add-item.css',
})
export class AddItem implements OnDestroy {
  private readonly api = inject(ApiClient);
  private readonly previews = inject(PhotoPreviews);
  private readonly state = inject(CollectionBrowseState);
  private readonly router = inject(Router);

  protected readonly step = signal<Step>('photo');
  protected readonly bag = signal<CapturedBag | null>(null);
  /** Photos beyond the first one: not part of the check, uploaded after the item is saved. */
  protected readonly morePhotos = signal<CapturedBag[]>([]);
  protected readonly name = signal('');
  protected readonly check = signal<CheckResult | null>(null);
  protected readonly comparing = signal<MatchedItem | null>(null);
  protected readonly duplicateOf = signal<MatchedItem | null>(null);
  protected readonly form = signal(ItemForm.empty());
  protected readonly error = signal<Message | null>(null);
  protected readonly busy = signal(false);

  /** Cut-outs of photos already sent, in upload order; the item page shows them while the server works. */
  private kept: string[] = [];
  private savedItemId = '';
  private shownStep: Step = 'photo';

  protected readonly canCheck = computed(() => this.bag() !== null || this.name().trim() !== '');

  protected readonly title = computed(() => {
    switch (this.step()) {
      case 'results':
      case 'checking':
        return 'add.titleCheck';
      case 'compare':
        return 'add.titleCompare';
      case 'details':
        return 'add.titleDetails';
      case 'morePhoto':
        return 'add.titleMorePhoto';
      case 'photosFailed':
        return 'add.titlePhotosFailed';
      case 'duplicate':
        return 'add.titleDuplicate';
      default:
        return 'add.titleAdd';
    }
  });

  constructor() {
    // Each step starts at the top of the page.
    afterRenderEffect(() => {
      const step = this.step();
      if (step !== this.shownStep) {
        this.shownStep = step;
        window.scrollTo({ top: 0, behavior: 'instant' });
      }
    });
  }

  ngOnDestroy(): void {
    this.releasePhotos();
    // Only left over when the page is closed before the item page took them over.
    revokeUrls(...this.kept);
    this.kept = [];
  }

  protected onPhotoCaptured(bag: CapturedBag): void {
    this.releasePhoto();
    this.bag.set(bag);
    this.check.set(null);
    this.step.set('name');
  }

  protected skipPhoto(): void {
    // "Skip" also drops a photo chosen before.
    this.releasePhoto();
    this.check.set(null);
    this.step.set('name');
  }

  protected changePhoto(): void {
    this.error.set(null);
    this.step.set('photo');
  }

  protected backToName(): void {
    // A changed photo or name needs a new check.
    this.check.set(null);
    this.error.set(null);
    this.step.set('name');
  }

  protected async runCheck(): Promise<void> {
    this.error.set(null);
    this.step.set('checking');
    const bag = this.bag();
    try {
      this.check.set(await this.api.check(bag ? toUpload(bag) : null, this.name()));
      this.step.set('results');
    } catch (e) {
      this.error.set(firstFieldError(e) ?? apiMessage(e));
      this.step.set('name');
    }
  }

  protected compare(candidate: MatchedItem): void {
    this.error.set(null);
    this.comparing.set(candidate);
    this.step.set('compare');
  }

  protected async markDuplicate(item: MatchedItem | null): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.api.decide(this.check()!.checkId, 'Duplicate', item?.itemId ?? null);
      this.duplicateOf.set(item);
      this.step.set('duplicate');
    } catch (e) {
      this.error.set(apiMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async markNew(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      // Recorded now, in case the details are never saved (FR-30).
      await this.api.decide(this.check()!.checkId, 'New');
      this.startDetails();
    } catch (e) {
      this.error.set(apiMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected saveWithoutCheck(): void {
    this.check.set(null);
    this.startDetails();
  }

  protected addMorePhoto(photo: CapturedBag): void {
    this.morePhotos.update((photos) => [...photos, photo]);
    this.step.set('details');
  }

  protected removePhoto(photo: CapturedBag): void {
    this.morePhotos.update((photos) => photos.filter((p) => p !== photo));
    releaseBag(photo);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    if (!form.validate()) {
      return;
    }
    this.error.set(null);
    const bag = this.bag();
    // The name is optional only for a bag with a photo; otherwise nothing would identify it.
    if (bag === null && form.value('name').trim() === '') {
      form.addError('name', say('add.nameRequired'));
      return;
    }

    this.busy.set(true);
    try {
      // After a check the server already has the photo; otherwise it comes along now.
      const check = this.check();
      const item = check
        ? await this.api.createItem(form.toInput(), null, check.checkId)
        : await this.api.createItem(form.toInput(), bag ? toUpload(bag) : null);
      this.savedItemId = item.id;
      this.state.clear();
      if (bag) {
        this.keepCutOut(bag);
        this.bag.set(null);
      }
    } catch (e) {
      const message = apiMessage(e);
      const errors = (e as ApiError).fieldErrors();
      this.error.set(errors['checkId']?.[0] ?? message);
      form.showServerErrors(e as ApiError);
      return;
    } finally {
      this.busy.set(false);
    }

    await this.uploadMorePhotos();
  }

  /** Adds the further photos to the saved item, one by one to keep their order. */
  protected async uploadMorePhotos(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      while (this.morePhotos().length > 0) {
        const sent = this.morePhotos()[0];
        await this.api.addPhoto(this.savedItemId, toUpload(sent), null);
        // Gone from the list at once: "Try again" must not send it a second time.
        this.morePhotos.update((photos) => photos.slice(1));
        this.keepCutOut(sent);
      }
      this.openSaved();
    } catch (e) {
      // The item exists now: going back to its form would create it a second time.
      this.error.set(firstFieldError(e) ?? apiMessage(e));
      this.step.set('photosFailed');
    } finally {
      this.busy.set(false);
    }
  }

  protected openSaved(): void {
    this.releasePhotos();
    this.previews.set(this.savedItemId, this.kept);
    this.kept = [];
    void this.router.navigateByUrl(`/items/${this.savedItemId}`);
  }

  protected reset(): void {
    this.releasePhotos();
    this.name.set('');
    this.check.set(null);
    this.comparing.set(null);
    this.duplicateOf.set(null);
    this.error.set(null);
    this.step.set('photo');
  }

  private startDetails(): void {
    this.form.set(ItemForm.empty(this.name().trim()));
    this.error.set(null);
    this.step.set('details');
  }

  /** Frees all of a sent photo's URLs but the cut-out, which the item page still shows. */
  private keepCutOut(photo: CapturedBag): void {
    this.kept.push(photo.cutOutUrl);
    revokeUrls(photo.photoUrl, photo.compareUrl === photo.cutOutUrl ? null : photo.compareUrl);
  }

  private releasePhoto(): void {
    releaseBag(this.bag());
    this.bag.set(null);
  }

  private releasePhotos(): void {
    this.releasePhoto();
    this.morePhotos().forEach(releaseBag);
    this.morePhotos.set([]);
  }
}
