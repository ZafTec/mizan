import { useState } from "react";
import type { ChatEvent } from "@/lib/ai/chat-transport";
import { NO_EXTRAS, type Confirmation, type ReplyExtras } from "./chat";

/** The reply being written, and what every reply did besides its words. */
export function useLiveReply() {
  // What each reply did, the cards it carried, the switches it was refused for and the questions it
  // asked, keyed by message id. A reply still arriving is keyed by its live id until it is stored.
  const [extras, setExtras] = useState<Record<string, ReplyExtras>>({});
  // The reply being written: its words so far and the tools running for it.
  const [live, setLive] = useState<{
    id: string;
    threadId: string | null;
    text: string;
    running: { callId: string; label: string }[];
  } | null>(null);

  function addTo(id: string, change: (current: ReplyExtras) => ReplyExtras) {
    setExtras((all) => ({ ...all, [id]: change(all[id] ?? NO_EXTRAS) }));
  }

  function setConfirmation(
    id: string,
    callId: string,
    state: Confirmation["state"],
  ) {
    addTo(id, (current) => ({
      ...current,
      confirmations: current.confirmations.map((c) =>
        c.callId === callId ? { ...c, state } : c,
      ),
    }));
  }

  /** One event of the turn in flight, applied to the reply being written. */
  function apply(event: ChatEvent, liveId: string, thread: string | null) {
    switch (event.type) {
      case "turn_started":
        setLive((current) =>
          current?.id === liveId
            ? { ...current, threadId: event.threadId ?? thread }
            : current,
        );
        break;
      case "text":
        setLive((current) =>
          current?.id === liveId
            ? { ...current, text: current.text + event.delta }
            : current,
        );
        break;
      case "tool_started":
        setLive((current) =>
          current?.id === liveId
            ? {
                ...current,
                running: [
                  ...current.running,
                  { callId: event.callId, label: event.label },
                ],
              }
            : current,
        );
        break;
      case "tool_finished":
        setLive((current) =>
          current?.id === liveId
            ? {
                ...current,
                running: current.running.filter(
                  (r) => r.callId !== event.callId,
                ),
              }
            : current,
        );
        addTo(liveId, (current) => ({
          ...current,
          actions: [
            ...current.actions,
            {
              callId: event.callId,
              succeeded: event.succeeded,
              label: event.label,
            },
          ],
        }));
        break;
      case "cards":
        addTo(liveId, (current) => ({
          ...current,
          cards: [...current.cards, ...event.cards],
        }));
        break;
      case "sources":
        addTo(liveId, (current) => ({
          ...current,
          sources: [...current.sources, ...event.sources],
        }));
        break;
      case "consent_required":
        addTo(liveId, (current) => ({
          ...current,
          refusals: [...current.refusals, ...event.requirements],
        }));
        break;
      case "confirmation_requested":
        addTo(liveId, (current) => ({
          ...current,
          confirmations: [
            ...current.confirmations,
            {
              callId: event.callId,
              question: event.question,
              fields: event.fields,
              expiresAt: event.expiresAt,
              state: "open",
            },
          ],
        }));
        break;
    }
  }

  /** The stored reply takes over: what arrived moves to its id, and a question left unanswered is closed. */
  function keepAs(liveId: string, replyId: string) {
    setLive(null);
    setExtras((all) => {
      const { [liveId]: arrived, ...rest } = all;
      if (!arrived) return rest;
      rest[replyId] = {
        ...arrived,
        confirmations: arrived.confirmations.map((c) =>
          c.state === "open" || c.state === "sending"
            ? { ...c, state: "closed" }
            : c,
        ),
      };
      return rest;
    });
  }

  function discard(liveId: string) {
    setLive(null);
    setExtras((all) => {
      const rest = { ...all };
      delete rest[liveId];
      return rest;
    });
  }

  return {
    live,
    extras,
    start: (id: string, threadId: string | null) =>
      setLive({ id, threadId, text: "", running: [] }),
    apply,
    keepAs,
    discard,
    setConfirmation,
  };
}
