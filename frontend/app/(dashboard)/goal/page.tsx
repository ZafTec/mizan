"use client";

import { useActionState, useRef, useState, type FormEvent } from "react";
import { FieldError } from "@/components/FieldError";
import { Select } from "@/components/ui/select";
import { createGoal } from "@/data/goal";
import { EMPTY_FORM_STATE, type FormState } from "@/helper/FormErrorHandler";
import GoalRecord, { dateLabel, useGoalRecord, type Goal } from "./GoalRecord";
import {
  EMPTY_GOAL_VALUES,
  GOAL_TYPES,
  goalTypeLabel,
  goalValues,
  validateGoal,
  withCleanNumbers,
  type GoalNumberField,
  type GoalValues,
} from "./fields";
import { MacroSplitBar } from "./MacroSplitBar";
import { proteinForRatio, useMacroSplit } from "./macroSplit";
import { NumberField } from "./NumberField";
import { parseLooseNumber } from "./numbers";
import { Segmented } from "./Segmented";
import { TdeeEstimator } from "./TdeeEstimator";

/** The form sends what was typed, each number cleaned ("72,5" becomes 72.5). */
const saveGoal = (previous: FormState, formData: FormData) =>
  createGoal(previous, withCleanNumbers(formData));

/** A saved number as the API stored it, without a trailing ".0". */
const shown = (value: number | null | undefined) =>
  value === null || value === undefined
    ? null
    : Number(value).toLocaleString(undefined, { maximumFractionDigits: 1 });

const MACRO_FIELDS = [
  ["protein", "Protein (g)", "150"],
  ["carbs", "Carbs (g)", "200"],
  ["fat", "Fat (g)", "65"],
  ["fiber", "Fiber (g)", "30"],
] as const;

/**
 * Goals in two short sections: the daily targets (with the calorie estimator
 * folded away and a live macro split) and the optional body and date
 * milestones. The saved goal sits above them as three figures, and its
 * check-ins below.
 */
