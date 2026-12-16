"use client";

import {
  useMealDraft,
  clearDraft,
  draftItemCount,
} from "@/components/logging/mealDraft";
import { openLogEntry } from "@/components/logging/LogEntryButton";
import { formatLogDate } from "@/lib/log-date";
import { formatMealType } from "@/lib/utils/mealType";

/**
 * The bar that keeps a meal the person closed without logging (#250): "Lunch draft, 4 items", with Resume and
 * Discard. It floats above the bottom bar on a phone and at the foot of the page on a wider screen.
 */
export default function DraftBar({
  userId,
  today,
}: {
  userId: string;
  today: string;
}) {
  const draft = useMealDraft(userId);
  const count = draftItemCount(draft);
  if (!draft || count === 0) return null;
  const meal = formatMealType(draft.mealType);
  const day =
    draft.date === today
      ? ""
      : ` for ${formatLogDate(draft.date, { weekday: "short", month: "short", day: "numeric" })}`;
  return (
    <>
      {/* Room under the last row, so the bar never covers it. */}
      <div aria-hidden="true" className="h-20" />
      <section
        aria-label="Unsaved meal"
        data-testid="draft-bar"
        className="fixed left-1/2 z-30 flex w-[min(calc(100%-2.5rem),520px)] -translate-x-1/2 items-center gap-2 rounded-md border border-brand-600/40 bg-background py-1 pr-1 pl-4 max-lg:bottom-[calc(76px+env(safe-area-inset-bottom,0px))] lg:bottom-6"
      >
        <p className="min-w-0 flex-1 truncate text-sm">
          <span className="font-medium">
            {meal} draft{day}
          </span>
          <span className="text-muted-foreground">
            , {count} {count === 1 ? "item" : "items"}
          </span>
        </p>
        <button
          type="button"
          onClick={() => clearDraft(userId)}
          className="btn-ghost-destructive min-h-11 px-3"
        >
          Discard
        </button>
        <button
          type="button"
          onClick={() => openLogEntry({ kind: "meal" })}
          className="btn-primary min-h-11 px-4"
        >
          Resume
        </button>
      </section>
    </>
  );
}
