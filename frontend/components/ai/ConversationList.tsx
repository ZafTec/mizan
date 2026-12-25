"use client";

import type { AiChatThread } from "@/lib/api/ai";
import { Field } from "@/components/ui/field";
import { cn } from "@/lib/utils";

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

export function ConversationList({
  threads,
  activeId,
  search,
  onSearch,
  onOpen,
  onDelete,
}: {
  threads: AiChatThread[];
  activeId: string | null;
  search: string;
  onSearch: (value: string) => void;
  onOpen: (id: string) => void;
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
                  <li key={thread.id} className="flex items-center">
                    <button
                      type="button"
                      onClick={() => onOpen(thread.id)}
                      aria-current={thread.id === activeId ? "true" : undefined}
                      className={cn(
                        "min-h-11 min-w-0 flex-1 truncate px-2 py-2.5 text-left text-sm transition-colors hover:bg-muted",
                        thread.id === activeId
                          ? "bg-muted font-semibold"
                          : "text-foreground",
                      )}
                    >
                      {thread.title}
                    </button>
                    <button
                      type="button"
                      onClick={() => onDelete(thread)}
                      aria-label={`Delete ${thread.title}`}
                      className="min-h-11 shrink-0 px-2 text-xs text-destructive transition-colors hover:bg-danger-wash"
                    >
                      Delete
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}