export default function GoalPage() {
  const [formState, action, isPending] = useActionState(
    saveGoal,
    EMPTY_FORM_STATE,
  );
  const record = useGoalRecord(formState);

  const [values, setValues] = useState<GoalValues>(EMPTY_GOAL_VALUES);
  const [goalType, setGoalType] = useState("");
  const [weightUnit, setWeightUnit] = useState<"kg" | "lb">("kg");
  const [targetDate, setTargetDate] = useState("");
  const [touched, setTouched] = useState<ReadonlySet<GoalNumberField>>(
    new Set(),
  );
  const [triedSave, setTriedSave] = useState(false);
  const [dirty, setDirty] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);

  // The form starts from the saved goal once it has loaded, unless the person
  // has already begun typing.
  const [prefilled, setPrefilled] = useState(false);
  if (record.loaded && !prefilled) {
    setPrefilled(true);
    if (record.goal && !dirty) {
      setValues(goalValues(record.goal));
      setGoalType(record.goal.goalType ?? "");
      setWeightUnit(record.goal.weightUnit === "lb" ? "lb" : "kg");
      setTargetDate(record.goal.targetDate ?? "");
    }
  }

  // A finished save makes the form clean again, so "Saved" can show.
  const [seenState, setSeenState] = useState(formState);
  if (formState !== seenState) {
    setSeenState(formState);
    setDirty(false);
    setTriedSave(false);
  }

  const clear = () => {
    setValues(EMPTY_GOAL_VALUES);
    setGoalType("");
    setTargetDate("");
    setTouched(new Set());
  };

  const change = (name: GoalNumberField) => (text: string) => {
    setValues((current) => ({ ...current, [name]: text }));
    setDirty(true);
  };
  const touch = (name: GoalNumberField) => () =>
    setTouched((current) =>
      current.has(name) ? current : new Set(current).add(name),
    );

  const errors = validateGoal(values);
  const errorFor = (name: GoalNumberField) =>
    triedSave || touched.has(name) ? errors[name] : undefined;
  const numberProps = (name: GoalNumberField) => ({
    id: name,
    name,
    value: values[name],
    onChange: change(name),
    onBlur: touch(name),
    error: errorFor(name),
    formState,
  });

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    const invalid = Object.keys(errors) as GoalNumberField[];
    if (invalid.length === 0) return;
    // A number that cannot be sent stops the save, and focus goes to it.
    event.preventDefault();
    setTriedSave(true);
    formRef.current
      ?.querySelector<HTMLInputElement>(`[name="${invalid[0]}"]`)
      ?.focus();
  };

  const calories = parseLooseNumber(values.calories);
  const split = useMacroSplit(calories, {
    protein: parseLooseNumber(values.protein),
    carbs: parseLooseNumber(values.carbs),
    fat: parseLooseNumber(values.fat),
  });
  const suggestedProtein = proteinForRatio(
    parseLooseNumber(values.targetProteinCalorieRatio),
    calories,
  );
  const saved = formState.status === "success" && !dirty && !isPending;

  return (
    <div className="log-page" data-testid="goal-page">
      <header className="log-page-header">
        <div>
          <h1>Goals</h1>
          <p className="mt-1.5 text-muted-foreground">
            Your daily targets first; body and date milestones are optional.
          </p>
        </div>
      </header>

      {record.goal && <CurrentGoal goal={record.goal} />}

      <form
        ref={formRef}
        action={action}
        onSubmit={onSubmit}
        className="space-y-10"
      >
        <input type="hidden" name="weightUnit" value={weightUnit} />

        <section aria-labelledby="targets-title" className="space-y-5">
          <header className="log-section-header">
            <div>
              <h2 id="targets-title">Daily targets</h2>
              <p className="text-[13px] text-muted-foreground">
                What Today and the meal planner measure each day against.
              </p>
            </div>
          </header>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="goalType" className="label">
                Goal type
              </label>
              <Select
                id="goalType"
                name="goalType"
                value={goalType}
                onChange={(next) => {
                  setGoalType(next);
                  setDirty(true);
                }}
                placeholder="Select a goal type"
                options={GOAL_TYPES.map((type) => ({ ...type }))}
              />
              <FieldError formState={formState} name="goalType" />
            </div>
            <NumberField
              {...numberProps("calories")}
              label="Calories (kcal)"
              placeholder="2000"
            />
          </div>

          <TdeeEstimator
            onUse={(kcal) => {
              change("calories")(String(kcal));
              document.getElementById("calories")?.focus();
            }}
          />

          <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {MACRO_FIELDS.map(([name, label, placeholder]) => (
              <NumberField
                key={name}
                {...numberProps(name)}
                label={label}
                placeholder={placeholder}
                hint={
                  name === "protein" &&
                  suggestedProtein !== null &&
                  !values.protein
                    ? `Your protein share suggests about ${suggestedProtein} g`
                    : undefined
                }
              />
            ))}
          </div>

          <MacroSplitBar split={split} />

          <NumberField
            {...numberProps("targetProteinCalorieRatio")}
            className="max-w-xs"
            label="Protein share of calories (%)"
            placeholder="30"
            hint="Optional: your target P/Cal ratio."
          />
        </section>

        <section aria-labelledby="milestones-title" className="space-y-5">
          <header className="log-section-header">
            <div>
              <h2 id="milestones-title">Body and date milestones</h2>
              <p className="text-[13px] text-muted-foreground">
                Optional. Progress and Measurements draw them as dashed lines.
              </p>
            </div>
          </header>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <NumberField
              {...numberProps("targetWeight")}
              label={`Target weight (${weightUnit})`}
              placeholder={weightUnit === "kg" ? "70" : "154"}
              after={
                <Segmented
                  label="Target weight unit"
                  value={weightUnit}
                  onChange={(unit) => {
                    setWeightUnit(unit);
                    setDirty(true);
                  }}
                  options={[
                    { value: "kg", label: "kg" },
                    { value: "lb", label: "lb" },
                  ]}
                />
              }
            />
            <div>
              <label htmlFor="targetDate" className="label">
                Target date
              </label>
              <input
                type="date"
                id="targetDate"
                name="targetDate"
                min={new Date().toISOString().split("T")[0]}
                className="input"
                value={targetDate}
                onChange={(event) => {
                  setTargetDate(event.target.value);
                  setDirty(true);
                }}
              />
            </div>
            <NumberField
              {...numberProps("targetBodyFatPercentage")}
              label="Target body fat (%)"
              placeholder="15"
            />
            <NumberField
              {...numberProps("targetMuscleMassKg")}
              label="Target muscle mass (kg)"
              placeholder="75"
            />
          </div>
        </section>

        <SaveResult state={formState} pending={isPending} />

        <div className="flex flex-wrap items-center gap-4 border-t border-border pt-5">
          <button
            type="submit"
            disabled={isPending}
            className="btn-primary min-h-12 w-full sm:w-auto sm:min-w-44"
          >
            {isPending ? "Saving…" : "Save goal"}
          </button>
          <p role="status" className="min-h-5 text-sm text-muted-foreground">
            {saved && (
              <span className="inline-block transition-opacity duration-medium ease-out starting:opacity-0">
                Saved
              </span>
            )}
          </p>
        </div>
      </form>

      <div className="mt-12">
        <GoalRecord
          goal={record.goal}
          checkIns={record.checkIns}
          reload={record.load}
          onGoalDeleted={clear}
        />
      </div>
    </div>
  );
}

