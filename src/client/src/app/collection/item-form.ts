import { signal, WritableSignal } from '@angular/core';
import { ApiError } from '../api/api-error';
import { ItemDetails, ItemInput } from '../api/models';
import { Message, say } from '../i18n/message';

const SHORT = 200;
const LONG = 4000;
const YEAR_MIN = 1800;
const YEAR_MAX = 9999;

export type ItemField = 'name' | 'description' | 'countryCode' | 'city' | 'yearAcquired' | 'tags' | 'from';

const FIELDS: readonly ItemField[] = ['name', 'description', 'countryCode', 'city', 'yearAcquired', 'tags', 'from'];

/** The longest text each field takes; the limits repeat the API's, so most mistakes show before saving. */
const MAX_LENGTH: Partial<Record<ItemField, number>> = {
  name: SHORT,
  description: LONG,
  city: SHORT,
  tags: LONG,
  from: SHORT,
};

interface FieldState {
  /** The text as entered (the year as typed, too). */
  value: WritableSignal<string>;
  modified: WritableSignal<boolean>;
  messages: WritableSignal<Message[]>;
}

/**
 * The item form's fields, validated like the Blazor app's EditForm: a field is checked when it
 * changes, all of them when the form is submitted; the API's field errors show next to their
 * fields until the field is changed. `cssClass` gives the same classes ("valid", "modified",
 * "invalid"), which the global styles outline.
 */
export class ItemForm {
  private readonly fields: Record<ItemField, FieldState>;

  private constructor(values: Record<ItemField, string>) {
    this.fields = Object.fromEntries(
      FIELDS.map((f) => [f, { value: signal(values[f]), modified: signal(false), messages: signal<Message[]>([]) }]),
    ) as Record<ItemField, FieldState>;
  }

  /** @param name Filled in, but not marked as changed. */
  static empty(name = ''): ItemForm {
    return new ItemForm({ name, description: '', countryCode: '', city: '', yearAcquired: '', tags: '', from: '' });
  }

  static of(item: ItemDetails): ItemForm {
    return new ItemForm({
      name: item.name ?? '',
      description: item.description ?? '',
      countryCode: item.countryCode ?? '',
      city: item.city ?? '',
      yearAcquired: item.yearAcquired == null ? '' : String(item.yearAcquired),
      tags: item.tags ?? '',
      from: item.from ?? '',
    });
  }

  value(field: ItemField): string {
    return this.fields[field].value();
  }

  messages(field: ItemField): Message[] {
    return this.fields[field].messages();
  }

  /** The classes Blazor's input components had: "valid" or "invalid", with "modified" once changed. */
  cssClass(field: ItemField): string {
    const state = this.fields[field];
    return (state.modified() ? 'modified ' : '') + (state.messages().length > 0 ? 'invalid' : 'valid');
  }

  /** A field was changed: its server errors go, and it is checked again. */
  set(field: ItemField, value: string): void {
    const state = this.fields[field];
    state.value.set(value);
    state.modified.set(true);
    state.messages.set(this.check(field));
  }

  /** Checks every field; true when the form can be sent. */
  validate(): boolean {
    let valid = true;
    for (const field of FIELDS) {
      const messages = this.check(field);
      this.fields[field].messages.set(messages);
      valid &&= messages.length === 0;
    }
    return valid;
  }

  toInput(): ItemInput {
    const year = this.value('yearAcquired').trim();
    return {
      name: this.value('name').trim(),
      description: clean(this.value('description')),
      countryCode: clean(this.value('countryCode')),
      city: clean(this.value('city')),
      yearAcquired: year === '' ? null : Number(year),
      tags: clean(this.value('tags')),
      from: clean(this.value('from')),
    };
  }

  /** Shows the API's field errors next to the fields they belong to. */
  showServerErrors(error: ApiError): void {
    for (const [key, messages] of Object.entries(error.fieldErrors())) {
      const field = FIELDS.find((f) => f.toLowerCase() === key.toLowerCase());
      if (field) {
        this.fields[field].messages.update((current) => [...current, ...messages]);
      }
    }
  }

  /** A message from outside the field's own checks; it goes when the field is changed or checked again. */
  addError(field: ItemField, message: Message): void {
    this.fields[field].messages.update((current) => [...current, message]);
  }

  private check(field: ItemField): Message[] {
    const value = this.value(field);
    if (field === 'yearAcquired') {
      const text = value.trim();
      if (text === '') {
        return [];
      }
      if (!/^[+-]?\d+$/.test(text)) {
        return [say('form.year')];
      }
      const year = Number(text);
      // The API checks the upper end against the current year.
      return year < YEAR_MIN || year > YEAR_MAX ? [say('form.yearFrom', { min: YEAR_MIN })] : [];
    }
    const max = MAX_LENGTH[field];
    return max !== undefined && value.length > max ? [say('form.maxLength', { max })] : [];
  }
}

function clean(value: string): string | null {
  return value.trim() === '' ? null : value.trim();
}
