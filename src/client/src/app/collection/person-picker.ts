import { Component, computed, inject, input, output, signal } from '@angular/core';
import { ApiClient } from '../api/api-client';
import { ApiError } from '../api/api-error';
import { PersonSummary } from '../api/models';
import { TPipe } from '../i18n/t.pipe';

let nextListId = 0;

/**
 * The "From" field (FR-08): pick a person from the list, or just type a new name; it joins the list
 * when the item is saved.
 */
@Component({
  selector: 'app-person-picker',
  imports: [TPipe],
  template: `
    <div class="picker">
      <div class="control">
        <input [id]="inputId()" type="text" class="form-control" [class]="cssClass()" [value]="value()"
               role="combobox" [attr.aria-expanded]="open() ? 'true' : 'false'" [attr.aria-controls]="listId"
               autocomplete="off" maxlength="200" [placeholder]="'person.placeholder' | t"
               (input)="onInput($event)" (focus)="open.set(true)" (click)="open.set(true)" (blur)="close()"
               (keydown.escape)="close()" />
        <button type="button" class="toggle" tabindex="-1" [attr.aria-label]="'person.show' | t"
                (mousedown)="$event.preventDefault()" (click)="open.set(!open())">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7 9.5 12 15l5-5.5z" /></svg>
        </button>
      </div>

      @if (open() && (matches().length > 0 || isNew())) {
        <!-- Keeping the focus on the input, so that the list does not close before the tap arrives. -->
        <ul class="options" [id]="listId" role="listbox" (mousedown)="$event.preventDefault()">
          @for (person of matches(); track person.id) {
            <li role="option" [attr.aria-selected]="isChosen(person) ? 'true' : 'false'">
              <button type="button" tabindex="-1" [class.chosen]="isChosen(person)" (click)="choose(person.name)">{{ person.name }}</button>
            </li>
          }
        </ul>
      }

      @if (isNew()) {
        <div class="form-text">{{ 'person.willBeAdded' | t: { name: text() } }}</div>
      }
      @if (error()) {
        <div class="form-text">{{ 'person.listFailed' | t }}</div>
      }
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .picker {
      position: relative;
    }

    .control {
      position: relative;
    }

    .control input {
      padding-right: 3rem;
    }

    .toggle {
      position: absolute;
      top: 0;
      right: 0;
      bottom: 0;
      width: 2.75rem;
      display: flex;
      align-items: center;
      justify-content: center;
      border: 0;
      background: transparent;
      color: var(--sb-muted);
    }

    .toggle svg {
      width: 1.5rem;
      height: 1.5rem;
      fill: currentColor;
    }

    /* Part of the page rather than floating over it, so that the phone's keyboard cannot hide it unreachably. */
    .options {
      max-height: 13rem;
      overflow-y: auto;
      margin: 0.25rem 0 0;
      padding: 0.25rem 0;
      list-style: none;
      border: 1px solid var(--sb-border);
      border-radius: 0.5rem;
      background: #fff;
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.1);
    }

    .options button {
      display: block;
      width: 100%;
      min-height: 2.75rem;
      padding: 0.4rem 0.9rem;
      border: 0;
      background: transparent;
      text-align: left;
      overflow-wrap: anywhere;
    }

    .options button:hover,
    .options button.chosen {
      background: #e7f0f0;
    }

    .options button.chosen {
      font-weight: 600;
    }
  `,
})
export class PersonPicker {
  readonly inputId = input.required<string>();
  readonly value = input.required<string>();
  /** The validation classes of the field ("valid", "modified", "invalid"). */
  readonly cssClass = input('');
  readonly valueChange = output<string>();

  protected readonly listId = 'people-' + nextListId++;
  protected readonly open = signal(false);
  // Typing narrows the list; opening it again shows everyone.
  private readonly typing = signal(false);
  private readonly people = signal<PersonSummary[] | null>(null);
  protected readonly error = signal(false);

  protected readonly text = computed(() => this.value().trim());

  protected readonly matches = computed(() => {
    const people = this.people();
    if (people === null) {
      return [];
    }
    const text = this.text().toLowerCase();
    return !this.typing() || text.length === 0 ? people : people.filter((p) => p.name.toLowerCase().includes(text));
  });

  protected readonly isNew = computed(() => {
    const people = this.people();
    return people !== null && this.text().length > 0 && !people.some((p) => this.isChosen(p));
  });

  constructor() {
    void this.load(inject(ApiClient));
  }

  protected isChosen(person: PersonSummary): boolean {
    return person.name.toLowerCase() === this.text().toLowerCase();
  }

  protected close(): void {
    this.open.set(false);
    this.typing.set(false);
  }

  protected onInput(event: Event): void {
    this.typing.set(true);
    this.open.set(true);
    this.valueChange.emit((event.target as HTMLInputElement).value);
  }

  protected choose(name: string): void {
    this.valueChange.emit(name);
    this.close();
  }

  private async load(api: ApiClient): Promise<void> {
    try {
      this.people.set(await api.listPeople());
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e;
      }
      this.error.set(true);
    }
  }
}
