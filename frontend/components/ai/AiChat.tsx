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
  type FormEvent,
  type KeyboardEvent,
  ViewTransition,
} from "react";
import {
  ArrowLeft,
  History,
  SquarePen,
  ChevronDown,
  X,
  Plus,
  ArrowUp,
} from "lucide-react";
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
  type ReplyExtras,
  readNotNow,
  writeNotNow,
  NO_EXTRAS,
  type Confirmation,
  chatErrorLine,
  hasPassed,
  allows,
  NO_ACCESS_LINE,
} from "./chat";
import { MessageView } from "./MessageView";
import {
  PermissionNeeded,
  ConfirmationCard,
  PictureImage,
  Lightbox,
} from "./cards";
import { ConversationList } from "./ConversationList";
import { EmptyState } from "./EmptyChat";

const MAX_ROWS = 6;

/** The conversation and the list of conversations replace each other with a short fade. */
const PANEL_VIEW = "panel-view";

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
  const inFlight = useRef<AbortController | null>(null);
  useEffect(() => () => inFlight.current?.abort(), []);
  const [consent, setConsent] = useState<AiConsent | null>(null);
  const [consentChecked, setConsentChecked] = useState(false);
  const [notNow, setNotNow] = useState(false);
  const [granting, setGranting] = useState<string | null>(null);
  const [attachment, setAttachment] = useState<{
    file: File;
    url: string;
  } | null>(null);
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
  const fileInput = useRef<HTMLInputElement>(null);
  const historyButton = useRef<HTMLButtonElement>(null);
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

  // A thumbnail's address is a handle on memory. It is released when the photo is removed, when the server's
  // stored address replaces it in the transcript, or when the screen goes - never while something still shows it.
  const previews = useRef(new Set<string>());
  const preview = useCallback((file: File) => {
    const url = URL.createObjectURL(file);
    previews.current.add(url);
    return url;
  }, []);
  const release = useCallback((url: string) => {
    if (!previews.current.delete(url)) return;
    URL.revokeObjectURL(url);
  }, []);
  useEffect(
    () => () => {
      for (const url of previews.current) URL.revokeObjectURL(url);
      previews.current.clear();
    },
    [],
  );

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

  // The box grows with what is typed, up to a few lines, then scrolls.
  useLayoutEffect(() => {
    const el = textarea.current;
    if (!el) return;
    el.style.height = "auto";
    const line = parseFloat(getComputedStyle(el).lineHeight) || 20;
    el.style.height = `${Math.min(el.scrollHeight, line * MAX_ROWS + 24)}px`;
  }, [input]);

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
      case "client_tool_call":
        void runClientTool(event, thread);
        break;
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
    setLive({ id: liveId, threadId: thread, text: "", running: [] });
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
      setLive(null);
      setExtras((all) => {
        const rest = { ...all };
        delete rest[liveId];
        return rest;
      });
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
    loaded.current = event.threadId;
    onThreadChange(event.threadId);
    // The stored message takes the optimistic one's place, so the photo now comes from its stored address
    // and the local preview can go.
    setMessages((current) => [
      ...current.map((m) => (m.id === optimisticId ? event.message : m)),
      reply,
    ]);
    setLive(null);
    // What arrived with the reply moves to its stored id; a question it left unanswered is closed.
    setExtras((all) => {
      const rest = { ...all };
      const arrived = rest[liveId];
      delete rest[liveId];
      if (!arrived) return rest;
      rest[reply.id] = {
        ...arrived,
        confirmations: arrived.confirmations.map((c) =>
          c.state === "open" || c.state === "sending"
            ? { ...c, state: "closed" }
            : c,
        ),
      };
      return rest;
    });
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

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    void send(input);
  }

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    // Enter sends, Shift+Enter starts a new line. Not while an input method is still composing a word.
    if (
      event.key === "Enter" &&
      !event.shiftKey &&
      !event.nativeEvent.isComposing
    ) {
      event.preventDefault();
      void send(input);
    }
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
      <header className="flex items-center gap-1 border-b border-border py-2 pl-4 pr-2">
        {view === "history" ? (
          <>
            <button
              type="button"
              onClick={showChat}
              aria-label="Back to the conversation"
              title="Back to the conversation"
              className="-ml-2 flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted"
            >
              <ArrowLeft aria-hidden="true" size={19} strokeWidth={1.7} />
            </button>
            <h2
              id="assistant-title"
              className="min-w-0 flex-1 truncate text-base font-semibold"
            >
              Conversations
            </h2>
          </>
        ) : (
          <div className="min-w-0 flex-1">
            <h2
              id="assistant-title"
              className="text-base font-semibold leading-tight"
            >
              Mizan
            </h2>
            <p className="truncate text-xs text-muted-foreground">
              {title ?? "New conversation"}
            </p>
          </div>
        )}
        {view === "chat" && (
          <button
            ref={historyButton}
            type="button"
            onClick={() => switchView("history")}
            aria-pressed={false}
            aria-label="Past conversations"
            title="Past conversations"
            className="flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted"
          >
            <History aria-hidden="true" size={19} strokeWidth={1.7} />
          </button>
        )}
        <button
          type="button"
          onClick={startNew}
          aria-label="New conversation"
          title="New conversation"
          className="flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted"
        >
          <SquarePen aria-hidden="true" size={18} strokeWidth={1.7} />
        </button>
        <button
          type="button"
          onClick={onClose}
          aria-label="Close assistant"
          title="Close assistant"
          className="flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted"
        >
          {phone ? (
            <ChevronDown aria-hidden="true" size={20} strokeWidth={1.7} />
          ) : (
            <X aria-hidden="true" size={19} strokeWidth={1.7} />
          )}
        </button>
      </header>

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

          <form
            onSubmit={onSubmit}
            className="space-y-2 border-t border-border p-3 pb-[calc(0.75rem+env(safe-area-inset-bottom,0px))]"
          >
            {attachment && (
              <div className="flex items-center gap-3">
                <button
                  type="button"
                  onClick={() =>
                    setLightbox({ src: attachment.url, label: "Photo to send" })
                  }
                  aria-label="Preview the photo to send"
                  className="relative h-14 w-14 shrink-0 overflow-hidden rounded-sm border border-border"
                >
                  <PictureImage
                    src={attachment.url}
                    alt=""
                    className="object-cover"
                  />
                </button>
                <span className="min-w-0 flex-1 truncate text-sm text-muted-foreground">
                  {attachment.file.name}
                </span>
                <button
                  type="button"
                  onClick={() => attach(null)}
                  aria-label="Remove photo"
                  className="flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted"
                >
                  <X aria-hidden="true" size={18} strokeWidth={1.7} />
                </button>
              </div>
            )}

            <div className="rounded-md border border-border bg-background transition-colors focus-within:border-foreground">
              <input
                ref={fileInput}
                type="file"
                accept="image/jpeg,image/png,image/webp"
                className="hidden"
                aria-label="Choose a photo"
                onChange={(event) => {
                  const picked = event.target.files?.[0] ?? null;
                  event.target.value = "";
                  if (picked) attach(picked);
                }}
              />
              <label htmlFor="ai-message" className="sr-only">
                Message the assistant
              </label>
              <textarea
                id="ai-message"
                ref={textarea}
                value={input}
                rows={1}
                onChange={(event) => type(event.target.value, threadId)}
                onKeyDown={onKeyDown}
                disabled={pending}
                placeholder={
                  attachment
                    ? "Say something about it (optional)"
                    : "Ask, log or plan…"
                }
                className="block w-full resize-none bg-transparent px-4 pb-1 pt-3 leading-6 text-foreground outline-none placeholder:text-muted-foreground disabled:opacity-60"
              />
              <div className="flex items-center justify-between px-2 pb-2">
                <button
                  type="button"
                  onClick={() => fileInput.current?.click()}
                  disabled={pending}
                  aria-label="Attach a photo"
                  title="Attach a photo"
                  className="flex size-11 items-center justify-center rounded-sm text-muted-foreground transition-colors hover:bg-muted hover:text-foreground disabled:opacity-60"
                >
                  <Plus aria-hidden="true" size={20} strokeWidth={1.7} />
                </button>
                <button
                  type="submit"
                  disabled={pending || (!input.trim() && !attachment)}
                  aria-label="Send"
                  className="flex size-11 items-center justify-center rounded-full bg-teal text-background transition-colors hover:bg-teal/85 disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <ArrowUp aria-hidden="true" size={18} strokeWidth={2} />
                </button>
              </div>
            </div>
            {!phone && (
              <p className="text-xs text-muted-foreground">
                Enter sends. Shift and Enter start a new line.
              </p>
            )}
          </form>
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
