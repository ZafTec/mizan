"use client";

import { useId, useRef, useState, type KeyboardEvent } from "react";
import Link from "next/link";
import { Camera, Mic, Plus, Search } from "lucide-react";
import type { FoodAnalysis } from "@/lib/api/food-photo";
import { useSubscription } from "@/lib/hooks/useSubscription";
import {
  askAssistant,
  assistantPaused,
  readsAsSentence,
  resumeAssistant,
} from "../assistant";
import type { PickerItem } from "../logging";
import { useFoodSearch } from "./useFoodSearch";
import { useSpeech } from "./useSpeech";

export const MAX_DESCRIPTION = 600;

type Notice =
  | { tone: "info" | "error"; text: string; retry?: boolean }
  | { tone: "allowance" };

type Option =
  | { kind: "assistant"; id: string }
  | { kind: "item"; id: string; item: PickerItem };

function itemDetail(item: PickerItem): string {
  if (item.kind === "recipe")
    return item.calories == null
      ? "Recipe · nutrition unknown"
      : `Recipe · ${Math.round(item.calories)} kcal / serving${item.protein != null ? ` · ${Math.round(item.protein)} g protein` : ""}`;
  return `${item.detail === "Food" ? "" : `${item.detail} · `}${item.calories == null ? "" : `${Math.round(item.calories)} kcal`}${item.protein != null ? ` · ${Math.round(item.protein)} g protein` : ""} per 100 g`;
}

/**
 * The sheet's one box to add food (#247). Typing searches foods and recipes at once and the matches stand in
 * for the tabs. A sentence, the mic and a photo go to the assistant, whose proposal lands in the meal. The
 * assistant may be down: then the box says so and searches the same words, and stays on search for a while.
 */
