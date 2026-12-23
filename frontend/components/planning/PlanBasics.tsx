"use client";

import { useEffect, useId, useState } from "react";
import {
  getBudgetCheck,
  type BudgetCheck,
  type BudgetCheckQuery,
} from "@/lib/api/mealPlans";
import { useDebounce } from "@/lib/hooks/useDebounce";
import { MOST_PEOPLE } from "@/lib/planning/rules";
import { formatMoney } from "@/lib/prices/format";
import { queryString } from "@/lib/query-string";
import { cn } from "@/lib/utils";

export type PlanBasicsValues = {
  startDate: string;
  durationDays: string;
  people: string;
  weeklyBudget: string;
  dailyBudget: string;
};

/** The daily targets a budget is checked against, as typed on the same form. */
export type BudgetTargets = {
  macroMode?: string;
  targetCalories?: string;
  targetProtein?: string;
  maxCarbs?: string;
  targetFat?: string;
};

/** A template that carries a budget: used as it is, for the people who eat, unless the person says otherwise. */
export type TemplateBudget = {
  templateId: string;
  /** The person asked for a plan with no budget. */
  declined: boolean;
  onDecline: (declined: boolean) => void;
};

const amount = (text: string | undefined) => {
  const value = Number(text?.trim() || NaN);
  return Number.isFinite(value) && value > 0 ? value : undefined;
};

/**
 * What a plan needs before anything is planned: when, how long, for how many
 * people, and what it may cost. The budget is optional and in the price
 * region's currency. While it is typed the API says whether it can cover the
 * daily targets, so a budget that is too small is known before drafting
 * (docs/PLANNING.md#budget).
 */
