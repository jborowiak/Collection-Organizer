import { Injectable } from '@angular/core';

/**
 * The cut-outs of a just-saved item's photos, handed from the add page to the item page. The server
 * needs a moment to make its own; until then the item page shows these instead of the original photo.
 */
@Injectable({ providedIn: 'root' })
export class PhotoPreviews {
  private readonly byItem = new Map<string, readonly string[]>();

  /** Takes over the object URLs, one per photo in upload order; `release` frees them. */
  set(itemId: string, cutOutUrls: readonly string[]): void {
    this.byItem.set(itemId, cutOutUrls);
  }

  /** The cut-out URL of the photo at `index` (upload order), if there is one. */
  get(itemId: string, index: number): string | null {
    return this.byItem.get(itemId)?.[index] ?? null;
  }

  release(itemId: string): void {
    this.byItem.get(itemId)?.forEach((url) => URL.revokeObjectURL(url));
    this.byItem.delete(itemId);
  }
}
