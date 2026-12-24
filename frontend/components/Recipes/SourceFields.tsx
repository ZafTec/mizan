"use client";

import { useId } from "react";

export type SourceDraft = { key: number; url: string; label: string };

/** The API holds ten; see RecipeSourceRules.MaxSources. */
const MAX_SOURCES = 10;

let nextKey = 0;
export function newSource(url = "", label = ""): SourceDraft {
  nextKey += 1;
  return { key: nextKey, url, label };
}

/** The sources to send: rows with no link are dropped. */
export function sourcesToSend(sources: SourceDraft[]) {
  return sources
    .filter((source) => source.url.trim())
    .map((source) => ({
      url: source.url.trim(),
      label: source.label.trim() || null,
    }));
}

/** Link and name inputs for where a recipe comes from. The API checks and cleans the link. */
export default function SourceFields({
  sources,
  onChange,
}: {
  sources: SourceDraft[];
  onChange: (sources: SourceDraft[]) => void;
}) {
  const id = useId();
  const set = (key: number, change: Partial<SourceDraft>) =>
    onChange(
      sources.map((source) =>
        source.key === key ? { ...source, ...change } : source,
      ),
    );

  return (
    <div className="space-y-4">
      {sources.map((source, index) => (
        <div
          key={source.key}
          className="grid items-end gap-3 sm:grid-cols-[minmax(0,3fr)_minmax(0,2fr)_auto]"
        >
          <div>
            <label htmlFor={`${id}-url-${source.key}`} className="label">
              Link{sources.length > 1 ? ` ${index + 1}` : ""}
            </label>
            <input
              id={`${id}-url-${source.key}`}
              className="input"
              inputMode="url"
              autoCapitalize="none"
              autoComplete="off"
              spellCheck={false}
              maxLength={2048}
              value={source.url}
              onChange={(e) => set(source.key, { url: e.target.value })}
              placeholder="https://youtu.be/…"
            />
          </div>
          <div>
            <label htmlFor={`${id}-label-${source.key}`} className="label">
              Made by{sources.length > 1 ? ` ${index + 1}` : ""} (optional)
            </label>
            <input
              id={`${id}-label-${source.key}`}
              className="input"
              maxLength={120}
              value={source.label}
              onChange={(e) => set(source.key, { label: e.target.value })}
              placeholder="e.g. Cooking from Spain"
            />
          </div>
          <button
            type="button"
            className="text-link min-h-11! justify-self-start"
            aria-label={`Remove link ${index + 1}`}
            onClick={() =>
              onChange(sources.filter((other) => other.key !== source.key))
            }
          >
            Remove
          </button>
        </div>
      ))}
      {sources.length < MAX_SOURCES && (
        <button
          type="button"
          className="text-link min-h-11!"
          onClick={() => onChange([...sources, newSource()])}
        >
          {sources.length === 0 ? "Add a link" : "Add another link"}
        </button>
      )}
    </div>
  );
}
