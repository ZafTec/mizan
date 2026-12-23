"use client";

import { useEffect, useId, useState } from "react";
import {
  getPlanSwaps,
  updatePlanEntry,
  type MealPlanDetail,
  type PlanEntry,
  type PlanEntryRequest,
  type PlanSwap,
  type PlanSwaps as Swaps,
} from "@/lib/api/mealPlans";
import { slotLabel } from "@/lib/planning/rules";
import { formatMoney, itemCount } from "@/lib/prices/format";
import { appToast, getErrorMessage } from "@/lib/toast";
import { cn } from "@/lib/utils";

const SWAPS_ID = "cheaper-swaps";

/**
 * Spent and left, for as long as the plan is worked on. Without a budget it
 * is the cost alone; without prices it is nothing. The API does the sums
 * (`PlanBudgetDto`); only the bar moves.
 */
export function BudgetBar({
  plan,
  sticky = false,
  swapsBelow = false,
}: {
  plan: MealPlanDetail;
  sticky?: boolean;
  /** `CheaperSwaps` is further down the page, so an overrun links to it. */
  swapsBelow?: boolean;
}) {
  const id = useId();
  const budget = plan.budget;
  if (plan.totalCost == null && !budget) return null;
  const frame = cn(
    "border-y border-border bg-background py-2.5",
    sticky && "sticky top-0 z-10 -mx-1 px-1",
  );
  if (!budget)
    return sticky && plan.totalCost != null ? (
      <p className={cn(frame, "text-sm tabular-nums")} data-testid="budget-bar">
        <span className="font-semibold">
          {formatMoney(plan.totalCost, plan.currency)}
        </span>
        <span className="text-muted-foreground"> for this plan so far</span>
      </p>
    ) : null;
  if (budget.otherCurrency || budget.spent == null)
    return (
      <p className={cn(frame, "text-sm")} data-testid="budget-bar">
        Budget {formatMoney(budget.amount, budget.currency)}.{" "}
        <span className="text-muted-foreground">
          {budget.otherCurrency
            ? `Prices here are in ${plan.currency}, so they are not compared.`
            : "Nothing in this plan has a price yet."}
        </span>
      </p>
    );
  const share = budget.share ?? 0;
  return (
    <div className={frame} data-testid="budget-bar">
      <p
        id={`${id}-label`}
        aria-live="polite"
        className="mb-1.5 flex flex-wrap justify-between gap-x-4 text-sm tabular-nums"
      >
        <span>
          <span className="font-semibold">
            {formatMoney(budget.spent, budget.currency)}
          </span>
          <span className="text-muted-foreground">
            {" "}
            of {formatMoney(budget.amount, budget.currency)}
          </span>
        </span>
        <span
          className={cn("font-semibold", budget.over && "text-destructive")}
        >
          {budget.left != null &&
            `${formatMoney(Math.abs(budget.left), budget.currency)} ${budget.over ? "over" : "left"}`}
        </span>
      </p>
      <div
        role="meter"
        aria-labelledby={`${id}-label`}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={Math.min(100, Math.round(share * 100))}
        className="h-1.5 overflow-hidden rounded-[1px] bg-muted"
      >
        <div
          className={cn(
            "h-full origin-left transition-transform duration-slow ease-out",
            budget.over ? "bg-destructive" : "bg-chart-1",
          )}
          style={{ transform: `scaleX(${Math.min(1, share)})` }}
        />
      </div>
      {budget.unpricedItems > 0 && (
        <p className="mt-1.5 text-xs text-muted-foreground">
          {itemCount(budget.unpricedItems)} without a price{" "}
          {budget.unpricedItems === 1 ? "is" : "are"} not counted.
        </p>
      )}
      {swapsBelow && budget.over && plan.canEdit && (
        <a
          href={`#${SWAPS_ID}`}
          className="text-link inline-flex min-h-11 items-center text-sm"
        >
          See cheaper swaps
        </a>
      )}
    </div>
  );
}

function asRequest(entry: PlanEntry): PlanEntryRequest {
  return {
    dayIndex: entry.dayIndex,
    slot: entry.slot,
    kind: entry.kind,
    recipeId: entry.recipeId,
    servings: entry.servings,
    foodId: entry.foodId,
    grams: entry.grams,
    text: entry.text,
    notes: entry.notes,
    sortOrder: entry.sortOrder,
    prepSessionId: entry.prepSessionId,
  };
}

