/** Reading what a person typed into the recipe list's filters. */

/** A day typed into a date filter, as YYYY-MM-DD, or null. */
export function dayValue(raw: string | undefined): string | null {
  return raw && /^\d{4}-\d{2}-\d{2}$/.test(raw) ? raw : null;
}

/**
 * A non-negative number typed into a filter, or null. Typing is loose: spaces,
 * a unit after the number ("30 min", "20g") and a decimal comma ("1,5") are
 * read as the number they mean; "1,200" is a thousands separator.
 */
export function filterValue(raw: string | undefined): string | null {
  const typed = raw?.replace(/\s+/g, "") ?? "";
  const number = /^[1-9]\d{0,2}(,\d{3})+(\.\d+)?/.test(typed)
    ? typed.replace(/,/g, "")
    : typed.replace(",", ".");
  const match = number.match(/^(\d+\.?\d*|\.\d+)/);
  if (!match) return null;
  const value = Number(match[0]);
  return Number.isFinite(value) ? String(value) : null;
}
