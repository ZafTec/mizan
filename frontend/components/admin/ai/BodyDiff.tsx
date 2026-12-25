"use client";

import { useMemo } from "react";
import { cn } from "@/lib/utils";

type Row = { kind: "same" | "added" | "removed"; text: string };

/**
 * A line-level diff, which is the granularity a prompt is actually reviewed
 * at. Anything cleverer would need a diff library for a screen that shows two
 * paragraphs of text.
 */
function diff(before: string, after: string): Row[] {
  const a = before.split("\n");
  const b = after.split("\n");
  const kept = new Set(b);
  const introduced = new Set(a);

  const removed: Row[] = a
    .filter((line) => !kept.has(line))
    .map((text) => ({ kind: "removed" as const, text }));

  const rows: Row[] = b.map((text) => ({
    kind: introduced.has(text) ? ("same" as const) : ("added" as const),
    text,
  }));

  return [...removed, ...rows];
}

export default function BodyDiff({
  live,
  draft,
  liveLabel,
  draftLabel,
}: {
  live: string;
  draft: string;
  liveLabel: string;
  draftLabel: string;
}) {
  const rows = useMemo(() => diff(live, draft), [live, draft]);
  const changed = rows.some((r) => r.kind !== "same");

  return (
    <section className="flex flex-col gap-3">
      <h2 className="log-section-header text-[16px] font-semibold">
        {liveLabel} → {draftLabel}
      </h2>

      {!changed ? (
        <p className="text-xs text-muted-foreground">
          The body is identical. Any difference is in the soft policy.
        </p>
      ) : (
        <div className="overflow-x-auto">
          <pre className="min-w-full font-mono text-[11px] leading-relaxed">
            {rows.map((row, i) => (
              <div
                key={`${row.kind}-${i}`}
                className={cn(
                  "whitespace-pre-wrap px-2",
                  row.kind === "added" && "bg-teal-soft text-teal",
                  row.kind === "removed" &&
                    "bg-danger-wash text-destructive line-through",
                  row.kind === "same" && "text-muted-foreground",
                )}
              >
                {row.kind === "added"
                  ? "+ "
                  : row.kind === "removed"
                    ? "- "
                    : "  "}
                {row.text || " "}
              </div>
            ))}
          </pre>
        </div>
      )}
    </section>
  );
}
