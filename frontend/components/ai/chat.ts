import type { ChatConfirmationField, ChatError } from "@/lib/ai/chat-transport";
import type {
  AiCard,
  AiConsentRequirement,
  AiConsent,
  AiSource,
} from "@/lib/api/ai";

/** Said once the person chose Not now, so the assistant's silence about their log has a reason. */
export const NO_ACCESS_LINE =
  "I can't see your log yet. Allow access to get answers about your data.";

const NOT_NOW_KEY = "mizan.assistant.permission-later";

/** Whether a time the API gave has gone by. Kept out of the component: it reads the clock. */
export function hasPassed(at: string | null | undefined) {
  return Boolean(at) && Date.parse(at!) <= Date.now();
}

export function readNotNow() {
  try {
    return window.localStorage.getItem(NOT_NOW_KEY) === "1";
  } catch {
    return false;
  }
}

export function writeNotNow(value: boolean) {
  try {
    if (value) window.localStorage.setItem(NOT_NOW_KEY, "1");
    else window.localStorage.removeItem(NOT_NOW_KEY);
  } catch {
    // Without storage the step simply asks again next time.
  }
}

/** What a tool call in a reply did, in the transport's plain words. */
export interface ToolActivity {
  callId: string;
  succeeded: boolean;
  label: string;
}

/** A question the assistant put to the person before acting, and what became of it. */
export interface Confirmation {
  callId: string;
  question: string;
  fields: ChatConfirmationField[];
  expiresAt: string | null;
  state: "open" | "sending" | "approved" | "declined" | "closed";
}

/**
 * What came with a reply besides its words. Kept only for this visit: these are echoes of a turn,
 * not part of the stored transcript.
 */
export interface ReplyExtras {
  actions: ToolActivity[];
  cards: AiCard[];
  sources: AiSource[];
  refusals: AiConsentRequirement[];
  confirmations: Confirmation[];
}

export const NO_EXTRAS: ReplyExtras = {
  actions: [],
  cards: [],
  sources: [],
  refusals: [],
  confirmations: [],
};

const BLOCKED_LINE = "I can't help with that.";

/**
 * The line shown where the turn failed. A refusal gives no hint to retry; otherwise the API's own
 * words, which already say when a limit resets or how long to wait.
 */
export function chatErrorLine(error: ChatError) {
  return error.kind === "blocked" ? BLOCKED_LINE : error.message;
}

/** Whether the consent the person holds now already allows what a refusal asked for. */
export function allows(
  consent: AiConsent | null,
  requirement: AiConsentRequirement,
) {
  if (!consent) return false;
  const axis = requirement.axis;
  if (requirement.access === "write")
    return (
      consent.allowWrites &&
      (axis === "training"
        ? consent.writeTraining
        : axis === "body"
          ? consent.writeBody
          : consent.writeNutrition)
    );
  return (
    consent.enabled &&
    (axis === "training"
      ? consent.shareTraining
      : axis === "body"
        ? consent.shareBody
        : consent.shareNutrition)
  );
}
