import { Injectable } from '@angular/core';
import { PhotoUpload } from '../api/models';
import { revokeUrls } from './photo-tools';

/** A photo taken with the camera or picked from the device. */
export interface CapturedPhoto {
  content: Blob;
  contentType: string;
  fileName: string;
}

/**
 * A photo with the bag's corners as the user accepted them. Whoever receives it frees the URLs
 * ({@link releaseBag}) when done.
 */
export interface CapturedBag {
  photo: CapturedPhoto;
  /** Eight shares: x and y of top left, top right, bottom right, bottom left. */
  corners: readonly number[];
  /** Object URL of the whole photo. */
  photoUrl: string;
  /** Object URL of the flattened bag, as it stood in the photo. */
  cutOutUrl: string;
  /** The same with its long side horizontal, as the matching sees it; may equal `cutOutUrl`. */
  compareUrl: string;
}

/** The original photo with the corners, ready to send. */
export function toUpload(bag: CapturedBag): PhotoUpload {
  return { content: bag.photo.content, contentType: bag.photo.contentType, corners: bag.corners };
}

export function releaseBag(bag: CapturedBag | null): void {
  if (bag) {
    revokeUrls(bag.photoUrl, bag.cutOutUrl, bag.compareUrl);
  }
}

/**
 * Taking or picking a photo (architecture §4.1): a file input that asks for the rear camera
 * (`capture="environment"`) or for any image. A native app (phase 2) brings its own.
 */
@Injectable({ providedIn: 'root' })
export class CameraService {
  /** Opens the camera (in a desktop browser: the file picker); null when cancelled. */
  takePhoto(): Promise<CapturedPhoto | null> {
    return this.pick(true);
  }

  /** Opens the device's photo or file picker; null when cancelled. */
  choosePhoto(): Promise<CapturedPhoto | null> {
    return this.pick(false);
  }

  private pick(camera: boolean): Promise<CapturedPhoto | null> {
    return new Promise((resolve) => {
      const input = document.createElement('input');
      input.type = 'file';
      input.accept = 'image/*';
      if (camera) {
        input.setAttribute('capture', 'environment');
      }
      input.style.display = 'none';

      input.addEventListener('cancel', () => {
        input.remove();
        resolve(null);
      });
      input.addEventListener('change', () => {
        const file = input.files?.[0];
        input.remove();
        resolve(file ? { content: file, contentType: file.type, fileName: file.name } : null);
      });

      // Some browsers only open inputs that are part of the page.
      document.body.appendChild(input);
      input.click();
    });
  }
}
