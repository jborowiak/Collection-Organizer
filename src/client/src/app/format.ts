// Number and date formats in the interface language (FR-60), written as the Blazor app wrote them
// in the browser's language (.NET's "N0", "P0" and "d"). Pages use them through I18n, which passes
// the current language.

/** A whole number with thousands separators (.NET "N0"). */
export function formatNumber(value: number, language: string): string {
  return new Intl.NumberFormat(language, { maximumFractionDigits: 0 }).format(value);
}

/** A share (0..1) as a whole percentage, with a space before the sign as .NET's "P0" ("45 %"). */
export function formatPercent(share: number, language: string): string {
  return formatNumber(Math.round(share * 100), language) + ' %';
}

/** A date without the time, in the language's short format with a four-digit year (.NET "d"). */
export function formatDate(iso: string, language: string): string {
  return new Intl.DateTimeFormat(language, { year: 'numeric', month: 'numeric', day: 'numeric' }).format(new Date(iso));
}
