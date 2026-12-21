import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, InjectionToken } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Message, Params, say } from '../i18n/message';
import { ApiError, coded, ErrorCode } from './api-error';
import {
  CheckDecision,
  CheckResult,
  CollectionStats,
  CountryCount,
  DEFAULT_PAGE_SIZE,
  DetectedCorners,
  ItemDetails,
  ItemInput,
  ItemPage,
  ItemQuery,
  PersonSummary,
  PhotoSide,
  PhotoUpload,
} from './models';

/** Where the API is, ending in "/". */
export const API_ADDRESS = new InjectionToken<string>('API_ADDRESS');

/** Turns the `apiBaseUrl` setting into the API's address; empty means the page's own origin. */
export function apiAddress(apiBaseUrl: string, origin: string): string {
  return (apiBaseUrl.trim() === '' ? origin : apiBaseUrl).replace(/\/+$/, '') + '/';
}

interface Problem {
  title?: string | null;
  detail?: string | null;
  /** The code and values of `detail`, for translating it. */
  code?: string | null;
  values?: Params | null;
  errors?: Record<string, string[]> | null;
  /** Per field, the code and values of each of `errors`. */
  codes?: Record<string, ErrorCode[]> | null;
  accountId?: string | null;
}

/** Typed access to the Sugar Bags API. Failures arrive as {@link ApiError}. */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly address = inject(API_ADDRESS);

  getStats(): Promise<CollectionStats> {
    return this.read<CollectionStats>('GET', 'api/stats');
  }

  listItems(query: ItemQuery): Promise<ItemPage> {
    const parameters = [
      'sort=' + query.sort.toLowerCase(),
      'page=' + query.page,
      'pageSize=' + (query.pageSize ?? DEFAULT_PAGE_SIZE),
    ];
    if (query.name && query.name.trim() !== '') {
      parameters.push('name=' + encodeURIComponent(query.name.trim()));
    }
    if (query.country) {
      parameters.push('country=' + encodeURIComponent(query.country));
    }
    if (query.withoutPhotoOnly) {
      parameters.push('hasPhoto=false');
    }
    return this.read<ItemPage>('GET', 'api/items?' + parameters.join('&'));
  }

  /** The countries of the items with their counts; the items without a country are last. */
  listCountries(): Promise<CountryCount[]> {
    return this.read<CountryCount[]>('GET', 'api/countries');
  }

  /** @returns Null when the item does not exist (any more). */
  async getItem(id: string): Promise<ItemDetails | null> {
    try {
      return await this.read<ItemDetails>('GET', `api/items/${id}`);
    } catch (e) {
      if (e instanceof ApiError && e.status === 404) {
        return null;
      }
      throw e;
    }
  }

  /** Throws an {@link ApiError} with `errors` when the input is not valid. */
  updateItem(id: string, input: ItemInput): Promise<ItemDetails> {
    return this.read<ItemDetails>('PUT', `api/items/${id}`, input);
  }

  deleteItem(id: string): Promise<void> {
    return this.send('DELETE', `api/items/${id}`);
  }

  deletePhoto(id: string): Promise<void> {
    return this.send('DELETE', `api/photos/${id}`);
  }

  /** Suggests the bag's corners for the crop tool. */
  detectCorners(photo: PhotoUpload): Promise<DetectedCorners> {
    const form = new FormData();
    addPhoto(form, { ...photo, corners: null });
    return this.read<DetectedCorners>('POST', 'api/images/detect-corners', form);
  }

  /**
   * "Check if I already have it" with a photo, a name or both. Throws an {@link ApiError} with
   * `errors` when the photo or name cannot be used.
   */
  check(photo: PhotoUpload | null, name: string | null): Promise<CheckResult> {
    const form = new FormData();
    if (photo) {
      addPhoto(form, photo);
    }
    if (name && name.trim() !== '') {
      form.append('name', name.trim());
    }
    return this.read<CheckResult>('POST', 'api/duplicate-checks', form);
  }

  /** @param itemId For a duplicate, the existing item, when the user picked one. */
  decide(checkId: string, decision: CheckDecision, itemId: string | null = null): Promise<void> {
    return this.send('POST', `api/duplicate-checks/${checkId}/decision`, { decision, itemId });
  }

  /**
   * Saves a new item, with the photo of a check, a new photo or none.
   * @param checkId A check whose photo becomes the item's first photo; not together with `photo`.
   */
  createItem(
    input: ItemInput,
    photo: PhotoUpload | null = null,
    checkId: string | null = null,
  ): Promise<ItemDetails> {
    const form = new FormData();
    const field = (name: string, value: string | null | undefined) => {
      if (value != null && value.trim() !== '') {
        form.append(name, value);
      }
    };
    field('name', input.name);
    field('description', input.description);
    field('countryCode', input.countryCode);
    field('city', input.city);
    field('yearAcquired', input.yearAcquired == null ? null : String(input.yearAcquired));
    field('tags', input.tags);
    field('from', input.from);
    field('checkId', checkId);
    if (photo) {
      addPhoto(form, photo);
    }
    return this.read<ItemDetails>('POST', 'api/items', form);
  }

  /** @returns The item with all its photos. */
  addPhoto(itemId: string, photo: PhotoUpload, side: PhotoSide | null): Promise<ItemDetails> {
    const form = new FormData();
    addPhoto(form, photo);
    if (side) {
      form.append('side', side);
    }
    return this.read<ItemDetails>('POST', `api/items/${itemId}/photos`, form);
  }

  listPeople(): Promise<PersonSummary[]> {
    return this.read<PersonSummary[]>('GET', 'api/people');
  }

  /** Throws an {@link ApiError} when the name cannot be used, e.g. another person has it. */
  renamePerson(id: string, name: string): Promise<void> {
    return this.send('PUT', `api/people/${id}`, { name });
  }

  /** Throws an {@link ApiError} when items are connected to the person. */
  deletePerson(id: string): Promise<void> {
    return this.send('DELETE', `api/people/${id}`);
  }

  private async read<T>(method: string, path: string, body?: unknown): Promise<T> {
    const answer = await this.request<T>(method, path, body);
    if (answer == null) {
      throw new ApiError(say('errors.empty'));
    }
    return answer;
  }

  private async send(method: string, path: string, body?: unknown): Promise<void> {
    await this.request<unknown>(method, path, body);
  }

  private async request<T>(method: string, path: string, body?: unknown): Promise<T | null> {
    try {
      return await firstValueFrom(this.http.request<T>(method, this.address + path, { body }));
    } catch (e) {
      if (e instanceof HttpErrorResponse) {
        throw toApiError(e);
      }
      throw e;
    }
  }
}

