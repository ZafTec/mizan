"use client";

import { useRef, useState, type FormEvent } from "react";
import { Pencil, Trash2 } from "lucide-react";
import type { AiChatThread } from "@/lib/api/ai";
import { Field } from "@/components/ui/field";
import { getErrorMessage } from "@/lib/toast";
import { cn } from "@/lib/utils";

/** The longest name the API takes (ChatTitle.MaxLength). */
const MAX_NAME = 80;

export function timeLabel(iso: string) {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return "";
  return date.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
}

function sameDay(iso: string, now: Date) {
  const date = new Date(iso);
  return (
    date.getFullYear() === now.getFullYear() &&
    date.getMonth() === now.getMonth() &&
    date.getDate() === now.getDate()
  );
}

/** One conversation: open it, give it a name, or delete it. Renaming happens in the row itself. */
function ConversationRow({
  thread,
  active,
  onOpen,
  onRename,
  onDelete,
}: {
  thread: AiChatThread;
  active: boolean;
  onOpen: (id: string) => void;
  onRename: (thread: AiChatThread, title: string) => Promise<void>;
  onDelete: (thread: AiChatThread) => void;
}) {
  const [editing, setEditing] = useState(false);
  const [title, setTitle] = useState(thread.title);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const renameButton = useRef<HTMLButtonElement>(null);

  function stop() {
    setEditing(false);
    setError(null);
    requestAnimationFrame(() => renameButton.current?.focus());
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (saving) return;
    if (title.trim() === thread.title) return stop();
    setSaving(true);
    try {
      await onRename(thread, title);
      stop();
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not rename the conversation."));
    } finally {
      setSaving(false);
    }
  }

  if (editing)
    return (
      <li className="px-2 py-2">
        <form
          onSubmit={save}
          onKeyDown={(event) => {
            // Escape leaves the name as it was; the panel stays open.
            if (event.key !== "Escape") return;
            event.stopPropagation();
            stop();
          }}
          className="flex flex-wrap items-end gap-2"
        >
          <Field
            className="min-w-0 flex-1 basis-40"
            label="Conversation name"
            error={error ?? undefined}
          >
            <input
              autoFocus
              value={title}
              maxLength={MAX_NAME}
              required
              onChange={(event) => setTitle(event.target.value)}
              onFocus={(event) => event.target.select()}
              enterKeyHint="done"
              className="input min-h-11 w-full"
            />
          </Field>
          <button
            type="submit"
            disabled={saving || !title.trim()}
            className="btn-primary min-h-12.5"
          >
            {saving ? "Saving…" : "Save"}
          </button>
          <button
            type="button"
            onClick={stop}
            className="btn-secondary min-h-12.5"
          >
            Cancel
          </button>
        </form>
      </li>
    );

  return (
    <li className="flex items-center">
      <button
        type="button"
        onClick={() => onOpen(thread.id)}
        aria-current={active ? "true" : undefined}
        className={cn(
          "min-h-11 min-w-0 flex-1 truncate px-2 py-2.5 text-left text-sm transition-colors hover:bg-muted",
          active ? "bg-muted font-semibold" : "text-foreground",
        )}
      >
        {thread.title}
      </button>
      <button
        ref={renameButton}
        type="button"
        onClick={() => {
          setTitle(thread.title);
          setEditing(true);
        }}
        aria-label={`Rename ${thread.title}`}
        title="Rename"
        className="flex h-11 w-11 shrink-0 items-center justify-center text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
      >
        <Pencil aria-hidden="true" size={16} strokeWidth={1.7} />
      </button>
      <button
        type="button"
        onClick={() => onDelete(thread)}
        aria-label={`Delete ${thread.title}`}
        title="Delete"
        className="flex h-11 w-11 shrink-0 items-center justify-center text-destructive transition-colors hover:bg-danger-wash"
      >
        <Trash2 aria-hidden="true" size={16} strokeWidth={1.7} />
      </button>
    </li>
  );
}

export function ConversationList({
  threads,
  activeId,
  search,
  onSearch,
  onOpen,
  onRename,
  onDelete,
}: {
  threads: AiChatThread[];
  activeId: string | null;
  search: string;
  onSearch: (value: string) => void;
  onOpen: (id: string) => void;
  onRename: (thread: AiChatThread, title: string) => Promise<void>;
  onDelete: (thread: AiChatThread) => void;
}) {
  const query = search.trim().toLowerCase();
  const shown = query
    ? threads.filter((t) => t.title.toLowerCase().includes(query))
    : threads;
  const now = new Date();
  const groups = [
    { label: "Today", items: shown.filter((t) => sameDay(t.updatedAt, now)) },
    {
      label: "Earlier",
      items: shown.filter((t) => !sameDay(t.updatedAt, now)),
    },
  ].filter((group) => group.items.length > 0);

  return (
    <section
      aria-label="Conversations"
      className="flex min-h-0 flex-1 flex-col"
    >
      <Field className="px-4 pb-2 pt-3" label="Search conversations" hideLabel>
        <input
          id="assistant-search"
          type="search"
          value={search}
          onChange={(event) => onSearch(event.target.value)}
          placeholder="Search conversations"
          className="input min-h-11 w-full"
        />
      </Field>
      {threads.length === 0 ? (
        <p className="px-4 py-3 text-sm text-muted-foreground">
          Your conversations will be listed here.
        </p>
      ) : groups.length === 0 ? (
        <p className="px-4 py-3 text-sm text-muted-foreground">
          No conversation matches that.
        </p>
      ) : (
        <div className="min-h-0 flex-1 overflow-y-auto px-2 pb-4">
          {groups.map((group) => (
            <div key={group.label} className="pt-3">
              <h3 className="eyebrow px-2 pb-1">{group.label}</h3>
              <ul className="divide-y divide-border border-y border-border">
                {group.items.map((thread) => (
                  <ConversationRow
                    key={thread.id}
                    thread={thread}
                    active={thread.id === activeId}
                    onOpen={onOpen}
                    onRename={onRename}
                    onDelete={onDelete}
                  />
                ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}
