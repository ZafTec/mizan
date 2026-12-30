"use client";

import { ChevronRight } from "lucide-react";
import { useState } from "react";
import { Select } from "@/components/ui/select";
import { NumberField } from "./NumberField";
import { parseLooseNumber } from "./numbers";
import { Segmented } from "./Segmented";
import { ACTIVITY_LABELS, useCalorieEstimate, type ActivityKey } from "./tdee";
import { Field } from "@/components/ui/field";

const NO_ESTIMATE = {
  incomplete: "Fill in age, weight and height to see an estimate.",
  pending: "Working out the estimate…",
  impossible: "No estimate for these numbers. Check age, weight and height.",
  failed: "The estimate could not be loaded. Change a number to try again.",
} as const;

/**
 * The calorie estimator, closed by default (most people already know their
 * number). Its result goes into the calories field in one click.
 */
export function TdeeEstimator({ onUse }: { onUse: (kcal: number) => void }) {
  const [open, setOpen] = useState(false);
  const [sex, setSex] = useState<"male" | "female">("male");
  const [age, setAge] = useState("");
  const [weight, setWeight] = useState("");
  const [weightUnit, setWeightUnit] = useState<"kg" | "lb">("kg");
  const [heightCm, setHeightCm] = useState("");
  const [heightFt, setHeightFt] = useState("");
  const [heightIn, setHeightIn] = useState("0");
  const [heightUnit, setHeightUnit] = useState<"cm" | "ft">("cm");
  const [activity, setActivity] = useState<ActivityKey>("moderate");

  const estimate = useCalorieEstimate({
    sex,
    age: parseLooseNumber(age),
    weight: parseLooseNumber(weight),
    weightUnit,
    heightCm: heightUnit === "cm" ? parseLooseNumber(heightCm) : null,
    heightFeet: heightUnit === "ft" ? parseLooseNumber(heightFt) : null,
    heightInches: heightUnit === "ft" ? parseLooseNumber(heightIn) : null,
    activity,
  });
  const result = estimate.state === "ready" ? estimate.calories : null;

  return (
    <details
      className="group border-y border-border"
      open={open}
      onToggle={(event) => setOpen(event.currentTarget.open)}
      // The estimator sits inside the goal form; Enter in its fields must not save the goal.
      onKeyDown={(event) => {
        if (event.key === "Enter" && event.target instanceof HTMLInputElement)
          event.preventDefault();
      }}
    >
      <summary className="flex min-h-14 list-none items-center justify-between gap-3 py-2.5 [&::-webkit-details-marker]:hidden">
        <span>
          <span className="block text-[15px] font-medium">
            Estimate my calories
          </span>
          <span className="block text-[13px] text-muted-foreground">
            {result
              ? `About ${result.toLocaleString()} kcal a day`
              : "From age, weight, height and activity"}
          </span>
        </span>
        <ChevronRight
          size={18}
          aria-hidden="true"
          className="shrink-0 text-muted-foreground transition-transform duration-fast group-open:rotate-90"
        />
      </summary>

      <div className="space-y-5 pt-2 pb-6">
        <div>
          <p className="label">Biological sex</p>
          <Segmented
            label="Biological sex"
            value={sex}
            onChange={setSex}
            options={[
              { value: "male", label: "Male" },
              { value: "female", label: "Female" },
            ]}
          />
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <NumberField
            id="tdee-age"
            label="Age (years)"
            placeholder="30"
            value={age}
            onChange={setAge}
          />
          <NumberField
            id="tdee-weight"
            label={`Weight (${weightUnit})`}
            placeholder={weightUnit === "kg" ? "70" : "154"}
            value={weight}
            onChange={setWeight}
            after={
              <Segmented
                label="Weight unit"
                value={weightUnit}
                onChange={setWeightUnit}
                options={[
                  { value: "kg", label: "kg" },
                  { value: "lb", label: "lb" },
                ]}
              />
            }
          />
          {heightUnit === "cm" ? (
            <NumberField
              id="tdee-height"
              label="Height (cm)"
              placeholder="175"
              value={heightCm}
              onChange={setHeightCm}
              after={
                <Segmented
                  label="Height unit"
                  value={heightUnit}
                  onChange={setHeightUnit}
                  options={[
                    { value: "cm", label: "cm" },
                    { value: "ft", label: "ft" },
                  ]}
                />
              }
            />
          ) : (
            <div>
              <div className="grid grid-cols-2 gap-2">
                <NumberField
                  id="tdee-height-ft"
                  label="Height (ft)"
                  placeholder="5"
                  value={heightFt}
                  onChange={setHeightFt}
                />
                <NumberField
                  id="tdee-height-in"
                  label="(in)"
                  placeholder="9"
                  value={heightIn}
                  onChange={setHeightIn}
                />
              </div>
              <Segmented
                label="Height unit"
                className="mt-2"
                value={heightUnit}
                onChange={setHeightUnit}
                options={[
                  { value: "cm", label: "cm" },
                  { value: "ft", label: "ft" },
                ]}
              />
            </div>
          )}
        </div>

        <Field label="Activity level">
          <Select
            id="activity"
            value={activity}
            onChange={(next) => setActivity(next as ActivityKey)}
            options={Object.entries(ACTIVITY_LABELS).map(([value, label]) => ({
              value,
              label,
            }))}
          />
        </Field>

        {estimate.state !== "ready" ? (
          <p className="text-sm text-muted-foreground" role="status">
            {NO_ESTIMATE[estimate.state]}
          </p>
        ) : (
          <div className="flex flex-wrap items-center justify-between gap-4 border-t border-border pt-4">
            <p>
              <span className="block text-xs text-muted-foreground">
                Estimated daily energy (Mifflin-St Jeor)
              </span>
              <span className="tabular-nums text-[24px] font-medium">
                {estimate.calories.toLocaleString()}
              </span>{" "}
              <span className="text-sm text-muted-foreground">kcal a day</span>
            </p>
            <button
              type="button"
              className="btn-secondary min-h-11"
              onClick={() => {
                onUse(estimate.calories);
                setOpen(false);
              }}
            >
              Use {estimate.calories.toLocaleString()} kcal
            </button>
          </div>
        )}
      </div>
    </details>
  );
}