export default function PlanBasics({
  values,
  errors,
  onChange,
  maxDays = 31,
  fixedDays,
  template,
  targets,
  currency,
  unchecked,
  firstField,
}: {
  /** Without a start date the field is left out: a template has none. */
  values: Omit<PlanBasicsValues, "startDate"> & { startDate?: string };
  errors: Partial<Record<keyof PlanBasicsValues, string>>;
  onChange: (key: keyof PlanBasicsValues, value: string) => void;
  maxDays?: number;
  /** The length a template sets, shown in place of the field. */
  fixedDays?: number;
  template?: TemplateBudget;
  targets?: BudgetTargets;
  /** The currency a saved budget is in, when it is not the region's. */
  currency?: string;
  /** For someone else's plan: their goal and prices are not the viewer's to check against. */
  unchecked?: string;
  firstField?: React.Ref<HTMLInputElement>;
}) {
  const id = useId();
  const [daily, setDaily] = useState(values.dailyBudget !== "");
  const showDaily =
    daily || values.dailyBudget !== "" || Boolean(errors.dailyBudget);
  const typed = values.weeklyBudget !== "" || values.dailyBudget !== "";
  const people = amount(values.people);

  const query: BudgetCheckQuery = {
    PlanId:
      template && !template.declined && !typed
        ? template.templateId
        : undefined,
    WeeklyBudget: amount(values.weeklyBudget),
    DailyBudget: amount(values.dailyBudget),
    Currency: typed ? currency || undefined : undefined,
    People:
      people && Number.isInteger(people) && people <= MOST_PEOPLE
        ? people
        : undefined,
    MacroMode: targets?.macroMode,
    TargetCalories: amount(targets?.targetCalories),
    TargetProtein: amount(targets?.targetProtein),
    MaxCarbs: amount(targets?.maxCarbs),
    TargetFat: amount(targets?.targetFat),
  };
  const check = useBudgetCheck(query, unchecked === undefined);
  const unit = (typed && currency) || check?.currency;
  const least =
    check?.level === "short" && check.leastWeekly != null
      ? Math.ceil(check.leastWeekly)
      : null;
  const focusBudget = () =>
    document.getElementById(`${id}-weeklyBudget`)?.focus();
  const planWithoutBudget = () => {
    onChange("weeklyBudget", "");
    onChange("dailyBudget", "");
    setDaily(false);
    template?.onDecline(true);
    focusBudget();
  };
  const templateBudget =
    template && !template.declined && !typed ? check?.weeklyBudget : null;

  const field = (
    key: keyof PlanBasicsValues,
    label: string,
    input: React.ComponentProps<"input">,
    className?: string,
    unit?: string,
  ) => (
    <div className={className}>
      <label htmlFor={`${id}-${key}`} className="label">
        {label}
      </label>
      <div className="relative">
        {unit && (
          <span
            id={`${id}-${key}-unit`}
            className="pointer-events-none absolute inset-y-0 left-4 flex items-center text-sm text-muted-foreground"
          >
            {unit}
          </span>
        )}
        <input
          id={`${id}-${key}`}
          value={values[key] ?? ""}
          onChange={(event) => onChange(key, event.target.value)}
          aria-invalid={errors[key] ? true : undefined}
          aria-describedby={
            [unit && `${id}-${key}-unit`, errors[key] && `${id}-${key}-error`]
              .filter(Boolean)
              .join(" ") || undefined
          }
          {...input}
          className={cn("input tabular-nums", unit && "pl-14")}
        />
      </div>
      {errors[key] && (
        <p id={`${id}-${key}-error`} className="input-error mt-1 text-sm">
          {errors[key]}
        </p>
      )}
    </div>
  );
  const money = {
    type: "number",
    inputMode: "decimal",
    min: 0,
    step: "any",
  } as const;

  return (
    <div className="space-y-5">
      <div
        className={cn(
          "grid grid-cols-2 gap-4",
          values.startDate !== undefined && "sm:grid-cols-3",
        )}
      >
        {values.startDate !== undefined &&
          field(
            "startDate",
            "Start date",
            { type: "date", ref: firstField },
            "max-sm:col-span-2",
          )}
        {fixedDays !== undefined ? (
          <div>
            <p className="label">Days</p>
            {/* The same box as the fields beside it, without the border: it is not for typing. */}
            <p className="input border-transparent! bg-transparent! tabular-nums">
              {fixedDays}
            </p>
          </div>
        ) : (
          field("durationDays", "Days", {
            type: "number",
            inputMode: "numeric",
            min: 1,
            max: maxDays,
          })
        )}
        {field("people", "People", {
          type: "number",
          inputMode: "numeric",
          min: 1,
          max: MOST_PEOPLE,
        })}
      </div>

      <div>
        <div className="grid grid-cols-2 gap-4">
          {field(
            "weeklyBudget",
            "Weekly budget (optional)",
            {
              ...money,
              placeholder:
                templateBudget != null ? String(templateBudget) : undefined,
            },
            showDaily ? undefined : "max-sm:col-span-2",
            unit,
          )}
          {showDaily &&
            field(
              "dailyBudget",
              "Daily budget (optional)",
              money,
              undefined,
              unit,
            )}
        </div>
        <div className="flex flex-wrap items-center gap-x-4">
          {!showDaily && (
            <button
              type="button"
              className="text-link min-h-11"
              onClick={() => setDaily(true)}
            >
              Add a daily limit
            </button>
          )}
          {template &&
            !typed &&
            least === null &&
            (template.declined || templateBudget != null) && (
              <button
                type="button"
                className="text-link min-h-11"
                onClick={() => template.onDecline(!template.declined)}
              >
                {template.declined
                  ? "Use the template's budget"
                  : "Plan without a budget"}
              </button>
            )}
        </div>
        {templateBudget != null && check && (
          <p className="text-sm tabular-nums">
            The template&apos;s budget is used:{" "}
            {formatMoney(templateBudget, check.currency)} a week.
          </p>
        )}
        {unchecked ? (
          <p className="text-xs text-muted-foreground">{unchecked}</p>
        ) : (
          <p
            aria-live="polite"
            data-testid="budget-check"
            data-level={check?.level}
            className={cn(
              "text-sm tabular-nums",
              check?.level === "short" || check?.level === "tight"
                ? "text-tuscan-sun-700 dark:text-tuscan-sun-400"
                : "text-muted-foreground",
            )}
          >
            {least !== null && check?.weeklyBudget != null ? (
              <>
                <span className="block font-semibold">
                  {formatMoney(check.weeklyBudget, check.currency)} a week is
                  not enough.
                </span>
                <span className="block">
                  These targets cost at least{" "}
                  {formatMoney(check.leastWeekly!, check.currency)}
                  {check.people > 1 ? ` for ${check.people} people` : ""}.
                </span>
              </>
            ) : (
              check?.message
            )}
          </p>
        )}
        {least !== null && check && !unchecked && (
          <div className="mt-3 flex flex-wrap gap-2">
            <button
              type="button"
              className="btn-secondary btn-sm min-h-11"
              onClick={() => {
                onChange("weeklyBudget", String(least));
                // A daily limit under the least would keep the budget short.
                if ((amount(values.dailyBudget) ?? Infinity) * 7 < least)
                  onChange("dailyBudget", "");
                focusBudget();
              }}
            >
              Use {formatMoney(least, check.currency)}
            </button>
            <button
              type="button"
              className="btn-ghost btn-sm min-h-11"
              onClick={planWithoutBudget}
            >
              Plan without a budget
            </button>
          </div>
        )}
      </div>
    </div>
  );
}

/**
 * The latest answer for what is typed. An older answer stays until the next
 * one arrives, and one that fails leaves the form as it was: the check only
 * informs, so it never stands in the way of a plan.
 */
function useBudgetCheck(
  query: BudgetCheckQuery,
  enabled: boolean,
): BudgetCheck | null {
  const [check, setCheck] = useState<BudgetCheck | null>(null);
  const key = useDebounce(queryString(query), 300);
  useEffect(() => {
    if (!enabled) return;
    let current = true;
    getBudgetCheck(key)
      .then((answer) => current && setCheck(answer))
      .catch(() => {});
    return () => {
      current = false;
    };
  }, [key, enabled]);
  return check;
}
