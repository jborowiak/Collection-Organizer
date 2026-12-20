import { Component, input } from '@angular/core';
import { CountryList } from '../countries/country-list';
import { ItemField, ItemForm } from './item-form';
import { PersonPicker } from './person-picker';

/** The fields of an item, with their validation messages. */
@Component({
  selector: 'app-item-fields',
  imports: [PersonPicker],
  template: `
    @let f = form();
    <div class="field">
      <label for="name" class="form-label">Name (optional)</label>
      <input id="name" class="form-control form-control-lg" [class]="f.cssClass('name')" [value]="f.value('name')"
             (change)="onChange('name', $event)" autocomplete="off" />
      @for (message of f.messages('name'); track $index) {
        <div class="validation-message">{{ message }}</div>
      }
    </div>
    <div class="field">
      <label for="description" class="form-label">Description</label>
      <textarea id="description" class="form-control" [class]="f.cssClass('description')" rows="3"
                [value]="f.value('description')" (change)="onChange('description', $event)"></textarea>
      @for (message of f.messages('description'); track $index) {
        <div class="validation-message">{{ message }}</div>
      }
    </div>
    <div class="field">
      <label for="from" class="form-label">From</label>
      <app-person-picker inputId="from" [value]="f.value('from')" [cssClass]="f.cssClass('from')"
                         (valueChange)="f.set('from', $event)" />
      @for (message of f.messages('from'); track $index) {
        <div class="validation-message">{{ message }}</div>
      }
    </div>
    <div class="field-row">
      <div class="field">
        <label for="country" class="form-label">Country</label>
        <select id="country" class="form-select" [class]="f.cssClass('countryCode')" (change)="onChange('countryCode', $event)">
          <option value="" [selected]="f.value('countryCode') === ''">— Not set —</option>
          @for (country of countries; track country.code) {
            <option [value]="country.code" [selected]="f.value('countryCode') === country.code">{{ country.name }}</option>
          }
        </select>
        @for (message of f.messages('countryCode'); track $index) {
          <div class="validation-message">{{ message }}</div>
        }
      </div>
      <div class="field">
        <label for="city" class="form-label">City</label>
        <input id="city" class="form-control" [class]="f.cssClass('city')" [value]="f.value('city')"
               (change)="onChange('city', $event)" />
        @for (message of f.messages('city'); track $index) {
          <div class="validation-message">{{ message }}</div>
        }
      </div>
    </div>
    <div class="field">
      <label for="year" class="form-label">Year acquired</label>
      <input id="year" class="form-control" [class]="f.cssClass('yearAcquired')" inputmode="numeric" step="any" type="number"
             [value]="f.value('yearAcquired')" (change)="onChange('yearAcquired', $event)" />
      @for (message of f.messages('yearAcquired'); track $index) {
        <div class="validation-message">{{ message }}</div>
      }
    </div>
    <div class="field">
      <label for="tags" class="form-label">Tags</label>
      <input id="tags" class="form-control" [class]="f.cssClass('tags')" placeholder="Separated by commas"
             [value]="f.value('tags')" (change)="onChange('tags', $event)" />
      @for (message of f.messages('tags'); track $index) {
        <div class="validation-message">{{ message }}</div>
      }
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .field {
      margin-bottom: 0.9rem;
      flex: 1;
    }

    .field-row {
      display: flex;
      flex-direction: column;
    }

    @media (min-width: 576px) {
      .field-row {
        flex-direction: row;
        gap: 1rem;
      }
    }
  `,
})
export class ItemFields {
  readonly form = input.required<ItemForm>();

  protected readonly countries = CountryList.all();

  protected onChange(field: ItemField, event: Event): void {
    this.form().set(field, (event.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value);
  }
}
