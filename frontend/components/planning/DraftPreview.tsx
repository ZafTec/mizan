"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { acceptPlan, type GeneratedPlan } from "@/lib/api/mealPlans";
import { appToast } from "@/lib/toast";
import { DRAFTED_BY_ASSISTANT } from "@/lib/planning/draft";
import { planDates, slotLabel } from "@/lib/planning/rules";
import { dayLabel } from "@/lib/planning/rules";
import PlanCostTable from "./PlanCostTable";
import PlanDayEntries from "./PlanDayEntries";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { slugOf } from "@/lib/slug";

/**
 * One draft the assistant made, as the generate call answered it: the days
 * and what is in them, what code found it does not meet, the lines it could not turn
 * into a food, and the cost table. The draft is already saved. **Use this
 * plan** accepts it, so it becomes the plan Today follows, and opens it (#221);
 * **Discard** declines it.
 */
export default function DraftPreview({
  draft,
  headingRef,
  onDiscard,
}: {
  draft: GeneratedPlan;
  headingRef?: React.Ref<HTMLHeadingElement>;
  onDiscard: (planId: string) => Promise<void>;
}) {
  const router = useRouter();
  const [confirming, setConfirming] = useState(false);
  const [using, setUsing] = useState(false);
  const { plan } = draft;
  const name = plan.name || "Meal plan";
  const headingId = `draft-${plan.id}`;
  const dayOf = (index: number) => {
    const day = plan.days.find((candidate) => candidate.dayIndex === index);
    return day ? dayLabel(day) : `Day ${index + 1}`;
  };

  return (
    <article
      aria-labelledby={headingId}
      className="space-y-6"
      data-testid="draft-preview"
    >
      <header>
        <h2
          id={headingId}
          ref={headingRef}
          tabIndex={-1}
          className="text-xl font-semibold focus-visible:outline-none"
        >
          {name}
        </h2>
        <p
          className="text-muted-foreground mt-1 text-sm"
          data-testid="draft-facts"
        >
          {["Draft", planDates(plan), DRAFTED_BY_ASSISTANT].join(" · ")}
        </p>
        {draft.note && <p className="mt-2 text-sm">{draft.note}</p>}
      </header>

      <div className="space-y-4">
        {plan.days.map((day) => (
          <PlanDayEntries key={day.dayIndex} day={day} label={dayLabel(day)} />
        ))}
      </div>

      {draft.unmet.length > 0 && (
        <section aria-label="Not met">
          <header className="log-section-header">
            <h3>Not met</h3>
          </header>
          <ul>
            {draft.unmet.map((line) => (
              <li key={line} className="ledger-row min-h-0! text-sm">
                <span className="min-w-0 flex-1">{line}</span>
              </li>
            ))}
          </ul>
        </section>
      )}

      {draft.unresolved.length > 0 && (
        <section aria-label="To review">
          <header className="log-section-header">
            <h3>To review</h3>
          </header>
          <ul>
            {draft.unresolved.map((line, index) => (
              <li
                key={`${line.dayIndex}-${line.slot}-${index}`}
                className="ledger-row min-h-0! text-sm"
              >
                <span className="min-w-0 flex-1">
                  <span className="block break-words">{line.text}</span>
                  <span className="mt-0.5 block text-xs text-muted-foreground">
                    {[
                      dayOf(line.dayIndex),
                      slotLabel(line.slot),
                      line.reason,
                    ].join(" · ")}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}

      <PlanCostTable cost={draft.cost} headingLevel={3} />

      <div className="flex flex-wrap gap-3">
        <button
          type="button"
          className="btn-primary min-h-11 flex-1 sm:flex-none"
          aria-label={`Use ${name}`}
          disabled={using}
          onClick={async () => {
            setUsing(true);
            try {
              await acceptPlan(plan.id);
              appToast.success(`${name} is now your plan`);
              router.push(`/meal-plan/${slugOf(plan)}`);
            } catch (error) {
              appToast.error(error, "Could not start this plan");
              setUsing(false);
            }
          }}
        >
          {using ? "Starting…" : "Use this plan"}
        </button>
        <button
          type="button"
          className="btn-ghost-destructive min-h-11 flex-1 sm:flex-none"
          aria-label={`Discard ${name}`}
          onClick={() => setConfirming(true)}
        >
          Discard
        </button>
      </div>
      <ConfirmDialog
        open={confirming}
        onClose={() => setConfirming(false)}
        title={`Discard ${name}?`}
        description="The draft is declined and kept under past plans. Nothing is added to your week."
        confirmLabel="Discard"
        pendingLabel="Discarding…"
        cancelLabel="Keep draft"
        errorFallback="Could not discard the draft."
        onConfirm={() => onDiscard(plan.id)}
      />
    </article>
  );
}
