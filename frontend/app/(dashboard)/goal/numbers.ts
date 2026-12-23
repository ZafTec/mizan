/**
 * Postel: a number field takes what people type - "72,5", " 1 800 ", "2200 kcal",
 * "1,800" - and the form sends one clean number. Nothing here is nutrition
 * arithmetic; it only reads the digits the person typed.
 */

/** The typed text as a plain decimal string, "" when empty, or null when it is not a number. */
export function cleanNumberText(raw: string): string | null {
  // Drop every kind of space (thin and no-break too) and a trailing unit.
  let text = raw
    .replace(/[\s\u00a0\u202f]+/g, "")
    .replace(/(\d)[a-zµ%]+\.?$/i, "$1");
  if (text === "") return "";
  if (!text.includes(".")) {
    // "1,800" is thousands; "72,5" and "0,75" are decimals.
    text = /^-?\d{1,3}(,\d{3})+$/.test(text)
      ? text.replace(/,/g, "")
      : text.replace(",", ".");
  } else {
    // "1,800.5": commas group thousands when a point is present.
    text = text.replace(/,(?=\d{3}(\D|$))/g, "");
  }
  return /^-?(\d+\.?\d*|\.\d+)$/.test(text) ? String(Number(text)) : null;
}

/** The typed text as a number, or null when it is empty or not a number. */
export function parseLooseNumber(raw: string): number | null {
  const text = cleanNumberText(raw);
  return text === null || text === "" ? null : Number(text);
}
