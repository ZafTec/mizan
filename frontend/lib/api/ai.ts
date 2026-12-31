import { ApiError } from "@/lib/api";
import { clientApi } from "@/lib/api.client";
import { resolvePublicApiOrigin } from "@/lib/api-base";
import type { components } from "@/types/api.generated";

/**
 * Browser calls for the assistant. Every type is the generated OpenAPI one;
 * nothing here declares a response shape of its own (docs/AI.md).
 */
type Schemas = components["schemas"];

export type AiConsent = Schemas["AiConsentDto"];
/** Personal usage today, with the meal planning line under `planning`. */
export type MyAiUsage = Schemas["MyAiUsageDto"];
export type AiChatMessage = Schemas["AiChatMessageDto"];
export type AiChatThread = Schemas["AiChatThreadDto"];
export type AiChatThreadDetail = Schemas["AiChatThreadDetailDto"];
/** One turn: the stored messages, what it wrote (`performed`) and its typed `cards`. */
export type AiChatTurn = Schemas["AiChatTurnDto"];
/** A page a reply rests on. */
export type AiSource = Schemas["AiSourceDto"];
export type AiToolInvocation = Schemas["AiToolInvocation"];
/** A tool call the person's consent refused, naming the one switch that would allow it. */
export type AiConsentRequirement = Schemas["AiConsentRequirement"];
export type AiOnboardingTurn = Schemas["AiOnboardingTurnDto"];
export type AiToolSummary = Schemas["AiToolSummary"];
export type AiTrainerAnswer = Schemas["AiTrainerAnswerDto"];
/** A typed card of a chat turn: `type` names the record its `data` holds. */
export type AiCard = Schemas["AiCardDto"];
export type PlanPreviewCardData = Schemas["PlanPreviewCardData"];
export type DayPlanCardData = Schemas["DayPlanCardData"];
export type CostTableCardData = Schemas["CostTableCardData"];
export type ShoppingListCardData = Schemas["ShoppingListCardData"];
export type WeekReportCardData = Schemas["WeekReportCardData"];

export const getAiConsent = () => clientApi<AiConsent>("/api/Ai/consent");

export const updateAiConsent = (consent: Omit<AiConsent, "updatedAt">) =>
  clientApi<AiConsent>("/api/Ai/consent", { method: "PUT", body: consent });

export const getMyAiUsage = (days = 14) =>
  clientApi<MyAiUsage>(`/api/Ai/usage?days=${days}`);

/**
 * A turn can write to the log, so each attempt carries an idempotency key: a resend after a lost
 * response replays the stored answer instead of logging twice. The caller may name the key so a
 * retry of the same attempt reuses it.
 */
export const sendAiChatMessage = (
  threadId: string | null,
  message: string,
  idempotencyKey: string = crypto.randomUUID(),
) =>
  clientApi<AiChatTurn>("/api/Ai/chat", {
    method: "POST",
    body: { threadId, message },
    headers: { "Idempotency-Key": idempotencyKey },
  });

/**
 * A turn with a photo. Multipart, so it goes through fetch rather than the
 * JSON client - the same shape the food-photo upload uses.
 */
export async function sendAiChatImage(
  threadId: string | null,
  message: string,
  file: File,
  idempotencyKey: string = crypto.randomUUID(),
): Promise<AiChatTurn> {
  const body = new FormData();
  body.append("image", file);
  body.append("message", message);
  if (threadId) body.append("threadId", threadId);

  const response = await fetch(
    `${resolvePublicApiOrigin()}/api/Ai/chat/image`,
    {
      method: "POST",
      credentials: "include",
      headers: { "Idempotency-Key": idempotencyKey },
      body,
    },
  );

  if (!response.ok) {
    // An ApiError like the JSON client's, so a spent allowance on a photo reads the same as on text.
    const payload = await response.json().catch(() => null);
    throw new ApiError(response.status, response.statusText, {
      ...(payload && typeof payload === "object" ? payload : {}),
      error:
        payload?.error ?? payload?.detail ?? "That photo could not be sent.",
    });
  }

  return (await response.json()) as AiChatTurn;
}

export const listAiChatThreads = () =>
  clientApi<AiChatThread[]>("/api/Ai/threads");

/** The newest page of a conversation, or the page before the message `before`. */
export const getAiChatThread = (id: string, before?: string) =>
  clientApi<AiChatThreadDetail>(
    `/api/Ai/threads/${encodeURIComponent(id)}${before ? `?before=${encodeURIComponent(before)}` : ""}`,
  );

/** The person's own name for a conversation; Mizan never replaces it. */
export const renameAiChatThread = (id: string, title: string) =>
  clientApi<AiChatThread>(`/api/Ai/threads/${id}`, {
    method: "PUT",
    body: { title },
  });

export const deleteAiChatThread = (id: string) =>
  clientApi<void>(`/api/Ai/threads/${id}`, { method: "DELETE" });

/** Sends one answer to the administrators. A second report of the same answer changes nothing. */
export const reportAiAnswer = (id: string, reason: string | null) => {
  const body: Schemas["ReportAiAnswerRequest"] = { reason };
  return clientApi<void>(`/api/Ai/messages/${encodeURIComponent(id)}/report`, {
    method: "PUT",
    body,
  });
};

export const sendOnboardingMessage = (
  threadId: string | null,
  message: string,
) =>
  clientApi<AiOnboardingTurn>("/api/Ai/onboarding", {
    method: "POST",
    body: { threadId, message },
  });

export const listOnboardingTools = () =>
  clientApi<AiToolSummary[]>("/api/Ai/onboarding/tools");

/**
 * The setup conversation so far. Null when the user has never started one -
 * the endpoint answers 204 rather than 404, since not having begun is the
 * normal first case.
 */
export const getOnboardingThread = () =>
  clientApi<AiChatThreadDetail | null>("/api/Ai/onboarding");

export const askAboutClient = (
  clientId: string,
  threadId: string | null,
  message: string,
) =>
  clientApi<AiTrainerAnswer>(`/api/Ai/clients/${clientId}/ask`, {
    method: "POST",
    body: { threadId, message },
  });
