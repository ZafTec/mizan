"use client";

import { type ReactNode, useState } from "react";
import { Check, Copy, CircleAlert } from "lucide-react";
import type { AiChatMessage, AiCard, AiSource } from "@/lib/api/ai";
import { cn } from "@/lib/utils";
import AiMarkdown from "@/components/ai/AiMarkdown";
import AiCardList from "@/components/ai/cards/AiCardView";
import type { ToolActivity } from "./chat";
import { timeLabel } from "./ConversationList";
import { PictureImage } from "./cards";
import ReportAnswerDialog from "./ReportAnswerDialog";

export function MessageView({
  message,
  streaming = false,
  actions,
  cards,
  sources,
  onOpenImage,
  children,
}: {
  message: AiChatMessage;
  /** Still arriving: nothing to copy or report yet, and no empty bubble before the first words. */
  streaming?: boolean;
  actions?: ToolActivity[];
  cards?: AiCard[];
  sources?: AiSource[];
  onOpenImage: (src: string) => void;
  children?: ReactNode;
}) {
  const [copied, setCopied] = useState(false);
  const mine = message.fromUser;

  async function copy() {
    try {
      await navigator.clipboard.writeText(message.content);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1500);
    } catch {
      // Copying is a courtesy; a browser that refuses leaves the text selectable.
    }
  }

  return (
    <article
      aria-label={mine ? "You said" : "The assistant replied"}
      className={cn(
        "flex flex-col gap-1 transition-[opacity,translate] duration-medium ease-out starting:translate-y-1 starting:opacity-0",
        mine ? "items-end" : "items-start",
      )}
    >
      <p className="text-xs text-muted-foreground">
        {mine ? "You" : "Assistant"}
        {timeLabel(message.createdAt) && (
          <>
            {" "}
            ·{" "}
            <time dateTime={message.createdAt}>
              {timeLabel(message.createdAt)}
            </time>
          </>
        )}
      </p>
      {(!streaming || message.content) && (
        <div
          className={cn(
            "max-w-[92%] space-y-2 rounded-md px-3.5 py-2.5 text-sm leading-relaxed",
            mine
              ? "whitespace-pre-wrap bg-primary text-primary-foreground"
              : "border border-border bg-background",
          )}
        >
          {message.imageUrl && (
            <button
              type="button"
              onClick={() => onOpenImage(message.imageUrl!)}
              aria-label="Open photo"
              className="block overflow-hidden rounded-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
            >
              <PictureImage
                src={message.imageUrl}
                alt="Photo in the conversation"
                inline
                className="max-h-60 w-auto max-w-full cursor-zoom-in object-contain"
              />
            </button>
          )}
          {/* Only the assistant writes markdown. A user's asterisks are asterisks. */}
          {message.content &&
            (mine ? message.content : <AiMarkdown content={message.content} />)}
        </div>
      )}
      {!mine && !streaming && message.content && (
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={copy}
            className="tap flex items-center gap-1.5 px-1 text-xs text-muted-foreground hover:text-foreground"
          >
            {copied ? (
              <Check aria-hidden="true" size={13} strokeWidth={1.9} />
            ) : (
              <Copy aria-hidden="true" size={13} strokeWidth={1.7} />
            )}
            {copied ? "Copied" : "Copy"}
          </button>
          <ReportAnswerDialog answerId={message.id} />
        </div>
      )}
      {cards && cards.length > 0 && <AiCardList cards={cards} />}
      {actions && actions.length > 0 && (
        <ul className="space-y-1">
          {actions.map((action) => (
            <li
              key={action.callId}
              className={cn(
                "flex items-start gap-2 text-xs",
                action.succeeded ? "text-teal" : "text-destructive",
              )}
            >
              {action.succeeded ? (
                <Check
                  aria-hidden="true"
                  size={13}
                  strokeWidth={1.9}
                  className="mt-0.5 shrink-0"
                />
              ) : (
                <CircleAlert
                  aria-hidden="true"
                  size={13}
                  strokeWidth={1.7}
                  className="mt-0.5 shrink-0"
                />
              )}
              <span>{action.label}</span>
            </li>
          ))}
        </ul>
      )}
      {sources && sources.length > 0 && (
        <ul aria-label="Sources" className="space-y-1 px-1">
          {sources.map((source) => (
            <li key={source.url}>
              <a
                href={source.url}
                target="_blank"
                rel="noopener noreferrer"
                className="tap text-xs text-muted-foreground underline underline-offset-2 hover:text-foreground"
              >
                Source: {source.title}, {source.publisher}, {source.year}
                <span className="sr-only"> (opens in a new tab)</span>
              </a>
            </li>
          ))}
        </ul>
      )}
      {children}
    </article>
  );
}
