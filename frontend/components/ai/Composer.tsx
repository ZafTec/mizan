"use client";

import {
  useLayoutEffect,
  useRef,
  type KeyboardEvent,
  type RefObject,
} from "react";
import { ArrowUp, Plus, X } from "lucide-react";
import { PictureImage } from "./cards";

const MAX_ROWS = 6;

/** A photo waiting to be sent, and the local address it is shown from. */
export interface Attachment {
  file: File;
  url: string;
}

/** What the person says next: words, a photo, or both. */
export function Composer({
  textareaRef,
  text,
  onText,
  attachment,
  onAttach,
  onPreview,
  onSend,
  disabled,
  keyboardHint,
}: {
  textareaRef: RefObject<HTMLTextAreaElement | null>;
  text: string;
  onText: (text: string) => void;
  attachment: Attachment | null;
  onAttach: (file: File | null) => void;
  onPreview: (src: string) => void;
  onSend: () => void;
  disabled: boolean;
  keyboardHint: boolean;
}) {
  const fileInput = useRef<HTMLInputElement>(null);

  // The box grows with what is typed, up to a few lines, then scrolls.
  useLayoutEffect(() => {
    const el = textareaRef.current;
    if (!el) return;
    el.style.height = "auto";
    const line = parseFloat(getComputedStyle(el).lineHeight) || 20;
    el.style.height = `${Math.min(el.scrollHeight, line * MAX_ROWS + 24)}px`;
  }, [text, textareaRef]);

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    // Enter sends, Shift+Enter starts a new line. Not while an input method is still composing a word.
    if (
      event.key === "Enter" &&
      !event.shiftKey &&
      !event.nativeEvent.isComposing
    ) {
      event.preventDefault();
      onSend();
    }
  }

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        onSend();
      }}
      className="space-y-2 border-t border-border p-3 pb-[calc(0.75rem+env(safe-area-inset-bottom,0px))]"
    >
      {attachment && (
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={() => onPreview(attachment.url)}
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
            onClick={() => onAttach(null)}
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
            if (picked) onAttach(picked);
          }}
        />
        <label htmlFor="ai-message" className="sr-only">
          Message the assistant
        </label>
        <textarea
          id="ai-message"
          ref={textareaRef}
          value={text}
          rows={1}
          onChange={(event) => onText(event.target.value)}
          onKeyDown={onKeyDown}
          disabled={disabled}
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
            disabled={disabled}
            aria-label="Attach a photo"
            title="Attach a photo"
            className="flex size-11 items-center justify-center rounded-sm text-muted-foreground transition-colors hover:bg-muted hover:text-foreground disabled:opacity-60"
          >
            <Plus aria-hidden="true" size={20} strokeWidth={1.7} />
          </button>
          <button
            type="submit"
            disabled={disabled || (!text.trim() && !attachment)}
            aria-label="Send"
            className="flex size-11 items-center justify-center rounded-full bg-teal text-background transition-colors hover:bg-teal/85 disabled:cursor-not-allowed disabled:opacity-40"
          >
            <ArrowUp aria-hidden="true" size={18} strokeWidth={2} />
          </button>
        </div>
      </div>
      {keyboardHint && (
        <p className="text-xs text-muted-foreground">
          Enter sends. Shift and Enter start a new line.
        </p>
      )}
    </form>
  );
}
