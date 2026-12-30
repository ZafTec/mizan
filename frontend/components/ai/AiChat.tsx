"use client";

import { useRouter } from "next/navigation";
import {
  useState,
  useRef,
  useCallback,
  useEffect,
  useTransition,
  useLayoutEffect,
  startTransition as startViewChange,
  addTransitionType,
  ViewTransition,
} from "react";
import {
  mizanChatTransport,
  type ChatTransport,
  type ChatEvent,
  chatErrorFrom,
  type ChatError,
} from "@/lib/ai/chat-transport";
import {
  type AiChatThread,
  type AiChatMessage,
  type AiChatThreadDetail,
  type AiConsent,
  getAiConsent,
  type AiConsentRequirement,
  updateAiConsent,
} from "@/lib/api/ai";
import { getErrorMessage } from "@/lib/toast";
import AiPermissionGate, {
  grantRequirement,
  consentMissing,
} from "@/components/ai/AiPermissionGate";
import { ErrorNote } from "@/components/ui/states";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import {
  readNotNow,
  writeNotNow,
  type Confirmation,
  chatErrorLine,
  hasPassed,
  allows,
  NO_ACCESS_LINE,
} from "./chat";
import { ChatHeader } from "./ChatHeader";
import { Composer, type Attachment } from "./Composer";
import { MessageView } from "./MessageView";
import { useLiveReply } from "./useLiveReply";
import { usePhotoPreviews } from "./usePhotoPreviews";
import { PermissionNeeded, ConfirmationCard, Lightbox } from "./cards";
import { ConversationList } from "./ConversationList";
import { EmptyState } from "./EmptyChat";

/** The conversation and the list of conversations replace each other with a short fade. */
const PANEL_VIEW = "panel-view";

/** When a new conversation is read again for its short name; the queue writes it a few seconds after the answer. */
const NAME_CHECKS_MS = [4_000, 10_000, 20_000];

const viewMotion = {
  enter: { [PANEL_VIEW]: "view-in", default: "none" },
  exit: { [PANEL_VIEW]: "view-out", default: "none" },
  default: "none",
} as const;

/**
 * The assistant's conversation, as the shell's panel holds it (components/ai/Assistant.tsx). The
 * header switches between the transcript and the list of past conversations. Until the person has
 * chosen what it may use, the permission step stands where the suggestions would. A reply whose
 * tool call was refused for consent carries one button that turns on just that switch, then offers
 * to send the question again.
 */
