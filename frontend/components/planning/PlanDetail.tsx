"use client";

import { useState } from "react";
import { RemindMeButton } from "@/components/reminders/RemindMeButton";
import Link from "next/link";
import { useRouter } from "next/navigation";
import * as TabsPrimitive from "@radix-ui/react-tabs";
import {
  deleteMealPlan,
  generateShoppingList,
  setMealPlanStatus,
  type MealPlanDetail,
  type PlanDay,
  type PlanEntry,
} from "@/lib/api/mealPlans";
import {
  dayIndexFor,
  dayLabel,
  entryQuantity,
  entryTitle,
  formatPlanDate,
  planDates,
  slotLabel,
  STATUS_LABELS,
} from "@/lib/planning/rules";
import {
  confidenceLabel,
  formatCoverage,
  formatMoney,
  itemCount,
  NO_PRICES,
  weekLabel,
} from "@/lib/prices/format";
import { DRAFTED_BY_ASSISTANT, isGenerated } from "@/lib/planning/draft";
import { appToast } from "@/lib/toast";
import { useMainButton } from "@/lib/tg/useMainButton";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import DraftActions from "./DraftActions";
import { BudgetBar, CheaperSwaps } from "./PlanMoney";
import LogPlanEntryButton from "./LogPlanEntryButton";
import {
  NAV_BACK,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import { slugOf } from "@/lib/slug";
import { EmptyState } from "@/components/ui/states";

const SLOT_ORDER = ["BREAKFAST", "LUNCH", "DINNER", "SNACK"];

function sortedSlots(day: PlanDay) {
  return [...day.slots].sort((a, b) => {
    const indexA = SLOT_ORDER.indexOf(a.slot.toUpperCase());
    const indexB = SLOT_ORDER.indexOf(b.slot.toUpperCase());
    return (indexA < 0 ? 99 : indexA) - (indexB < 0 ? 99 : indexB);
  });
}

type Targets = MealPlanDetail["effectiveTargets"];

const TARGET_SOURCES: Record<string, string> = {
  goal: "from your goal",
  mode: "from the macro mode",
  derived: "from the macro mode",
  typed: "set on this plan",
};

/**
 * The day's totals against the targets the plan is held to: typed on the plan,
 * or taken from the goal or the macro mode (#219). Carbs is a ceiling, the rest
 * are targets. The API resolves every target; this only prints them.
 */
export function DayTotals({
  day,
  targets,
}: {
  day: PlanDay;
  targets: Targets;
}) {
  const rows = [
    {
      name: "Calories",
      value: day.totals.calories,
      target: targets.calories,
      unit: "kcal",
      ceiling: false,
    },
    {
      name: "Protein",
      value: day.totals.proteinGrams,
      target: targets.protein,
      unit: "g",
      ceiling: false,
    },
    {
      name: "Carbs",
      value: day.totals.carbsGrams,
      target: targets.maxCarbs,
      unit: "g",
      ceiling: true,
    },
    {
      name: "Fat",
      value: day.totals.fatGrams,
      target: targets.fat,
      unit: "g",
      ceiling: false,
    },
  ];
  // "Calories from your goal, protein from the macro mode."
  const bySource = new Map<string, string[]>();
  for (const row of rows) {
    const source = row.target.source;
    if (row.target.value == null || !source || !(source in TARGET_SOURCES))
      continue;
    const label = TARGET_SOURCES[source];
    bySource.set(label, [
      ...(bySource.get(label) ?? []),
      row.name.toLowerCase(),
    ]);
  }
  const sourceText = [...bySource]
    .map(([label, names]) => `${names.join(" and ")} ${label}`)
    .join(", ");
  return (
    <section aria-label="Day totals" className="space-y-2">
      {/* The day tabs above already end in a rule. */}
      <div className="nutrition-strip border-t-0! pt-0!">
        {rows.map((row) => (
          <div className="nutrition-readout" key={row.name}>
            <p className="text-sm text-muted-foreground">{row.name}</p>
            <p className="tabular-nums nutrition-value">
              {Math.round(row.value).toLocaleString()}
              <span className="text-sm font-normal text-muted-foreground">
                {" "}
                {row.target.value != null
                  ? `${row.ceiling ? "of max" : "/"} ${Math.round(row.target.value).toLocaleString()} `
                  : " "}
                {row.unit}
              </span>
            </p>
          </div>
        ))}
      </div>
      {targets.goalMissing ? (
        <p className="text-sm text-muted-foreground">
          This macro mode takes its targets from your goal, and you have none.{" "}
          <Link href="/goal" className="text-link">
            Set your targets
          </Link>
        </p>
      ) : sourceText ? (
        <p
          className="text-xs text-muted-foreground"
          data-testid="target-source"
        >
          {sourceText.charAt(0).toUpperCase() + sourceText.slice(1)}.
        </p>
      ) : null}
    </section>
  );
}

/**
 * The week's cost, how much of the plan has a price and
 * how sure that price is. Every number is the API's. A plan shorter than a
 * week leads with what its days cost, because its week is only projected
 * (#193). A plan with no priced item says so (#138).
 */
export function PlanCost({ plan }: { plan: MealPlanDetail }) {
  if (plan.weeklyCost == null)
    return plan.entryCount > 0 ? (
      <p
        className="text-sm text-muted-foreground"
        data-testid="plan-without-prices"
      >
        {NO_PRICES}
      </p>
    ) : null;
  const projected = plan.weeklyCostIsProjected && plan.totalCost != null;
  return (
    <section aria-label="Plan cost" className="facts-strip">
      <div data-testid="plan-weekly-cost">
        <p className="text-sm text-muted-foreground">
          {projected
            ? `Cost for ${plan.durationDays} ${plan.durationDays === 1 ? "day" : "days"}`
            : weekLabel(false)}
        </p>
        <p className="tabular-nums nutrition-value text-xl! break-words sm:text-2xl!">
          {formatMoney(
            projected ? plan.totalCost! : plan.weeklyCost,
            plan.currency,
          )}
        </p>
        {projected && (
          <p className="tabular-nums mt-1 text-sm text-muted-foreground">
            {weekLabel(true)}: {formatMoney(plan.weeklyCost, plan.currency)}
          </p>
        )}
        {plan.totalCostToBuy != null &&
          plan.totalCost != null &&
          plan.totalCostToBuy !== plan.totalCost && (
            <p className="tabular-nums mt-1 text-sm text-muted-foreground">
              {formatMoney(plan.totalCostToBuy, plan.currency)} for the whole
              plan in whole packs
            </p>
          )}
      </div>
      <div data-testid="plan-cost-coverage">
        <p className="text-sm text-muted-foreground">Priced</p>
        <p className="tabular-nums nutrition-value">
          {formatCoverage(plan.costCoverage)}
        </p>
        {plan.costConfidence && (
          <p className="mt-1 text-sm text-muted-foreground">
            {confidenceLabel(plan.costConfidence)}
          </p>
        )}
      </div>
      <div>
        <p className="text-sm text-muted-foreground">Without a price</p>
        <p className="tabular-nums nutrition-value">
          {plan.unpricedItems.length}
        </p>
      </div>
    </section>
  );
}

function EntryRow({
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

export default function PlanDetail({
  plan,
  today,
  viewerId,
  initialDay,
  embedded = false,
}: {
  plan: MealPlanDetail;
  today: string;
  viewerId: string;
  /** The date whose tab opens first; today when absent. */
  initialDay?: string;
  /**
   * Inside the Telegram Mini App: no way back to the plan list and no
   * editing, and a new shopping list opens in the Mini App too.
   */
  embedded?: boolean;
}) {
  const router = useRouter();
  const [dayIndex, setDayIndex] = useState(() =>
    String(dayIndexFor(plan, initialDay ?? today)),
  );
  const [busy, setBusy] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const name = plan.name || "Meal plan";
  const sessions = new Map(
    plan.prepSessions.map((session) => [session.id, session.title]),
  );
  const fromCoach =
    plan.authoredByUserId != null && plan.authoredByUserId !== viewerId;
  const generated = isGenerated(plan);
  // A coach's draft and the assistant's are both the person's to accept or decline.
  const canAnswerDraft = plan.status === "Draft" && (fromCoach || generated);
  const facts = [
    STATUS_LABELS[plan.status] ?? plan.status,
    planDates(plan),
    plan.people > 1 ? `For ${plan.people} people` : null,
    fromCoach ? `From ${plan.authoredByName ?? "your coach"}` : null,
    plan.householdId ? "Household plan" : null,
    generated ? DRAFTED_BY_ASSISTANT : null,
  ].filter(Boolean);
  // The budget bar says the plan is over its budget, so the list does not repeat it.
  const planViolations = plan.violations.filter(
    (v) =>
      v.dayIndex == null && !(v.rule === "budget_over" && plan.budget?.over),
  );

  const changeStatus = async (status: "Active" | "Archived") => {
    setBusy("status");
    try {
      await setMealPlanStatus(plan.id, status);
      appToast.success(
        status === "Active" ? `${name} is active` : `${name} archived`,
      );
      router.refresh();
    } catch (error) {
      appToast.error(error, "Could not change the plan");
    } finally {
      setBusy(null);
    }
  };

  const makeList = async () => {
    setBusy("list");
    try {
      // The plan's list is updated in place and keeps its ticks; a second press never makes a copy (#222).
      const result = await generateShoppingList(plan.id, {
        name: plan.shoppingListId ? null : `${name} shopping`,
        replaceListId: plan.shoppingListId ?? null,
      });
      appToast.success(
        `${plan.shoppingListId ? "List updated: " : ""}${result.itemCount} items${result.needsReviewCount ? `, ${result.needsReviewCount} to check` : ""}`,
      );
      router.push(
        embedded
          ? `/tg/shopping-list?list=${result.listSlug || result.listId}`
          : `/shopping-lists/${result.listSlug || result.listId}`,
      );
    } catch (error) {
      appToast.error(error, "Could not make the shopping list");
      setBusy(null);
    }
  };

  // In Telegram, the primary action sits on the main button too.
  useMainButton(
    embedded && plan.entryCount > 0
      ? {
          text: plan.shoppingListId
            ? "Update shopping list"
            : "Make shopping list",
          disabled: busy !== null,
          busy: busy === "list",
          onClick: () => void makeList(),
        }
      : null,
  );

  const remove = async () => {
    await deleteMealPlan(plan.id);
    appToast.success(`${name} deleted`);
    router.push("/meal-plan");
    router.refresh();
  };

  return (
    <div className="log-page space-y-8" data-testid="meal-plan-detail-page">
      <header className="log-page-header block!">
        {!embedded && (
          <p className="text-sm">
            <Link
              href="/meal-plan"
              transitionTypes={NAV_BACK}
              className="text-link"
            >
              Meal plans
            </Link>
          </p>
        )}
        <SharedTitle name={`plan-title-${plan.id}`}>
          <h1 className="mt-1">{name}</h1>
        </SharedTitle>
        <p className="text-muted-foreground mt-2" data-testid="plan-facts">
          {facts.join(" · ")}
        </p>
        {plan.description && <p className="mt-2 text-sm">{plan.description}</p>}
        <div className="mt-4 flex flex-wrap items-center gap-2">
          {canAnswerDraft && <DraftActions planId={plan.id} planName={name} />}
          {plan.canEdit && !embedded && (
            <>
              <Link
                href={`/meal-plan/${slugOf(plan)}/edit`}
                className="btn-secondary btn-sm min-h-11"
              >
                Edit
              </Link>
              {plan.status !== "Draft" && (
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  disabled={busy !== null}
                  onClick={() =>
                    changeStatus(
                      plan.status === "Active" ? "Archived" : "Active",
                    )
                  }
                >
                  {plan.status === "Active" ? "Archive" : "Activate"}
                </button>
              )}
              <button
                type="button"
                className="btn-ghost-destructive btn-sm min-h-11"
                disabled={busy !== null}
                onClick={() => setConfirmDelete(true)}
              >
                Delete
              </button>
            </>
          )}
        </div>
      </header>

      {plan.budget ? <BudgetBar plan={plan} /> : <PlanCost plan={plan} />}
      <CheaperSwaps plan={plan} onChanged={router.refresh} folded={embedded} />

      <TabsPrimitive.Root value={dayIndex} onValueChange={setDayIndex}>
        <TabsPrimitive.List
          aria-label="Days"
          className="period-tabs -mx-1 overflow-x-auto px-1"
        >
          {plan.days.map((day) => (
            <TabsPrimitive.Trigger
              key={day.dayIndex}
              value={String(day.dayIndex)}
              className="flex min-h-11 shrink-0 items-center gap-1 whitespace-nowrap border-b-2 border-transparent px-3 pb-3 text-sm text-muted-foreground data-[state=active]:border-foreground data-[state=active]:font-semibold data-[state=active]:text-foreground"
              aria-label={`${dayLabel(day)}${day.date === today ? ", today" : ""}`}
            >
              {dayLabel(day)}
              {day.date === today && (
                <span aria-hidden="true" className="text-xs">
                  · today
                </span>
              )}
            </TabsPrimitive.Trigger>
          ))}
        </TabsPrimitive.List>
        {plan.days.map((day) => (
          <TabsPrimitive.Content
            key={day.dayIndex}
            value={String(day.dayIndex)}
            className="space-y-8 focus-visible:outline-none"
          >
            <DayTotals day={day} targets={plan.effectiveTargets} />
            {day.cost != null && (
              <p className="tabular-nums -mt-4 text-sm" data-testid="day-cost">
                <span className="text-muted-foreground">Cost of the day </span>
                {formatMoney(day.cost, plan.currency)}
                {/* Over it, "Not on target" below names the limit. */}
                {plan.rules.dailyBudget != null && !day.overBudget && (
                  <span className="text-muted-foreground">
                    {" "}
                    of{" "}
                    {formatMoney(
                      plan.rules.dailyBudget,
                      plan.rules.currency ?? plan.currency,
                    )}
                  </span>
                )}
              </p>
            )}
            {day.entryCount === 0 ? (
              <EmptyState>Nothing planned for this day.</EmptyState>
            ) : (
              sortedSlots(day).map((slot) => (
                <div className="mt-6" key={slot.slot}>
                  <div className="meal-group-header">
                    <h3>{slotLabel(slot.slot)}</h3>
                    <span
                      className="tabular-nums text-xs text-muted-foreground"
                      data-testid="slot-calories"
                    >
                      {Math.round(slot.totals.calories).toLocaleString()} kcal
                    </span>
                  </div>
                  <ul>
                    {slot.entries.map((entry) => (
                      <EntryRow
                        key={entry.id}
                        planId={plan.id}
                        entry={entry}
                        sessionTitle={
                          entry.prepSessionId
                            ? (sessions.get(entry.prepSessionId) ?? null)
                            : null
                        }
                      />
                    ))}
                  </ul>
                </div>
              ))
            )}
            {(day.violations.length > 0 || planViolations.length > 0) && (
              <section aria-labelledby="violations-title">
                <header className="log-section-header">
                  <h2 id="violations-title">Not on target</h2>
                </header>
                <ul>
                  {[...planViolations, ...day.violations].map(
                    (violation, index) => (
                      <li
                        key={`${violation.rule}-${index}`}
                        className="ledger-row text-sm"
                      >
                        <span className="min-w-0 flex-1">
                          {violation.slot && (
                            <span className="text-muted-foreground">
                              {slotLabel(violation.slot)} ·{" "}
                            </span>
                          )}
                          {violation.message}
                        </span>
                      </li>
                    ),
                  )}
                </ul>
              </section>
            )}
          </TabsPrimitive.Content>
        ))}
      </TabsPrimitive.Root>

      {plan.prepSessions.length > 0 && (
        <section aria-labelledby="prep-title">
          <header className="log-section-header">
            <h2 id="prep-title">Cooking sessions</h2>
          </header>
          <ul>
            {plan.prepSessions.map((session) => (
              <li key={session.id} className="ledger-row">
                <span className="min-w-0 flex-1">
                  <span className="block font-medium">{session.title}</span>
                  <span className="mt-0.5 block text-xs text-muted-foreground">
                    {session.date
                      ? formatPlanDate(session.date, {
                          weekday: "long",
                          day: "numeric",
                          month: "short",
                        })
                      : `Day ${session.dayIndex + 1}`}
                    {session.notes ? ` · ${session.notes}` : ""}
                  </span>
                </span>
                <span className="tabular-nums whitespace-nowrap text-sm text-muted-foreground">
                  {session.entryCount}{" "}
                  {session.entryCount === 1 ? "entry" : "entries"}
                </span>
                {session.date && (
                  <RemindMeButton
                    heading={`Remind me before: ${session.title}`}
                    base={{
                      kind: "pre_cook",
                      mealPlanId: plan.id,
                      prepSessionId: session.id,
                    }}
                    variant="outline"
                    className="h-11 shrink-0"
                  />
                )}
              </li>
            ))}
          </ul>
        </section>
      )}

      {plan.totalCost != null && plan.unpricedItems.length > 0 && (
        <section aria-labelledby="unpriced-title">
          <header className="log-section-header">
            <h2 id="unpriced-title">Without a price</h2>
            <span className="tabular-nums text-sm text-muted-foreground">
              {itemCount(plan.unpricedItems.length)}
            </span>
          </header>
          <ul>
            {plan.unpricedItems.map((item, index) => (
              <li
                key={`${item.foodId ?? item.name}-${index}`}
                className="ledger-row text-sm"
              >
                <span className="min-w-0 flex-1 font-medium break-words">
                  {item.foodId ? (
                    <Link
                      href={`/ingredients/${item.foodSlug || item.foodId}`}
                      className="text-link"
                    >
                      {item.name}
                    </Link>
                  ) : (
                    item.name
                  )}
                </span>
                <span className="min-w-0 text-right text-xs text-muted-foreground">
                  {item.reason}
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className="flex flex-wrap gap-3">
        {plan.shoppingListId && (
          <Link
            href={
              embedded
                ? `/tg/shopping-list?list=${plan.shoppingListSlug || plan.shoppingListId}`
                : `/shopping-lists/${plan.shoppingListSlug || plan.shoppingListId}`
            }
            className="btn-primary min-h-11 flex-1 sm:flex-none"
          >
            Open shopping list
          </Link>
        )}
        <button
          type="button"
          className={`${plan.shoppingListId ? "btn-secondary" : "btn-primary"} min-h-11 flex-1 sm:flex-none`}
          disabled={busy !== null || plan.entryCount === 0}
          onClick={makeList}
        >
          {busy === "list"
            ? "Working…"
            : plan.shoppingListId
              ? "Update shopping list"
              : "Make shopping list"}
        </button>
      </div>

      <ConfirmDialog
        open={confirmDelete}
        onClose={() => setConfirmDelete(false)}
        onConfirm={remove}
        title={`Delete ${name}?`}
        description="The plan and every meal planned in it are removed. This cannot be undone."
        confirmLabel="Delete plan"
        pendingLabel="Deleting…"
        errorFallback="Could not delete the plan"
      />
    </div>
  );
}