/**
 * Meals that could cost less at about the same calories, the largest saving
 * first, each one press away and undoable. Over budget they are looked up at
 * once; otherwise when asked for. The API finds them without the assistant.
 */
export function CheaperSwaps({
  plan,
  onChanged,
}: {
  plan: MealPlanDetail;
  onChanged: () => Promise<void> | void;
}) {
  const id = useId();
  const over = plan.budget?.over === true;
  const [asked, setAsked] = useState(false);
  const [found, setFound] = useState<Swaps | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const show = plan.canEdit && plan.totalCost != null && (over || asked);

  useEffect(() => {
    if (!show) return;
    let current = true;
    getPlanSwaps(plan.id)
      .then((answer) => {
        if (!current) return;
        setFound(answer);
        setFailure(null);
      })
      .catch((error) => {
        if (current)
          setFailure(getErrorMessage(error, "Could not look for swaps"));
      });
    return () => {
      current = false;
    };
    // The plan object is new after every change, and so are its swaps.
  }, [show, plan]);

  if (!plan.canEdit || plan.totalCost == null || plan.entryCount === 0)
    return null;
  if (!show)
    return (
      <button
        type="button"
        className="text-link min-h-11"
        onClick={() => setAsked(true)}
      >
        Find cheaper swaps
      </button>
    );

  const put = async (key: string, entryId: string, body: PlanEntryRequest) => {
    setBusy(key);
    try {
      await updatePlanEntry(plan.id, entryId, body);
      await onChanged();
    } finally {
      setBusy(null);
    }
  };

  const swap = async (item: PlanSwap) => {
    const before = plan.days
      .flatMap((day) => day.slots)
      .flatMap((slot) => slot.entries)
      .find((entry) => entry.id === item.entryId);
    try {
      await put(item.entryId, item.entryId, item.entry);
      const saved = `${item.fromName} is now ${item.toName}`;
      if (before)
        appToast.undoable(saved, () => {
          put(item.entryId, item.entryId, asRequest(before)).catch((error) =>
            appToast.error(error, "Could not undo the swap"),
          );
        });
      else appToast.success(saved);
    } catch (error) {
      appToast.error(error, "Could not make the swap");
    }
  };

  return (
    <section
      id={SWAPS_ID}
      aria-labelledby={`${id}-title`}
      className="scroll-mt-4"
      data-testid="cheaper-swaps"
    >
      <header className="log-section-header">
        <h2 id={`${id}-title`}>Cheaper swaps</h2>
        {found?.overBy != null && found.overBy > 0 && (
          <span className="text-sm tabular-nums text-destructive">
            {formatMoney(found.overBy, found.currency)} over
          </span>
        )}
      </header>
      {failure ? (
        <p role="alert" className="py-3 text-sm text-destructive">
          {failure}
        </p>
      ) : !found ? (
        <p role="status" className="py-3 text-sm text-muted-foreground">
          Looking for cheaper meals…
        </p>
      ) : found.swaps.length === 0 ? (
        <p className="py-3 text-sm text-muted-foreground">
          No priced food or recipe would cost less and keep the days on target.
        </p>
      ) : (
        <ul>
          {found.swaps.map((item) => (
            <li
              key={item.entryId}
              className="ledger-row"
              aria-label={`${item.fromName} to ${item.toName}`}
            >
              <span className="min-w-0 flex-1">
                <span className="block text-sm font-medium break-words">
                  {item.toName}
                </span>
                <span className="mt-0.5 block text-xs text-muted-foreground">
                  for {item.fromName} · day {item.dayIndex + 1},{" "}
                  {slotLabel(item.slot).toLowerCase()}
                </span>
              </span>
              <span className="text-sm whitespace-nowrap tabular-nums">
                saves {formatMoney(item.saving, found.currency)}
              </span>
              <button
                type="button"
                className="btn-secondary btn-sm min-h-11"
                aria-label={`Swap ${item.fromName} for ${item.toName}`}
                disabled={busy !== null}
                onClick={() => void swap(item)}
              >
                Swap
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
