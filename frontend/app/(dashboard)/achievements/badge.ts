/**
 * The default badges ship at 128 and 512 pixels under /badges; the record
 * names the small one. An uploaded badge has one size, so it is shown as is.
 */
export function largeBadge(iconUrl: string) {
  return iconUrl.replace("/badges/128/", "/badges/512/");
}

/** The same shipped badge folding itself out of a flat sheet: an animated WebP that plays once and ends on the badge. */
export function foldingBadge(iconUrl: string) {
  return iconUrl
    .replace("/badges/128/", "/badges/fold/")
    .replace(/\.png$/, ".webp");
}

/** The step that a moment of the video belongs to, or -1 before the first one. */
export function stepAt(steps: { startsAt: number }[], seconds: number) {
  // A jump lands a hair before the step's start in some browsers.
  return steps.findLastIndex((step) => step.startsAt <= seconds + 0.05);
}
