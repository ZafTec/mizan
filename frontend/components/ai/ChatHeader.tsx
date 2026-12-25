"use client";

import { ArrowLeft, ChevronDown, History, SquarePen, X } from "lucide-react";

/** Names the conversation on screen and switches to the past ones or a new one. */
export function ChatHeader({
  phone,
  history,
  title,
  onShowChat,
  onShowHistory,
  onNew,
  onClose,
}: {
  phone: boolean;
  /** True while the list of past conversations is showing. */
  history: boolean;
  title: string | undefined;
  onShowChat: () => void;
  onShowHistory: () => void;
  onNew: () => void;
  onClose: () => void;
}) {
  return (
    <header className="flex items-center gap-1 border-b border-border py-2 pl-4 pr-2">
      {history ? (
        <>
          <button
            type="button"
            onClick={onShowChat}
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
      {!history && (
        <button
          type="button"
          onClick={onShowHistory}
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
        onClick={onNew}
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
  );
}