export default function AiChat({
  threadId,
  onThreadChange,
  onClose,
  phone = false,
  focusToken = 0,
  draftFor,
  onDraftChange,
  transport = mizanChatTransport,
  clientTools,
}: {
  threadId: string | null;
  onThreadChange: (id: string | null) => void;
  onClose: () => void;
  phone?: boolean;
  /** Changes each time the panel opens, asking for focus once there is something to focus. */
  focusToken?: number;
  /** The unsent words kept for a conversation (null: a new one), so a closed tab gives them back. */
  draftFor?: (threadId: string | null) => string;
  onDraftChange?: (threadId: string | null, text: string) => void;
  /** Where turns and conversations come from. Tests script it; the default is Mizan's own API. */
  transport?: ChatTransport;
  /** Tools the run may ask this page to perform, by name. None today. */
  clientTools?: Record<
    string,
    (args: Record<string, unknown>) => Promise<unknown>
  >;
}) {
  const router = useRouter();
  const [view, setView] = useState<"chat" | "history">("chat");
  const [threads, setThreads] = useState<AiChatThread[]>([]);
  const [messages, setMessages] = useState<AiChatMessage[]>([]);
  // A conversation opens on its newest page; earlier ones are fetched above it.
  const [hasOlder, setHasOlder] = useState(false);
  const [loadingOlder, setLoadingOlder] = useState(false);
  const heightBeforeOlder = useRef<number | null>(null);
  const show = useCallback((page: AiChatThreadDetail | null) => {
    setMessages(page?.messages ?? []);
    setHasOlder(page?.hasOlder ?? false);
  }, []);
  const {
    live,
    extras,
    start: startReply,
    apply,
    keepAs,
    discard,
    setConfirmation,
  } = useLiveReply();
  const inFlight = useRef<AbortController | null>(null);
  useEffect(() => () => inFlight.current?.abort(), []);
  const [consent, setConsent] = useState<AiConsent | null>(null);
  const [consentChecked, setConsentChecked] = useState(false);
  const [notNow, setNotNow] = useState(false);
  const [granting, setGranting] = useState<string | null>(null);
  const [attachment, setAttachment] = useState<Attachment | null>(null);
  const [input, setInput] = useState("");
  // What is typed is kept for the conversation it was typed in, so closing the tab mid-sentence loses nothing.
  const type = useCallback(
    (text: string, thread: string | null) => {
      setInput(text);
      onDraftChange?.(thread, text);
    },
    [onDraftChange],
  );
  const [pending, startTransition] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const [lightbox, setLightbox] = useState<{
    src: string;
    label: string;
  } | null>(null);
  const [deleting, setDeleting] = useState<AiChatThread | null>(null);
  const [search, setSearch] = useState("");
  const transcript = useRef<HTMLDivElement>(null);
  const textarea = useRef<HTMLTextAreaElement>(null);
  const stickToBottom = useRef(true);
  // The conversation on screen. A thread the shell names that is not this one is loaded.
  const loaded = useRef<string | null>(null);

  useEffect(() => {
    transport
      .list()
      .then(setThreads)
      .catch(() => setThreads([]));
    getAiConsent()
      .then(setConsent)
      .catch(() => setConsent(null))
      .finally(() => setConsentChecked(true));
    // eslint-disable-next-line react-hooks/set-state-in-effect -- localStorage is read after mount, so the first render matches the server's
    setNotNow(readNotNow());
  }, [transport]);

  // A new conversation gets its short name a few seconds after its first answer (docs/AI.md#conversation-names).
  const [unnamed, setUnnamed] = useState<{ id: string; title: string } | null>(
    null,
  );
  useEffect(() => {
    if (!unnamed) return;
    const timers = NAME_CHECKS_MS.map((delay, index) =>
      setTimeout(async () => {
        const listed = await transport.list().catch(() => null);
        const named = listed?.find((t) => t.id === unnamed.id);
        // The whole list, since a conversation started just before this one may have its name too.
        if (listed && named && named.title !== unnamed.title) {
          setThreads(listed);
          setUnnamed(null);
        } else if (index === NAME_CHECKS_MS.length - 1) setUnnamed(null);
      }, delay),
    );
    return () => timers.forEach(clearTimeout);
  }, [unnamed, transport]);

  // Each conversation has its own unsent words; switching conversations brings back that one's.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- the drafts live in localStorage, read after mount and on each switch
    setInput(draftFor?.(threadId) ?? "");
  }, [threadId, draftFor]);

  // A thread named from outside (a reload, a `/ai?thread=` link) opens here. It counts as loaded
  // only once its messages arrive, so an interrupted load is tried again.
  useEffect(() => {
    if (threadId === loaded.current) return;
    if (!threadId) {
      loaded.current = null;
      // eslint-disable-next-line react-hooks/set-state-in-effect -- clearing the thread empties the view together with loaded.current, which only this effect owns
      show(null);
      return;
    }
    let current = true;
    transport
      .load(threadId)
      .then((thread) => {
        if (!current) return;
        loaded.current = thread.id;
        show(thread);
        stickToBottom.current = true;
        // A link names the conversation by its slug (#287); the panel carries on with its id.
        if (thread.id !== threadId) onThreadChange(thread.id);
      })
      .catch(() => {
        // Deleted elsewhere, or never this person's: start fresh rather than show an error.
        if (current) onThreadChange(null);
      });
    return () => {
      current = false;
    };
  }, [threadId, onThreadChange, transport, show]);

  const { preview, release } = usePhotoPreviews();
  const root = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!focusToken || !consentChecked) return;
    const frame = requestAnimationFrame(() => {
      const panel = root.current;
      panel
        ?.querySelector<HTMLElement>(
          "#ai-message:not([disabled]), [data-autofocus]",
        )
        ?.focus();
    });
    return () => cancelAnimationFrame(frame);
  }, [focusToken, consentChecked]);

  const scrollToBottom = useCallback(() => {
    requestAnimationFrame(() => {
      const el = transcript.current;
      if (el && stickToBottom.current) el.scrollTo({ top: el.scrollHeight });
    });
  }, []);

  // Earlier messages go above what the person is reading, so what they read stays in place.
  useLayoutEffect(() => {
    const el = transcript.current;
    if (!el || heightBeforeOlder.current === null) return;
    el.scrollTop += el.scrollHeight - heightBeforeOlder.current;
    heightBeforeOlder.current = null;
  }, [messages]);

  async function loadOlder() {
    const id = loaded.current;
    const first = messages[0];
    if (!id || !first || loadingOlder) return;
    setLoadingOlder(true);
    try {
      const page = await transport.load(id, first.id);
      if (loaded.current !== id) return;
      heightBeforeOlder.current = transcript.current?.scrollHeight ?? null;
      stickToBottom.current = false;
      setMessages((current) => [...page.messages, ...current]);
      setHasOlder(page.hasOlder);
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not load earlier messages."));
    } finally {
      setLoadingOlder(false);
    }
  }

  useLayoutEffect(() => {
    // The empty state reads top-down; only a transcript follows its newest line.
    if (messages.length > 0 || pending) scrollToBottom();
  }, [messages, pending, scrollToBottom]);

  // The composer takes focus back once it can: it is disabled while a turn or a thread loads.
  const [focusRequest, setFocusRequest] = useState(0);
  const focusServed = useRef(0);
  useEffect(() => {
    if (focusServed.current === focusRequest || pending || view !== "chat")
      return;
    focusServed.current = focusRequest;
    requestAnimationFrame(() => textarea.current?.focus());
  }, [focusRequest, pending, view]);

  // The conversation and the list of conversations swap places inside the panel.
  function switchView(next: "chat" | "history") {
    startViewChange(() => {
      addTransitionType(PANEL_VIEW);
      setView(next);
    });
  }

  function showChat() {
    switchView("chat");
    setFocusRequest((count) => count + 1);
  }

  function showHistory() {
    switchView("history");
    // Names may have been written, or conversations held elsewhere (Telegram), since the panel opened.
    transport
      .list()
      .then(setThreads)
      .catch(() => {});
  }

  function openThread(id: string) {
    setError(null);
    startTransition(async () => {
      try {
        const thread = await transport.load(id);
        loaded.current = thread.id;
        onThreadChange(thread.id);
        show(thread);
        stickToBottom.current = true;
        showChat();
      } catch (cause) {
        setError(getErrorMessage(cause, "Could not open that conversation."));
      }
    });
  }

  function startNew() {
    loaded.current = null;
    onThreadChange(null);
    show(null);
    setError(null);
    showChat();
  }

  async function rename(thread: AiChatThread, title: string) {
    const renamed = await transport.rename(thread.id, title);
    setThreads((current) =>
      current.map((t) =>
        t.id === thread.id ? { ...t, title: renamed.title } : t,
      ),
    );
  }

  async function confirmDelete() {
    const thread = deleting;
    if (!thread) return;
    await transport.remove(thread.id);
    setThreads((current) => current.filter((t) => t.id !== thread.id));
    onDraftChange?.(thread.id, "");
    if (threadId === thread.id) {
      loaded.current = null;
      onThreadChange(null);
      show(null);
    }
  }

  function attach(file: File | null) {
    if (attachment) release(attachment.url);
    setAttachment(file ? { file, url: preview(file) } : null);
  }

  function chooseNotNow() {
    writeNotNow(true);
    setNotNow(true);
    showChat();
  }

  function granted(next: AiConsent) {
    setConsent(next);
    writeNotNow(false);
    setNotNow(false);
    showChat();
  }

  async function allow(key: string, requirement: AiConsentRequirement) {
    setGranting(key);
    setError(null);
    try {
      const current = consent ?? (await getAiConsent());
      setConsent(await updateAiConsent(grantRequirement(current, requirement)));
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not change the permission."));
    } finally {
      setGranting(null);
    }
  }

  /** A tool the run asked this page to perform. The run waits for its result. */
  async function runClientTool(
    event: Extract<ChatEvent, { type: "client_tool_call" }>,
    thread: string | null,
  ) {
    const tool = clientTools?.[event.name];
    let result: unknown;
    try {
      result = tool
        ? await tool(event.arguments)
        : { error: `This page cannot run ${event.name}.` };
    } catch (cause) {
      result = { error: getErrorMessage(cause, "The tool failed.") };
    }
    try {
      await transport.submitToolResult(thread ?? "", event.callId, result);
    } catch (cause) {
      setError(chatErrorLine(chatErrorFrom(cause)));
    }
  }

  async function answer(
    messageId: string,
    confirmation: Confirmation,
    approve: boolean,
  ) {
    if (hasPassed(confirmation.expiresAt)) {
      setConfirmation(messageId, confirmation.callId, "closed");
      return;
    }
    const thread = live?.id === messageId ? live.threadId : threadId;
    setConfirmation(messageId, confirmation.callId, "sending");
    setError(null);
    try {
      await transport.confirm(thread ?? "", confirmation.callId, approve);
      setConfirmation(
        messageId,
        confirmation.callId,
        approve ? "approved" : "declined",
      );
    } catch (cause) {
      setConfirmation(messageId, confirmation.callId, "open");
      setError(chatErrorLine(chatErrorFrom(cause)));
    }
  }

  async function send(prompt: string) {
    const text = prompt.trim();
    const photo = attachment;
    // A photo on its own is a turn; text on its own is a turn; nothing is not.
    if ((!text && !photo) || pending) return;

    const optimisticId = `pending-${crypto.randomUUID()}`;
    const liveId = `live-${crypto.randomUUID()}`;
    const thread = threadId;
    stickToBottom.current = true;
    setMessages((current) => [
      ...current,
      {
        id: optimisticId,
        fromUser: true,
        content: text,
        createdAt: new Date().toISOString(),
        // Shown from the local file until the server answers with the stored address, so the photo appears
        // the moment it is sent.
        imageUrl: photo?.url ?? null,
      },
    ]);
    startReply(liveId, thread);
    type("", thread);
    setAttachment(null);
    setError(null);

    startTransition(async () => {
      const control = new AbortController();
      inFlight.current = control;
      let failure: ChatError | null = null;
      let finished = false;
      let wrote = false;
      try {
        for await (const event of transport.send(
          thread,
          { text, image: photo?.file },
          { signal: control.signal, idempotencyKey: crypto.randomUUID() },
        )) {
          if (control.signal.aborted) break;
          if (event.type === "error") {
            failure = event;
            break;
          }
          if (event.type === "tool_finished" && event.succeeded) wrote = true;
          if (event.type === "client_tool_call") {
            void runClientTool(event, thread);
            continue;
          }
          if (event.type !== "turn_finished") {
            apply(event, liveId, thread);
            continue;
          }
          finished = true;
          finish(event, optimisticId, liveId);
          if (photo) release(photo.url);
          break;
        }
      } catch (cause) {
        failure = chatErrorFrom(cause);
      } finally {
        if (inFlight.current === control) inFlight.current = null;
      }
      if (control.signal.aborted) return;
      // Something was written, so anything on screen behind this is stale.
      if (wrote) router.refresh();
      if (finished) return;

      // A limit says which ceiling tripped and when it resets, and an outage says the assistant is
      // unavailable. Both say more than this component could.
      setError(
        chatErrorLine(
          failure ?? {
            kind: "other",
            code: "ended",
            message: "Chat request failed.",
          },
        ),
      );
      // The turn was never recorded, so the screen must not keep it, and the person gets their words back.
      setMessages((current) => current.filter((m) => m.id !== optimisticId));
      discard(liveId);
      type(text, thread);
      // The preview was never released, so the same photo returns to the composer as it was.
      if (photo) setAttachment(photo);
    });
  }

  /** The stored turn replaces what was shown while it was written. */
  function finish(
    event: Extract<ChatEvent, { type: "turn_finished" }>,
    optimisticId: string,
    liveId: string,
  ) {
    const { reply } = event;
    if (!threads.some((t) => t.id === event.threadId))
      setUnnamed({ id: event.threadId, title: event.title });
    loaded.current = event.threadId;
    onThreadChange(event.threadId);
    // The stored message takes the optimistic one's place, so the photo now comes from its stored address
    // and the local preview can go.
    setMessages((current) => [
      ...current.map((m) => (m.id === optimisticId ? event.message : m)),
      reply,
    ]);
    keepAs(liveId, reply.id);
    setThreads((current) => [
      {
        id: event.threadId,
        title: event.title,
        updatedAt: reply.createdAt,
        slug: current.find((t) => t.id === event.threadId)?.slug ?? "",
      },
      ...current.filter((t) => t.id !== event.threadId),
    ]);
  }

  /** The question a reply answered, so a refused one can be asked again once allowed. */
  function questionBefore(replyId: string) {
    const found = messages.findIndex((m) => m.id === replyId);
    // A reply still being written is not in the transcript yet; it answers the last question.
    const index = found === -1 ? messages.length : found;
    for (let i = index - 1; i >= 0; i--)
      if (messages[i].fromUser) return messages[i].content;
    return "";
  }

  function replyView(message: AiChatMessage, streaming = false) {
    const extra = extras[message.id];
    return (
      <MessageView
        key={message.id}
        message={message}
        streaming={streaming}
        actions={extra?.actions}
        cards={extra?.cards}
        sources={extra?.sources}
        onOpenImage={(src) =>
          setLightbox({
            src,
            label: message.fromUser
              ? "Photo you sent"
              : "Photo from the assistant",
          })
        }
      >
        {extra?.refusals.map((requirement) => {
          const key = `${message.id}-${requirement.axis}-${requirement.access}`;
          return (
            <PermissionNeeded
              key={key}
              requirement={requirement}
              allowed={allows(consent, requirement)}
              busy={granting === key || pending}
              onAllow={() => void allow(key, requirement)}
              // eslint-disable-next-line react-hooks/refs -- runs when the button is pressed, not while rendering
              onSendAgain={() => void send(questionBefore(message.id))}
            />
          );
        })}
        {extra?.confirmations.map((confirmation) => (
          <ConfirmationCard
            key={confirmation.callId}
            confirmation={confirmation}
            onAnswer={(approve) =>
              void answer(message.id, confirmation, approve)
            }
          />
        ))}
      </MessageView>
    );
  }

  // The reply being written shows once it has something to show; until then the status line stands in.
  const liveExtras = live ? extras[live.id] : undefined;
  const liveReply: AiChatMessage | null =
    live &&
    (live.text ||
      liveExtras?.actions.length ||
      liveExtras?.cards.length ||
      liveExtras?.refusals.length ||
      liveExtras?.confirmations.length)
      ? { id: live.id, fromUser: false, content: live.text, createdAt: "" }
      : null;
  const status = !pending
    ? null
    : (live?.running.at(-1)?.label ??
      (live?.text ? null : "The assistant is writing…"));

  const missing = consentMissing(consent);
  const asking = missing && !notNow;
  const title = threads.find((t) => t.id === threadId)?.title;

  return (
    <div ref={root} className="flex h-full min-h-0 flex-col">
      {phone && (
        <div aria-hidden="true" className="flex justify-center pt-2">
          <span className="h-1 w-9 rounded-full bg-border" />
        </div>
      )}
      <ChatHeader
        phone={phone}
        history={view === "history"}
        title={title}
        onShowChat={showChat}
        onShowHistory={showHistory}
        onNew={startNew}
        onClose={onClose}
      />

      {!consentChecked ? (
        <div className="flex-1" />
      ) : view === "history" ? (
        <ViewTransition key="history" {...viewMotion}>
          <ConversationList
            threads={threads}
            activeId={threadId}
            search={search}
            onSearch={setSearch}
            onOpen={openThread}
            onRename={rename}
            onDelete={setDeleting}
          />
        </ViewTransition>
      ) : asking && consent ? (
        <AiPermissionGate
          consent={consent}
          onGranted={granted}
          onNotNow={chooseNotNow}
        />
      ) : (
        <ViewTransition key="chat" {...viewMotion}>
          <div
            ref={transcript}
            role="log"
            aria-label="Conversation"
            aria-live="polite"
            onScroll={(event) => {
              const el = event.currentTarget;
              stickToBottom.current =
                el.scrollHeight - el.scrollTop - el.clientHeight < 80;
            }}
            className="min-h-0 flex-1 space-y-5 overflow-y-auto overscroll-contain px-4 py-5"
          >
            {missing && (
              <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-b border-border pb-4 text-sm">
                <p className="text-muted-foreground">{NO_ACCESS_LINE}</p>
                <button
                  type="button"
                  onClick={() => {
                    writeNotNow(false);
                    setNotNow(false);
                  }}
                  className="text-link underline underline-offset-4"
                >
                  Allow access
                </button>
              </div>
            )}

            {hasOlder && (
              <div className="text-center">
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  disabled={loadingOlder || pending}
                  onClick={() => void loadOlder()}
                >
                  {loadingOlder ? "Loading…" : "Show earlier messages"}
                </button>
              </div>
            )}

            {messages.length === 0 ? (
              <EmptyState
                onPick={(prompt) => void send(prompt)}
                disabled={pending}
              />
            ) : (
              messages.map((message) => replyView(message))
            )}
            {liveReply && replyView(liveReply, true)}

            {status && (
              <div
                role="status"
                className="text-sm text-muted-foreground transition-opacity duration-medium ease-out starting:opacity-0"
              >
                {status}
              </div>
            )}

            {error && <ErrorNote>{error}</ErrorNote>}
          </div>

          <Composer
            textareaRef={textarea}
            text={input}
            onText={(text) => type(text, threadId)}
            attachment={attachment}
            onAttach={attach}
            onPreview={(src) => setLightbox({ src, label: "Photo to send" })}
            onSend={() => void send(input)}
            disabled={pending}
            keyboardHint={!phone}
          />
        </ViewTransition>
      )}

      <Lightbox image={lightbox} onClose={() => setLightbox(null)} />

      <ConfirmDialog
        open={deleting !== null}
        onClose={() => setDeleting(null)}
        onConfirm={confirmDelete}
        title="Delete this conversation?"
        errorFallback="Could not delete that conversation."
        description={
          deleting
            ? `"${deleting.title}" and its messages will be removed. This cannot be undone.`
            : ""
        }
        confirmLabel="Delete"
        pendingLabel="Deleting…"
      />
    </div>
  );
}
