import { inject, Pipe, PipeTransform } from '@angular/core';
import { I18n } from './i18n';
import { Message, Params } from './message';

/**
 * `{{ 'collection.title' | t }}`, `{{ 'collection.total' | t: { count: n } }}` or `{{ message | t }}`.
 * Not pure, so that it follows a change of language; a lookup is cheap.
 */
@Pipe({ name: 't', pure: false })
export class TPipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(value: string | Message | null | undefined, params?: Params): string {
    return value == null ? '' : this.i18n.t(value, params);
  }
}
