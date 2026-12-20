// The client's own copies of what the API sends (architecture §7). The client does not share code
// with the server; enums arrive as strings, dates as ISO 8601 strings, ids as GUID strings.

/** Answer of `GET /api/stats`. */
export interface CollectionStats {
  itemCount: number;
  itemsWithPhotos: number;
  shareWithPhotos: number;
}

export type PhotoSide = 'Front' | 'Back' | 'Other';

export type IndexStatus = 'Pending' | 'Indexed' | 'Failed';

/** "Newest": most recently added first. */
export type ItemSort = 'Newest' | 'Oldest' | 'Name';

/** The `country` filter value for items without a country. */
export const NO_COUNTRY = 'none';

export const DEFAULT_PAGE_SIZE = 60;

export interface ItemQuery {
  /** Part of a name; case and accents do not matter. */
  name: string | null;
  /** Only items that have no photo yet (FR-16). */
  withoutPhotoOnly: boolean;
  sort: ItemSort;
  /** 1 is the first page. */
  page: number;
  pageSize?: number;
  /** A country code, {@link NO_COUNTRY} for items without one, or null for all. */
  country?: string | null;
}

export interface ItemSummary {
  id: string;
  name: string;
  createdAt: string;
  photoCount: number;
  /** Null when there is no photo, or none has been processed yet. */
  thumbnailUrl: string | null;
}

export interface CountryCount {
  /** Null for the items without a country. */
  code: string | null;
  count: number;
}

export interface ItemPage {
  items: ItemSummary[];
  /** Matching items on all pages. */
  total: number;
  page: number;
  pageSize: number;
}

export interface PhotoDetails {
  id: string;
  side: PhotoSide | null;
  status: IndexStatus;
  createdAt: string;
  originalUrl: string;
  /** Null until the photo is processed, like the thumbnail. */
  normalizedUrl: string | null;
  thumbnailUrl: string | null;
  uprightUrl?: string | null;
}

export interface ItemDetails {
  id: string;
  name: string;
  description: string | null;
  countryCode: string | null;
  city: string | null;
  yearAcquired: number | null;
  tags: string | null;
  from: string | null;
  createdAt: string;
  /** Front side first, then back, then the others, oldest first. */
  photos: PhotoDetails[];
}

/** A photo file to send, e.g. from the camera service. */
export interface PhotoUpload {
  content: Blob;
  contentType: string;
  /** Eight shares (0..1): x and y of four points, clockwise from the top left; null to let the server find them. */
  corners?: readonly number[] | null;
}

export interface DetectedCorners {
  /** False when no bag was found; the corners are then those of the whole photo. */
  found: boolean;
  /** Eight shares (0..1): x and y of four points, clockwise from the top left. */
  corners: number[];
}

/** "Low": "Weak match"; "Medium": "Similar"; "High": "Very likely the same". */
export type ConfidenceTier = 'Hidden' | 'Low' | 'Medium' | 'High';

/** How the new bag and a candidate were compared (architecture §2.4); "NameOnly" is FR-32. */
export type MatchMode = 'Visual' | 'NameOnly';

export type CheckDecision = 'Duplicate' | 'New';

/** An existing item that may be the same bag. */
export interface MatchedItem {
  itemId: string;
  name: string;
  /** 1 is the best match. */
  rank: number;
  tier: ConfidenceTier;
  matchMode: MatchMode;
  score: number;
  /** Null when the item has no processed photo. */
  thumbnailUrl: string | null;
}

export interface CheckResult {
  checkId: string;
  /** Best first, at most ten; empty when nothing similar was found. */
  candidates: MatchedItem[];
}

/** What the user can enter about an item; `PUT` replaces all of it. */
export interface ItemInput {
  name: string;
  description: string | null;
  countryCode: string | null;
  city: string | null;
  yearAcquired: number | null;
  tags: string | null;
  from: string | null;
}

/** A choice of the "From" field. */
export interface PersonSummary {
  id: string;
  name: string;
  /** Items that came from this person; the person can be removed when 0. */
  itemCount: number;
}
