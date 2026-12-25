/**
 * Where a person is in a recipe they are cooking: the step on screen and the
 * timers that run. It lives in this browser tab (sessionStorage), so a reload or
 * a look at another page loses nothing. A timer is the moment it ends, not a
 * count that ticks, so it stays right while the tab sleeps.
 */
export type CookTimer = {
  id: string;
  /** The step's number in the recipe. */
  step: number;
  /** The step's own words: "40 to 50 minutes". */
  label: string;
  seconds: number;
  endsAt: number;
};

export type CookSession = { step: number; timers: CookTimer[] };

export const EMPTY_SESSION: CookSession = { step: 0, timers: [] };

const storageKey = (recipeId: string) => `mizan:cook:${recipeId}`;

/** What was saved for this recipe. Anything unreadable, or a step the recipe no longer has, starts again. */
export function readSession(recipeId: string, steps: number): CookSession {
  try {
    const saved = JSON.parse(
      window.sessionStorage.getItem(storageKey(recipeId)) ?? "null",
    ) as CookSession | null;
    if (!saved || !Array.isArray(saved.timers)) return EMPTY_SESSION;
    const step = Number.isInteger(saved.step) ? saved.step : 0;
    return {
      step: step >= 0 && step < steps ? step : 0,
      timers: saved.timers.filter(
        (timer) =>
          Number.isFinite(timer.endsAt) && Number.isFinite(timer.seconds),
      ),
    };
  } catch {
    return EMPTY_SESSION;
  }
}

export function saveSession(recipeId: string, session: CookSession) {
  try {
    if (session.step === 0 && session.timers.length === 0)
      window.sessionStorage.removeItem(storageKey(recipeId));
    else
      window.sessionStorage.setItem(
        storageKey(recipeId),
        JSON.stringify(session),
      );
  } catch {
    // Storage is off or full: the view works, and only a reload starts again.
  }
}

/** Whole seconds left, never below zero. */
export function secondsLeft(timer: CookTimer, now: number): number {
  return Math.max(0, Math.ceil((timer.endsAt - now) / 1000));
}

/** "9:05", or "1:30:00" from an hour up. */
export function clock(seconds: number): string {
  const two = (value: number) => String(value).padStart(2, "0");
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return hours > 0
    ? `${hours}:${two(minutes)}:${two(seconds % 60)}`
    : `${minutes}:${two(seconds % 60)}`;
}

/** One more minute: from now when the time is already up. */
export function addMinute(timer: CookTimer, now: number): CookTimer {
  return {
    ...timer,
    seconds: timer.endsAt <= now ? 60 : timer.seconds + 60,
    endsAt: Math.max(timer.endsAt, now) + 60_000,
  };
}

/** A length of time for a button: "40 min", "1 h 30 min", "30 sec". */
export function shortTime(seconds: number): string {
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return [
    hours && `${hours} h`,
    minutes && `${minutes} min`,
    seconds % 60 && `${seconds % 60} sec`,
  ]
    .filter(Boolean)
    .join(" ");
}
