/** The step that a moment of the video belongs to, or -1 before the first one. */
export function stepAt(steps: { startsAt: number }[], seconds: number) {
  // A jump lands a hair before the step's start in some browsers.
  return steps.findLastIndex((step) => step.startsAt <= seconds + 0.05);
}