/** The saved goal at a glance: the three figures a day is measured by. */
function CurrentGoal({ goal }: { goal: Goal }) {
  const type = goalTypeLabel(goal.goalType);
  const macros = [
    goal.targetCarbsGrams != null && `${shown(goal.targetCarbsGrams)} g carbs`,
    goal.targetFatGrams != null && `${shown(goal.targetFatGrams)} g fat`,
  ].filter(Boolean);
  const facts = [
    {
      label: "Calories",
      value: shown(goal.targetCalories),
      unit: "kcal",
      note: type ? `${type} goal` : null,
    },
    {
      label: "Protein",
      value: shown(goal.targetProteinGrams),
      unit: "g",
      note: macros.length ? macros.join(" · ") : null,
    },
    {
      label: "Target weight",
      value: shown(goal.targetWeight),
      unit: goal.weightUnit === "lb" ? "lb" : "kg",
      note: goal.targetDate
        ? `By ${dateLabel(goal.targetDate)}`
        : goal.targetWeight == null
          ? "Not set"
          : null,
    },
  ];
  return (
    <section aria-label="Current goal" className="facts-strip mb-10">
      {facts.map((fact) => (
        <div key={fact.label} className="min-w-0">
          <p className="text-sm text-muted-foreground">{fact.label}</p>
          <p className="nutrition-value tabular-nums">
            {fact.value ?? "—"}
            {fact.value !== null && (
              <span className="text-sm font-normal text-muted-foreground">
                {" "}
                {fact.unit}
              </span>
            )}
          </p>
          {fact.note && (
            <p className="mt-1 truncate text-xs text-muted-foreground">
              {fact.note}
            </p>
          )}
        </div>
      ))}
    </section>
  );
}

/** The server's answer to a save: its hints, or why it failed. */
function SaveResult({
  state,
  pending,
}: {
  state: FormState;
  pending: boolean;
}) {
  if (pending) return null;
  if (state.status === "error" && state.message) {
    return (
      <p role="alert" className="text-sm text-destructive">
        {state.message}
      </p>
    );
  }
  if (state.status === "success" && state.warnings?.length) {
    return (
      <div className="border-l-2 border-(--rule-strong) py-1 pl-4 transition-opacity duration-medium ease-out starting:opacity-0">
        <p className="text-sm font-medium">Saved. Worth a second look:</p>
        <ul className="mt-2 space-y-1.5 text-sm text-muted-foreground">
          {state.warnings.map((warning) => (
            <li key={warning}>{warning}</li>
          ))}
        </ul>
      </div>
    );
  }
  return null;
}
