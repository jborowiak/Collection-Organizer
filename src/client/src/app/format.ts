// Number and date formats in the browser's language, as the Blazor app showed them (.NET's "N0",
// "P0" and "d" in the browser's culture).

/** A whole number with thousands separators (.NET "N0"). */
export function formatNumber(value: number): string {
  return new Intl.NumberFormat(undefined, { maximumFractionDigits: 0 }).format(value);
}

/**
 * A share (0..1) as a whole percentage, written like .NET's "P0" in the browser: with a space
 * before the sign ("45 %").
 */
export function formatPercent(share: number): string {
  return formatNumber(Math.round(share * 100)) + ' %';
}

/** A date without the time, in the browser's short format with a four-digit year (.NET "d"). */
export function formatDate(iso: string): string {
  return new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'numeric', day: 'numeric' }).format(new Date(iso));
}
