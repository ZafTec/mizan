"use client";

import { Initial } from "@/components/ui/initial";
import { ArrowLeft } from "lucide-react";
import Link from "next/link";
import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  useTransition,
} from "react";
import { clientApi } from "@/lib/api.client";
import { cn } from "@/lib/utils";
import type { components } from "@/types/api.generated";
import { EmptyState } from "@/components/ui/states";
import { RowsSkeleton } from "@/components/ui/skeletons";

type Message = components["schemas"]["ChatMessageDto"];
type Conversation = components["schemas"]["ChatConversationDto"];

interface MessagingThreadProps {
  relationshipId: string;
  currentUserId: string;
  otherPartyName: string;
  otherPartyRoleLabel: string;
  canMessage: boolean;
  /** The list of conversations, for a screen that shows one thing at a time. */
  backHref?: string;
  className?: string;
}

const POLL_INTERVAL_MS = 15000;

function formatTime(iso: string) {
  try {
    const d = new Date(iso);
    return d.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
  } catch {
    return "";
  }
}

function sameDay(a: Date, b: Date) {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}

export default function MessagingThread({
  relationshipId,
  currentUserId,
  otherPartyName,
  otherPartyRoleLabel,
  canMessage,
  backHref,
  className,
}: MessagingThreadProps) {
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [input, setInput] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [pending, startTransition] = useTransition();
  // Pages fetched with "Show earlier messages". The poll refreshes only the newest page.
  const [older, setOlder] = useState<Message[]>([]);
  const [olderHasMore, setOlderHasMore] = useState<boolean | null>(null);
  const [loadingOlder, setLoadingOlder] = useState(false);
  const threadRef = useRef<HTMLDivElement>(null);
  const heightBeforeOlder = useRef<number | null>(null);
  const atEnd = useRef(true);

  const loadConversation = useCallback(async () => {
    try {
      const res = await clientApi<Conversation>(`/api/Chat/${relationshipId}`);
      setConversation(res);
      setError(null);
      // A hidden tab keeps asking, and a phone's list hides the thread, but nobody sees the messages there.
      // A lost one is said again by the next poll.
      if (
        document.visibilityState === "visible" &&
        threadRef.current?.offsetParent
      ) {
        clientApi(`/api/Chat/${relationshipId}/look`, { method: "POST" }).catch(
          () => {},
        );
      }
    } catch (err) {
      const msg =
        err instanceof Error ? err.message : "Failed to load messages";
      if (!msg.includes("404")) {
        setError(msg);
      }
    } finally {
      setLoading(false);
    }
  }, [relationshipId]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- another conversation starts empty and loading
    setLoading(true);
    setOlder([]);
    setOlderHasMore(null);
    loadConversation();
    const t = setInterval(loadConversation, POLL_INTERVAL_MS);
    const visible = () => {
      if (document.visibilityState === "visible") loadConversation();
    };
    document.addEventListener("visibilitychange", visible);
    return () => {
      clearInterval(t);
      document.removeEventListener("visibilitychange", visible);
    };
  }, [loadConversation]);

  const latest = conversation?.messages ?? [];
  const newestId = latest.at(-1)?.id;
  useEffect(() => {
    if (threadRef.current && newestId) {
      threadRef.current.scrollTo({
        top: threadRef.current.scrollHeight,
        behavior: "smooth",
      });
    }
  }, [newestId]);

  // The keyboard takes room from the thread, and the last message stays in sight.
  useEffect(() => {
    const thread = threadRef.current;
    if (!thread) return;
    const resized = new ResizeObserver(() => {
      if (atEnd.current) thread.scrollTop = thread.scrollHeight;
    });
    resized.observe(thread);
    return () => resized.disconnect();
  }, []);

  // Earlier messages go above what the person is reading, so it stays in place.
  useLayoutEffect(() => {
    const thread = threadRef.current;
    if (thread && heightBeforeOlder.current !== null) {
      thread.scrollTop += thread.scrollHeight - heightBeforeOlder.current;
      heightBeforeOlder.current = null;
    }
  }, [older]);

  const seen = new Set(older.map((m) => m.id));
  const messages = [...older, ...latest.filter((m) => !seen.has(m.id))];
  const hasOlder = olderHasMore ?? conversation?.hasOlder ?? false;

  async function loadOlder() {
    const first = messages[0];
    if (!first || loadingOlder) return;
    setLoadingOlder(true);
    try {
      const page = await clientApi<Conversation>(
        `/api/Chat/${relationshipId}?before=${encodeURIComponent(first.id)}`,
      );
      heightBeforeOlder.current = threadRef.current?.scrollHeight ?? null;
      setOlder((current) => [...page.messages, ...current]);
      setOlderHasMore(page.hasOlder);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Failed to load earlier messages",
      );
    } finally {
      setLoadingOlder(false);
    }
  }

  async function send() {
    const trimmed = input.trim();
    if (!trimmed || !conversation || pending) return;
    setInput("");
    startTransition(async () => {
      try {
        await clientApi<{ messageId: string }>("/api/Chat/send", {
          method: "POST",
          body: { conversationId: conversation.id, content: trimmed },
        });
        await loadConversation();
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to send message");
      }
    });
  }

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    send();
  }

  return (
    <section
      aria-label={`Conversation with ${otherPartyName}`}
      className={cn(
        "card flex min-h-0 flex-col max-lg:rounded-none max-lg:border-0 max-lg:bg-transparent",
        className,
      )}
    >
      <header className="flex items-center gap-3 border-b border-border pb-3 lg:p-4">
        {backHref && (
          <Link
            href={backHref}
            aria-label="All conversations"
            title="All conversations"
            className="-ml-3 -mr-2 flex h-11 w-11 shrink-0 items-center justify-center rounded-sm hover:bg-muted lg:hidden"
          >
            <ArrowLeft aria-hidden="true" size={19} strokeWidth={1.7} />
          </Link>
        )}
        <Initial name={otherPartyName} />
        <div className="flex-1">
          <p className="text-sm font-semibold text-foreground">
            {otherPartyName}
          </p>
          <p className="text-[11px] text-muted-foreground">
            {otherPartyRoleLabel}
          </p>
        </div>
        {!canMessage && (
          <span className="rounded-full border border-destructive/40 px-2 py-0.5 text-[10px] uppercase tracking-[0.14em] text-destructive">
            Read-only
          </span>
        )}
      </header>

      <div
        ref={threadRef}
        role="log"
        aria-label="Messages"
        // So the arrow keys can scroll it.
        tabIndex={0}
        onScroll={({ currentTarget: thread }) => {
          atEnd.current =
            thread.scrollHeight - thread.scrollTop - thread.clientHeight < 40;
        }}
        className="min-h-0 flex-1 space-y-3 overflow-y-auto py-4 lg:px-4"
      >
        {loading ? (
          <RowsSkeleton />
        ) : messages.length === 0 ? (
          <EmptyState>No messages yet. Say hello.</EmptyState>
        ) : (
          <>
            {hasOlder && (
              <div className="flex justify-center">
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  disabled={loadingOlder}
                  onClick={loadOlder}
                >
                  {loadingOlder ? "Loading…" : "Show earlier messages"}
                </button>
              </div>
            )}
            {messages.map((m, i) => {
              const isMine = m.senderId === currentUserId;
              const prev = messages[i - 1];
              const showDateSeparator =
                !prev || !sameDay(new Date(prev.sentAt), new Date(m.sentAt));
              return (
                <div key={m.id}>
                  {showDateSeparator && (
                    <div className="my-3 flex items-center gap-2 text-[11px] text-muted-foreground">
                      <span className="h-px flex-1 bg-border" />
                      {new Date(m.sentAt).toLocaleDateString(undefined, {
                        weekday: "short",
                        month: "short",
                        day: "numeric",
                      })}
                      <span className="h-px flex-1 bg-border" />
                    </div>
                  )}
                  <div
                    className={cn(
                      "flex gap-2",
                      isMine ? "flex-row-reverse" : "flex-row",
                    )}
                  >
                    <div
                      className={cn(
                        "max-w-[72%] rounded-md px-4 py-2.5 text-sm",
                        isMine
                          ? "bg-teal text-background"
                          : "bg-card text-foreground ring-1 ring-inset ring-border",
                      )}
                    >
                      <p className="whitespace-pre-wrap">{m.content}</p>
                      <p
                        className={cn(
                          "mt-0.5 text-right text-[10px]",
                          isMine
                            ? "text-background/85"
                            : "text-muted-foreground",
                        )}
                      >
                        {formatTime(m.sentAt)}
                      </p>
                    </div>
                  </div>
                </div>
              );
            })}
          </>
        )}
        {error && (
          <div className="rounded-md border border-destructive/40 bg-danger-wash px-4 py-3 text-sm text-destructive">
            {error}
          </div>
        )}
      </div>

      <form
        onSubmit={onSubmit}
        className="flex items-center gap-2 border-t border-border pt-3 lg:p-4"
      >
        <input
          aria-label="Message"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          // Not while one is sent: that would take the focus and close a phone's keyboard.
          disabled={!canMessage || !conversation}
          placeholder={
            canMessage
              ? "Type a message…"
              : "Messaging disabled for this relationship."
          }
          className="input min-w-0 flex-1"
          autoComplete="off"
        />
        <button
          type="submit"
          disabled={!canMessage || pending || !conversation || !input.trim()}
          className="btn-primary"
        >
          Send
        </button>
      </form>
    </section>
  );
}