export default function AddBox({
  value,
  onChange,
  onPick,
  onProposal,
  onBusyChange,
  onFocus,
  disabled,
}: {
  value: string;
  onChange: (value: string) => void;
  onPick: (item: PickerItem) => void;
  onProposal: (analysis: FoodAnalysis, source: "text" | "photo") => void;
  onBusyChange?: (busy: boolean) => void;
  onFocus?: () => void;
  disabled?: boolean;
}) {
  const id = useId();
  const input = useRef<HTMLInputElement>(null);
  const fileInput = useRef<HTMLInputElement>(null);
  const request = useRef(0);
  const { isPro } = useSubscription();
  const [asking, setAsking] = useState<"text" | "photo" | null>(null);
  const [notice, setNotice] = useState<Notice | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [active, setActive] = useState(-1);
  const [paused, setPaused] = useState(() => assistantPaused());
  const { result, loading } = useFoodSearch(value, attempt);
  const speech = useSpeech((text) => {
    onChange(text);
    void ask({ text });
  });

  const term = value.trim();
  const offerAssistant = term.length > 0 && !paused;
  const options: Option[] = [
    ...(offerAssistant
      ? [{ kind: "assistant", id: `${id}-ask` } as const]
      : []),
    ...(result?.items ?? []).map(
      (item) =>
        ({ kind: "item", id: `${id}-${item.kind}-${item.id}`, item }) as const,
    ),
  ];
  // A sentence starts on the assistant; a name starts on its first match.
  const preferred =
    offerAssistant && !readsAsSentence(term) && (result?.items.length ?? 0) > 0
      ? 1
      : 0;
  const activeIndex = Math.min(
    active < 0 ? preferred : active,
    Math.max(0, options.length - 1),
  );

  function setBusy(kind: "text" | "photo" | null) {
    setAsking(kind);
    onBusyChange?.(kind !== null);
  }

  async function ask(source: { text: string } | { photo: File }) {
    if ("text" in source && !source.text.trim()) return;
    if (assistantPaused()) {
      setPaused(true);
      setNotice({
        tone: "info",
        text:
          "photo" in source
            ? "The assistant is paused after it stopped answering. Search for what you ate instead."
            : "The assistant is paused after it stopped answering, so these are search results.",
        retry: true,
      });
      if ("photo" in source) input.current?.focus();
      return;
    }
    const mine = ++request.current;
    setBusy("text" in source ? "text" : "photo");
    setNotice(null);
    const outcome = await askAssistant(
      "text" in source ? { text: source.text.trim() } : source,
    );
    if (mine !== request.current) return;
    setBusy(null);
    switch (outcome.kind) {
      case "proposal":
        onProposal(outcome.analysis, "text" in source ? "text" : "photo");
        if ("text" in source) onChange("");
        setActive(-1);
        return;
      case "empty":
        setNotice({
          tone: "error",
          text:
            "photo" in source
              ? "I could not tell what that was. Try typing it."
              : "I could not find any food in that. Try naming what you ate.",
        });
        return;
      case "allowance":
        setNotice(
          isPro
            ? {
                tone: "error",
                text: "You have used today's estimates. Search still works.",
              }
            : { tone: "allowance" },
        );
        return;
      case "refused":
        setNotice({ tone: "error", text: outcome.message });
        return;
      case "down":
        setPaused(true);
        setNotice({
          tone: "info",
          text:
            "photo" in source
              ? `${outcome.message} Search for what you ate instead.`
              : `${outcome.message} These are search results instead.`,
          retry: true,
        });
        input.current?.focus();
        return;
    }
  }

  function cancel() {
    request.current++;
    setBusy(null);
    setNotice({ tone: "info", text: "Stopped. Search results are below." });
  }

  function choose(option: Option | undefined) {
    if (!option) return;
    if (option.kind === "assistant") void ask({ text: term });
    else {
      onPick(option.item);
      onChange("");
      setActive(-1);
      setNotice(null);
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === "ArrowDown" && options.length) {
      event.preventDefault();
      setActive((activeIndex + 1) % options.length);
    } else if (event.key === "ArrowUp" && options.length) {
      event.preventDefault();
      setActive((activeIndex - 1 + options.length) % options.length);
    } else if (event.key === "Enter") {
      event.preventDefault();
      if (!term || asking) return;
      // Before the matches arrive, Enter on a sentence asks; on a name it waits for a match.
      if (!options.length) return;
      choose(options[activeIndex]);
    } else if (event.key === "Escape" && value) {
      event.preventDefault();
      event.stopPropagation();
      onChange("");
      setActive(-1);
    }
  }

  const busy = asking !== null;
  const listId = `${id}-results`;
  const open = term.length > 0;

  return (
    <section aria-label="Add food" className="space-y-2">
      <div className="relative">
        <label htmlFor={id} className="sr-only">
          Add food: search, or describe what you ate
        </label>
        <Search
          aria-hidden="true"
          size={17}
          strokeWidth={1.7}
          className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground"
        />
        <input
          ref={input}
          id={id}
          type="text"
          role="combobox"
          aria-expanded={open}
          aria-controls={listId}
          aria-autocomplete="list"
          aria-activedescendant={
            open && options[activeIndex] ? options[activeIndex].id : undefined
          }
          aria-describedby={`${id}-hint`}
          autoComplete="off"
          enterKeyHint={readsAsSentence(term) && !paused ? "send" : "search"}
          maxLength={MAX_DESCRIPTION}
          value={speech.listening && speech.heard ? speech.heard : value}
          disabled={disabled || busy}
          placeholder="Add food, or say what you ate"
          onFocus={onFocus}
          onChange={(event) => {
            onChange(event.target.value);
            setActive(-1);
            if (notice?.tone !== "info" || !notice.retry) setNotice(null);
          }}
          onKeyDown={onKeyDown}
          className={`input min-h-12 w-full pl-10 ${offerAssistant && readsAsSentence(term) ? "pr-[210px] max-sm:pr-[100px]" : "pr-[100px]"}`}
        />
        <div className="absolute right-1 top-1/2 flex -translate-y-1/2 items-center gap-0.5">
          {offerAssistant && readsAsSentence(term) && !busy && (
            <button
              type="button"
              onClick={() => void ask({ text: term })}
              className="hidden sm:inline-flex items-center rounded-[2px] bg-teal-soft px-2 py-1 text-[11px] font-semibold text-chart-1 hover:bg-muted whitespace-nowrap"
            >
              ↵ Ask assistant
            </button>
          )}
          {speech.supported && (
            <button
              type="button"
              disabled={disabled || busy}
              aria-pressed={speech.listening}
              aria-label={
                speech.listening ? "Stop listening" : "Say what you ate"
              }
              onClick={() =>
                speech.listening ? speech.stop() : speech.start()
              }
              className={`icon-button ${speech.listening ? "text-brand-700 dark:text-brand-300" : ""}`}
            >
              <Mic aria-hidden="true" size={18} strokeWidth={1.7} />
            </button>
          )}
          <button
            type="button"
            disabled={disabled || busy}
            aria-label="Add a photo of your meal"
            onClick={() => fileInput.current?.click()}
            className="icon-button"
          >
            <Camera aria-hidden="true" size={18} strokeWidth={1.7} />
          </button>
        </div>
        <input
          ref={fileInput}
          type="file"
          accept="image/jpeg,image/png,image/webp"
          capture="environment"
          className="hidden"
          aria-label="Meal photo"
          tabIndex={-1}
          onChange={(event) => {
            const file = event.target.files?.[0];
            event.target.value = "";
            if (file) void ask({ photo: file });
          }}
        />
      </div>
      <p id={`${id}-hint`} className="sr-only">
        Type to search. A sentence, the mic or a photo goes to the assistant,
        and you check what it proposes before anything is saved.
      </p>

      {speech.listening && (
        <p role="status" className="text-xs text-muted-foreground">
          Listening… Say what you ate, then pause.
        </p>
      )}
      {speech.error && !speech.listening && (
        <p
          role="alert"
          className="text-xs text-burnt-peach-700 dark:text-burnt-peach-300"
        >
          {speech.error}
        </p>
      )}

      {busy && (
        <div
          role="status"
          aria-live="polite"
          className="flex items-center justify-between gap-3 border-y border-border py-2 text-sm"
          data-testid="assistant-working"
        >
          <span>
            {asking === "photo"
              ? "Reading your photo…"
              : "Reading your description…"}
          </span>
          <button type="button" onClick={cancel} className="btn-ghost min-h-11">
            Stop
          </button>
        </div>
      )}

      {notice &&
        (notice.tone === "allowance" ? (
          <div
            role="note"
            className="space-y-2 border-y border-border py-3 text-sm"
          >
            <p className="font-semibold">
              You have used today&apos;s free estimates
            </p>
            <p className="text-muted-foreground">
              Free includes three a day. Pro turns many more sentences and
              photos into meals for you to check. Searching foods and recipes
              stays free.
            </p>
            <div className="flex flex-wrap gap-2">
              <Link
                href="/billing?checkout=pro"
                className="btn-primary min-h-11"
              >
                See Pro
              </Link>
              <button
                type="button"
                onClick={() => setNotice(null)}
                className="btn-ghost min-h-11"
              >
                Not now
              </button>
            </div>
          </div>
        ) : (
          <div
            role={notice.tone === "error" ? "alert" : "status"}
            className={`flex flex-wrap items-center justify-between gap-x-3 text-sm ${
              notice.tone === "error"
                ? "text-burnt-peach-700 dark:text-burnt-peach-300"
                : "text-muted-foreground"
            }`}
          >
            <p className="py-1">{notice.text}</p>
            {notice.retry && (
              <button
                type="button"
                className="text-link"
                onClick={() => {
                  resumeAssistant();
                  setPaused(false);
                  setNotice(null);
                  if (term) void ask({ text: term });
                }}
              >
                Try the assistant again
              </button>
            )}
          </div>
        ))}

      {open && !busy && (
        <div>
          <ul
            id={listId}
            role="listbox"
            aria-label={`Results for ${term}`}
            aria-busy={loading}
            className="divide-y divide-border border-y border-border"
          >
            {options.map((option, index) => (
              <li
                key={option.id}
                id={option.id}
                role="option"
                aria-selected={index === activeIndex}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => choose(option)}
                className={`flex min-h-14 cursor-pointer items-center gap-3 px-1 py-2 ${
                  index === activeIndex ? "bg-muted" : "hover:bg-muted"
                }`}
              >
                {option.kind === "assistant" ? (
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-medium">
                      Ask the assistant
                    </span>
                    <span className="mt-0.5 block truncate text-xs text-muted-foreground">
                      “{term}” becomes items you can check
                    </span>
                  </span>
                ) : (
                  <>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-medium">
                        {option.item.name}
                      </span>
                      <span className="mt-0.5 block truncate text-xs text-muted-foreground">
                        {itemDetail(option.item)}
                      </span>
                    </span>
                    <Plus
                      aria-hidden="true"
                      size={18}
                      strokeWidth={1.7}
                      className="shrink-0 text-brand-700 dark:text-brand-300"
                    />
                  </>
                )}
              </li>
            ))}
          </ul>
          {loading && (
            <p className="py-3 text-sm text-muted-foreground" role="status">
              Searching…
            </p>
          )}
          {result?.error && (
            <div
              role="alert"
              className="flex items-center justify-between gap-3 py-2 text-sm text-burnt-peach-700 dark:text-burnt-peach-300"
            >
              <p>{result.error}</p>
              <button
                type="button"
                className="min-h-11 shrink-0 underline underline-offset-4"
                onClick={() => setAttempt((count) => count + 1)}
              >
                Try again
              </button>
            </div>
          )}
          {result && !result.error && result.items.length === 0 && (
            <p className="py-3 text-sm text-muted-foreground">
              No food or recipe matches “{term}”.
              {paused ? " Add it as a custom food in Foods." : ""}
            </p>
          )}
        </div>
      )}
    </section>
  );
}