function addPhoto(form: FormData, photo: PhotoUpload): void {
  const extension =
    photo.contentType === 'image/png' ? '.png' : photo.contentType === 'image/webp' ? '.webp' : '.jpg';
  const content =
    photo.content.type === photo.contentType
      ? photo.content
      : new Blob([photo.content], { type: photo.contentType });
  form.append('photo', content, 'photo' + extension);
  if (photo.corners && photo.corners.length === 8) {
    form.append('corners', photo.corners.map(formatShare).join(','));
  }
}

/** Like .NET's "0.#####" in the invariant culture: at most five decimals, no trailing zeros. */
export function formatShare(value: number): string {
  return String(Number(value.toFixed(5)));
}

/** Turns an error answer (ProblemDetails, if any) into an error with a message for the user. */
export function toApiError(response: HttpErrorResponse): ApiError {
  if (response.status === 0) {
    // In a browser this is all one learns about a server that is down, a missing network or a
    // refused cross-origin request.
    return new ApiError(say('errors.unreachable'));
  }

  const problem: Problem | null =
    response.error !== null && typeof response.error === 'object' && !(response.error instanceof Blob)
      ? (response.error as Problem)
      : null;
  const errors = problem?.errors ?? {};
  let message: Message;
  if (response.status === 401) {
    message = say('errors.signInRejected');
  } else if (response.status === 403 && problem?.accountId?.trim()) {
    // The id lets the owner add the account to the API's list.
    message = say('errors.accountNotAllowed', { id: problem.accountId });
  } else if (response.status === 404) {
    message = say('errors.gone');
  } else if (Object.keys(errors).length > 0) {
    message = say('errors.correctFields');
  } else if (problem?.detail?.trim()) {
    message = coded(problem.detail, problem);
  } else {
    message = say('errors.status', { status: response.status });
  }
  return new ApiError(message, response.status, errors, problem?.codes ?? {});
}
