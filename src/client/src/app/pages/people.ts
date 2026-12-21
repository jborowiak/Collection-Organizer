import { Component, inject, signal } from '@angular/core';
import { ApiClient } from '../api/api-client';
import { apiMessage, firstFieldError } from '../api/api-error';
import { PersonSummary } from '../api/models';
import { Message } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ConfirmDialog } from '../shared/confirm-dialog';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';

/** The choices of the "From" field: rename them, or remove those no item is connected to (FR-09). */
@Component({
  selector: 'app-people',
  imports: [ConfirmDialog, ErrorMessage, LoadingIndicator, TPipe],
  template: `
    <h1>{{ 'people.title' | t }}</h1>
    <p class="intro">{{ 'people.intro' | t }}</p>

    @if (actionError(); as actionError) {
      <app-error-message [message]="actionError" />
    }

    @if (loadError(); as loadError) {
      <app-error-message [message]="loadError" [retryable]="true" (retry)="load()" />
    } @else if (people(); as people) {
      @if (people.length === 0) {
        <p class="empty">{{ 'people.empty' | t }}</p>
      } @else {
        <ul class="people">
          @for (person of people; track person.id) {
            <li>
              @if (editing() === person.id) {
                <form class="edit" (submit)="save($event)">
                  <label class="visually-hidden" for="person-name">{{ 'fields.name' | t }}</label>
                  <input id="person-name" class="form-control" maxlength="200" autocomplete="off"
                         [value]="name()" (input)="name.set($any($event.target).value)" />
                  <div class="buttons">
                    <button type="button" class="btn btn-outline-secondary" [disabled]="busy()" (click)="cancelEdit()">{{ 'common.cancel' | t }}</button>
                    <button type="submit" class="btn btn-primary" [disabled]="busy() || name().trim() === ''">{{ 'common.save' | t }}</button>
                  </div>
                </form>
              } @else {
                <div class="who">
                  <span class="name">{{ person.name }}</span>
                  <span class="count">{{ used(person.itemCount) | t: { count: person.itemCount } }}</span>
                </div>
                <div class="buttons">
                  <button type="button" class="btn btn-outline-primary" [attr.aria-label]="'people.editPerson' | t: { name: person.name }"
                          (click)="startEdit(person)">{{ 'common.edit' | t }}</button>
                  <button type="button" class="btn btn-outline-danger" [attr.aria-label]="'people.removePerson' | t: { name: person.name }"
                          [disabled]="person.itemCount > 0" (click)="toDelete.set(person)">{{ 'common.remove' | t }}</button>
                </div>
              }
            </li>
          }
        </ul>
        @if (anyUsed()) {
          <p class="hint">{{ 'people.hint' | t }}</p>
        }
      }
    } @else {
      <app-loading-indicator text="people.loading" />
    }

    <app-confirm-dialog [visible]="toDelete() !== null" [busy]="busy()" [title]="'people.confirm' | t"
                        [message]="'people.confirmText' | t: { name: toDelete()?.name ?? '' }" [confirmText]="'common.remove' | t"
                        (confirmed)="delete()" (cancelled)="toDelete.set(null)" />
  `,
  styles: `
    :host {
      display: contents;
    }

    .intro,
    .hint,
    .empty {
      color: var(--sb-muted);
    }

    .hint {
      margin-top: 0.75rem;
      font-size: 0.9rem;
    }

    .people {
      list-style: none;
      padding: 0;
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
    }

    .people li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      padding: 0.6rem 0.75rem;
      border: 1px solid var(--sb-border);
      border-radius: 0.6rem;
      background: #fff;
    }

    .who {
      display: flex;
      flex-direction: column;
      min-width: 0;
      flex: 1;
    }

    .name {
      font-weight: 600;
      overflow-wrap: anywhere;
    }

    .count {
      font-size: 0.85rem;
      color: var(--sb-muted);
    }

    .buttons {
      display: flex;
      gap: 0.5rem;
    }

    .buttons .btn {
      min-height: 2.75rem;
    }

    .edit {
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
      width: 100%;
    }

    .edit .buttons {
      justify-content: flex-end;
    }
  `,
})
export class People {
  private readonly api = inject(ApiClient);

  protected readonly people = signal<PersonSummary[] | null>(null);
  protected readonly loadError = signal<Message | null>(null);
  protected readonly actionError = signal<Message | null>(null);
  protected readonly editing = signal<string | null>(null);
  protected readonly name = signal('');
  protected readonly toDelete = signal<PersonSummary | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    void this.load();
  }

  protected anyUsed(): boolean {
    return (this.people() ?? []).some((p) => p.itemCount > 0);
  }

  /** A key of the translation files, for the number of bags. */
  protected used(count: number): string {
    return count === 0 ? 'people.noBags' : 'people.bags';
  }

  protected async load(): Promise<void> {
    this.loadError.set(null);
    try {
      this.people.set(await this.api.listPeople());
    } catch (e) {
      this.loadError.set(apiMessage(e));
    }
  }

  protected startEdit(person: PersonSummary): void {
    this.editing.set(person.id);
    this.name.set(person.name);
    this.actionError.set(null);
  }

  protected cancelEdit(): void {
    this.editing.set(null);
    this.actionError.set(null);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.name().trim() === '') {
      return;
    }
    this.busy.set(true);
    this.actionError.set(null);
    try {
      await this.api.renamePerson(this.editing()!, this.name().trim());
      this.editing.set(null);
      await this.load();
    } catch (e) {
      this.actionError.set(firstFieldError(e) ?? apiMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async delete(): Promise<void> {
    this.busy.set(true);
    this.actionError.set(null);
    try {
      await this.api.deletePerson(this.toDelete()!.id);
    } catch (e) {
      this.actionError.set(apiMessage(e));
    } finally {
      this.busy.set(false);
      this.toDelete.set(null);
    }

    // Also after a refusal: the list may be out of date.
    await this.load();
  }
}

