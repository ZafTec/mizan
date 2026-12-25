"use client";

import { useId, useState } from "react";
import { type MealPlanDetail, SLOTS } from "@/lib/api/mealPlans";
import { dayLabel, slotLabel } from "@/lib/planning/rules";
import type { PickerItem } from "@/components/logging/logging";
import { getErrorMessage } from "@/lib/toast";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import FoodPicker from "@/components/logging/FoodPicker";
import { ErrorNote } from "@/components/ui/states";
import { type EntryDraft, toRequest, isWords } from "./entryDraft";

export const dayOptions = (plan: MealPlanDetail) =>
  plan.days.map((day) => ({
    value: String(day.dayIndex),
    label: dayLabel(day),
  }));

export function EntryForm({
  plan,
  initial,
  date,
  onSubmit,
  onCancel,
  title,
}: {
  plan: MealPlanDetail;
  initial: EntryDraft;
  date: string;
  onSubmit: (draft: EntryDraft) => Promise<void>;
  onCancel: () => void;
  title: string;
}) {
  const id = useId();
  const [draft, setDraft] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const set = <K extends keyof EntryDraft>(key: K, value: EntryDraft[K]) =>
    setDraft((current) => ({ ...current, [key]: value }));
  const pick = (item: PickerItem) =>
    setDraft((current) => ({
      ...current,
      kind: item.kind === "food" ? "Food" : "Recipe",
      item: { id: item.id, name: item.name },
      amount: current.amount || (item.kind === "food" ? "100" : "1"),
    }));

  return (
    <form
      aria-label={title}
      className="space-y-4 border-b border-border py-5"
      onSubmit={async (event) => {
        event.preventDefault();
        const request = toRequest(draft, 0);
        if (typeof request === "string") {
          setError(request);
          return;
        }
        setBusy(true);
        setError(null);
        try {
          await onSubmit(draft);
        } catch (caught) {
          setError(getErrorMessage(caught, "Could not save the entry"));
          setBusy(false);
        }
      }}
    >
      <p className="font-medium">{title}</p>
      <div className="grid grid-cols-2 gap-4">
        <Field label="Day">
          <Select
            id={`${id}-day`}
            value={String(draft.dayIndex)}
            onChange={(next) => set("dayIndex", Number(next))}
            options={dayOptions(plan)}
          />
        </Field>
        <Field label="Meal">
          <Select
            id={`${id}-slot`}
            value={draft.slot}
            onChange={(next) => set("slot", next)}
            options={SLOTS.map((slot) => ({
              value: slot,
              label: slotLabel(slot),
            }))}
          />
        </Field>
      </div>
      <div
        role="radiogroup"
        aria-label="Entry kind"
        className="flex flex-wrap gap-2"
      >
        {(
          [
            ["Recipe", "Food or recipe"],
            ["Text", "Just text"],
            ["Note", "A note, not food"],
          ] as const
        ).map(([value, label]) => {
          const selected =
            value === "Recipe" ? !isWords(draft.kind) : draft.kind === value;
          return (
            <label
              key={value}
              className={`flex min-h-11 cursor-pointer items-center gap-2 border px-4 text-sm ${selected ? "border-foreground" : "border-border"}`}
            >
              <input
                type="radio"
                name={`${id}-kind`}
                className="accent-teal"
                checked={selected}
                onChange={() => set("kind", value)}
              />
              {label}
            </label>
          );
        })}
      </div>
      {isWords(draft.kind) ? (
        <Field
          label={draft.kind === "Note" ? "Note" : "What to eat"}
          hint={
            draft.kind === "Note" &&
            "A note has no nutrition and stays off the shopping list."
          }
        >
          <input
            id={`${id}-text`}
            type="text"
            maxLength={255}
            className="input w-full"
            value={draft.text}
            onChange={(event) => set("text", event.target.value)}
            placeholder={
              draft.kind === "Note" ? "Drink 3 L of water" : "Eat out"
            }
          />
        </Field>
      ) : (
        <>
          {draft.item ? (
            <div className="flex flex-wrap items-end gap-4">
              <p className="min-w-0 flex-1 text-sm">
                <span className="block font-medium">{draft.item.name}</span>
                <button
                  type="button"
                  className="text-link"
                  onClick={() => set("item", null)}
                >
                  Choose another
                </button>
              </p>
              <Field label={draft.kind === "Food" ? "Grams" : "Servings"}>
                <input
                  id={`${id}-amount`}
                  type="number"
                  inputMode="decimal"
                  min={0}
                  step="any"
                  className="input tabular-nums w-28"
                  value={draft.amount}
                  onChange={(event) => set("amount", event.target.value)}
                />
              </Field>
            </div>
          ) : (
            <FoodPicker date={date} onSelect={pick} />
          )}
        </>
      )}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        {draft.kind !== "Note" && (
          <Field label="Notes">
            <input
              id={`${id}-notes`}
              type="text"
              className="input w-full"
              value={draft.notes}
              onChange={(event) => set("notes", event.target.value)}
            />
          </Field>
        )}
        {plan.prepSessions.length > 0 && (
          <Field label="Cooking session">
            <Select
              id={`${id}-session`}
              value={draft.prepSessionId}
              onChange={(next) => set("prepSessionId", next)}
              options={[
                { value: "", label: "None" },
                ...plan.prepSessions.map((session) => ({
                  value: session.id,
                  label: session.title,
                })),
              ]}
            />
          </Field>
        )}
      </div>
      {error && <ErrorNote>{error}</ErrorNote>}
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save entry
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
    </form>
  );
}
