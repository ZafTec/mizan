import { ApiError } from "@/lib/api";
import {
  analyzeFoodPhoto,
  analyzeFoodText,
  isEstimateAllowanceUsed,
  type FoodAnalysis,
} from "@/lib/api/food-photo";
import { getErrorMessage } from "@/lib/toast";

/**
 * The add box's way to the assistant. It never leaves the sheet waiting or broken: every call has a timeout,
 * and a call that fails because the assistant is down (no answer, a server error, the feature switched off,
 * a provider the server cannot reach) pauses the assistant for a while, so the box searches instead and says so.
 * The person's own limits (today's estimates used up, a description it could not read) are not outages.
 */

/** How long the box waits for an estimate before it searches instead. */
export const ASSISTANT_TIMEOUT_MS = 25_000;

/** How long the box stays on search after the assistant was down, unless the person asks to try again. */
export const ASSISTANT_PAUSE_MS = 5 * 60_000;

const PAUSE_KEY = "mizan:assistant-paused-until";

export type AssistantOutcome =
  | { kind: "proposal"; analysis: FoodAnalysis }
  /** It answered but found no food in it. */
  | { kind: "empty" }
  /** Today's estimates are used up. */
  | { kind: "allowance" }
  /** It refused this input; the message says why. Not an outage. */
  | { kind: "refused"; message: string }
  /** It is not answering. The box searches instead. */
  | { kind: "down"; message: string };

function pausedUntil(): number {
  if (typeof window === "undefined") return 0;
  try {
    return Number(window.sessionStorage.getItem(PAUSE_KEY)) || 0;
  } catch {
    return 0;
  }
}

/** True while the assistant is paused after an outage. */
export function assistantPaused(now = Date.now()): boolean {
  return pausedUntil() > now;
}

function pause(now = Date.now()) {
  try {
    window.sessionStorage.setItem(PAUSE_KEY, String(now + ASSISTANT_PAUSE_MS));
  } catch {
    // Without storage the pause lasts as long as the page.
  }
}

/** The person asked to try the assistant again. */
export function resumeAssistant() {
  try {
    window.sessionStorage.removeItem(PAUSE_KEY);
  } catch {
    // Nothing to clear.
  }
}

/** An error that means the assistant is unavailable, rather than that this input was refused. */
export function isOutage(error: unknown): boolean {
  if (error instanceof DOMException && error.name === "AbortError") return true;
  if (!(error instanceof ApiError)) return true; // the network, a timeout
  if (error.status >= 500) return true;
  // The feature switched off, or a provider the server could not reach or use.
  if (error.status === 403 || error.status === 404) return true;
  const code = (error.body as { errorCode?: string } | null)?.errorCode ?? "";
  return /misconfigured|unavailable|provider/i.test(code);
}

async function withTimeout<T>(
  work: (signal: AbortSignal) => Promise<T>,
  timeoutMs: number,
): Promise<T> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  try {
    return await work(controller.signal);
  } finally {
    clearTimeout(timer);
  }
}

/**
 * Asks the assistant to read a sentence or a photo. Resolves to what came of it and never throws: the add box
 * shows each outcome in place, and on "down" it searches the same words.
 */
export async function askAssistant(
  input: { text: string } | { photo: File },
  { timeoutMs = ASSISTANT_TIMEOUT_MS } = {},
): Promise<AssistantOutcome> {
  try {
    const analysis = await withTimeout(
      (signal) =>
        "text" in input
          ? analyzeFoodText(input.text, signal)
          : analyzeFoodPhoto(input.photo, signal),
      timeoutMs,
    );
    return analysis.foods.length === 0
      ? { kind: "empty" }
      : { kind: "proposal", analysis };
  } catch (error) {
    if (isEstimateAllowanceUsed(error)) return { kind: "allowance" };
    if (isOutage(error)) {
      pause();
      return {
        kind: "down",
        message:
          error instanceof DOMException && error.name === "AbortError"
            ? "The assistant took too long to answer."
            : "The assistant is not answering right now.",
      };
    }
    return {
      kind: "refused",
      message: getErrorMessage(
        error,
        "photo" in input
          ? "The assistant could not read that photo."
          : "The assistant could not read that. Try naming what you ate.",
      ),
    };
  }
}

/**
 * A sentence for the assistant rather than a name to search: several words, a number or a list.
 * "greek yogurt" searches; "two eggs and toast", "150 g rice" and "eggs, toast" ask.
 */
export function readsAsSentence(text: string): boolean {
  const value = text.trim();
  if (!value) return false;
  if (/[\d,;]/.test(value)) return true;
  if (/\b(and|with|plus)\b/i.test(value)) return true;
  return value.split(/\s+/).length >= 4;
}
