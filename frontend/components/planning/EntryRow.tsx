"use client";

import type { PlanEntry } from "@/lib/api/mealPlans";
import { entryQuantity, entryTitle } from "@/lib/planning/rules";
import LogPlanEntryButton from "./LogPlanEntryButton";

export function EntryRow({
  planId,
  entry,
  sessionTitle,
}: {
  planId: string;
  entry: PlanEntry;
  sessionTitle: string | null;
}) {
  const quantity = entryQuantity(entry);
  const details = [
    quantity,
    entry.nutrition
      ? `${Math.round(entry.nutrition.proteinGrams)} g protein`
      : entry.kind === "Text"
        ? "No nutrition"
        : entry.kind === "Note"
          ? "Note"
          : null,
    sessionTitle ? `Cook: ${sessionTitle}` : null,
  ].filter(Boolean);
  return (
    <li className="ledger-row">
      <span className="min-w-0 flex-1">
        <span className="block font-medium break-words">
          {entryTitle(entry)}
        </span>
        {details.length > 0 && (
          <span className="mt-0.5 block text-xs text-muted-foreground">
            {details.join(" · ")}
          </span>
        )}
        {entry.notes && (
          <span className="mt-1 block text-sm break-words">{entry.notes}</span>
        )}
      </span>
      {entry.nutrition && (
        <span className="tabular-nums whitespace-nowrap text-sm">
          {Math.round(entry.nutrition.calories).toLocaleString()}{" "}
          <span className="text-xs text-muted-foreground">kcal</span>
        </span>
      )}
      <LogPlanEntryButton planId={planId} entry={entry} />
    </li>
  );
}
