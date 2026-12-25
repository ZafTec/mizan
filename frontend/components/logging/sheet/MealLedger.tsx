"use client";

import { useId, useState } from "react";
import { ChevronDown, Trash2 } from "lucide-react";
import { useNarrowScreen } from "@/lib/hooks/useMediaQuery";
import type { MealPreviewResult, MealLogSuggestion } from "@/lib/api/meals";
import { UsualVolumes } from "@/components/hydration/VolumeField";
import type { MealSelection } from "../logging";
import type { ManualItem, ProposedItem } from "../mealDraft";

/** Over this many items the ledger shrinks to one line on phones (6 on desktop), keeping tabs usable (#246). */
export const LEDGER_COLLAPSE_AFTER = 3;
export const LEDGER_COLLAPSE_AFTER_DESKTOP = 6;

type Row = {
  key: string;
  name: string;
  amount: string | null;
  unit: string;
  unitLabel: string;
  estimated?: boolean;
  /** Counted in ml, so its volume goes into hydration too (#88). */
  drink?: boolean;
  /** Volume alone: water has no nutrition to show. */
  volumeOnly?: boolean;
  onDrink?: (drink: boolean) => void;
  onAmount?: (value: string) => void;
  onName?: (value: string) => void;
  onRemove: () => void;
};

function figures(preview: MealPreviewResult | null, key: string) {
  const line = preview?.lines.find((item) => item.key === key);
  return line
    ? {
        calories: line.calories ?? null,
        protein: line.proteinGrams ?? null,
        share: line.proteinShare ?? 0,
      }
    : null;
}

const tenth = (value: number) => Math.round(value * 10) / 10;

/**
 * The meal as it is built (#246): one ruled row per item with its kcal and protein from the server, its amount
 * in teal and editable in place, and a bar for its share of the meal's protein. Hidden until the first item;
 * past three items it shrinks to one summary line that opens again.
 */
export default function MealLedger({
  selected,
  proposed,
  manual,
  preview,
  disabled,
  proposalNote,
  paired,
  onPair,
  onSelectedChange,
  onProposedChange,
  onManualChange,
}: {
  selected: MealSelection[];
  proposed: ProposedItem[];
  manual: ManualItem[];
  preview: MealPreviewResult | null;
  disabled?: boolean;
  proposalNote?: React.ReactNode;
  paired: MealLogSuggestion[];
  onPair: (suggestion: MealLogSuggestion) => void;
  onSelectedChange: (next: MealSelection[]) => void;
  onProposedChange: (next: ProposedItem[]) => void;
  onManualChange: (next: ManualItem[]) => void;
}) {
  const id = useId();
  const narrow = useNarrowScreen();
  const count = selected.length + proposed.length + manual.length;
  const [open, setOpen] = useState(false);
  if (count === 0) return null;
  const collapsible =
    count > (narrow ? LEDGER_COLLAPSE_AFTER : LEDGER_COLLAPSE_AFTER_DESKTOP);

  const rows: Row[] = [
    ...proposed.map((entry) => ({
      key: entry.key,
      name: entry.name,
      amount: entry.grams,
      unit: entry.drink ? "ml" : "g",
      unitLabel: entry.drink ? "ml" : "grams",
      estimated: true,
      drink: entry.drink,
      volumeOnly: !entry.per100g,
      onDrink: entry.per100g
        ? (drink: boolean) =>
            onProposedChange(
              proposed.map((item) =>
                item.key === entry.key ? { ...item, drink } : item,
              ),
            )
        : undefined,
      onAmount: (value: string) =>
        onProposedChange(
          proposed.map((item) =>
            item.key === entry.key ? { ...item, grams: value } : item,
          ),
        ),
      onName: (value: string) =>
        onProposedChange(
          proposed.map((item) =>
            item.key === entry.key ? { ...item, name: value } : item,
          ),
        ),
      onRemove: () =>
        onProposedChange(proposed.filter((item) => item.key !== entry.key)),
    })),
    ...selected.map((entry) => ({
      key: entry.key,
      name: entry.item.name,
      amount: entry.amount,
      unit: entry.item.kind !== "food" ? "srv" : entry.item.drink ? "ml" : "g",
      unitLabel:
        entry.item.kind !== "food"
          ? "servings"
          : entry.item.drink
            ? "ml"
            : "grams",
      drink: entry.item.drink,
      onDrink:
        entry.item.kind === "food"
          ? (drink: boolean) =>
              onSelectedChange(
                selected.map((item) =>
                  item.key === entry.key
                    ? { ...item, item: { ...item.item, drink } }
                    : item,
                ),
              )
          : undefined,
      onAmount: (value: string) =>
        onSelectedChange(
          selected.map((item) =>
            item.key === entry.key ? { ...item, amount: value } : item,
          ),
        ),
      onRemove: () =>
        onSelectedChange(selected.filter((item) => item.key !== entry.key)),
    })),
    ...manual.map((entry) => ({
      key: entry.key,
      name: entry.name,
      amount: null,
      unit: "",
      unitLabel: "",
      onRemove: () =>
        onManualChange(manual.filter((item) => item.key !== entry.key)),
    })),
  ];

  // An amount only the person can give is never behind the summary line.
  const missing = (row: Row) => Boolean(row.drink) && !(Number(row.amount) > 0);
  const showRows = !collapsible || open || rows.some(missing);

  const summary = preview
    ? `${count} items · ${Math.round(preview.calories).toLocaleString()}${preview.complete ? "" : "+"} kcal · ${Math.round(preview.proteinGrams)} g protein`
    : `${count} items`;

  return (
    <section
      aria-label="Your meal"
      className="space-y-2"
      data-testid="meal-ledger"
    >
      <div className="flex items-center justify-between gap-3">
        <h3 className="text-sm font-semibold">Your meal</h3>
        {collapsible && (
          <button
            type="button"
            aria-expanded={open}
            aria-controls={`${id}-rows`}
            onClick={() => setOpen((value) => !value)}
            className="flex min-h-11 items-center gap-1.5 text-sm text-muted-foreground"
          >
            {open ? "Show less" : summary}
            <ChevronDown
              aria-hidden="true"
              size={16}
              strokeWidth={1.7}
              className={open ? "rotate-180" : ""}
            />
          </button>
        )}
      </div>
      {proposalNote}
      {showRows && (
        <ul
          id={`${id}-rows`}
          className="divide-y divide-border border-y border-border"
        >
          {rows.map((row) => {
            const line = figures(preview, row.key);
            return (
              <li
                key={row.key}
                className="grid grid-cols-[minmax(0,1fr)_auto_auto] items-center gap-x-2 py-2"
              >
                <div className="min-w-0">
                  {row.onName ? (
                    <>
                      <label
                        htmlFor={`${id}-${row.key}-name`}
                        className="sr-only"
                      >
                        Food name
                      </label>
                      <input
                        id={`${id}-${row.key}-name`}
                        value={row.name}
                        disabled={disabled}
                        maxLength={200}
                        onChange={(event) => row.onName?.(event.target.value)}
                        className="tap -ml-1 w-full rounded-sm border border-transparent bg-transparent px-1 text-sm font-medium hover:border-border focus:border-input"
                      />
                    </>
                  ) : (
                    <p className="truncate text-sm font-medium">{row.name}</p>
                  )}
                  <p className="mt-0.5 text-xs text-muted-foreground tabular-nums">
                    {row.volumeOnly
                      ? "Counts as water"
                      : line === null
                        ? "…"
                        : line.calories === null
                          ? "Nutrition unknown"
                          : `${Math.round(line.calories)} kcal · ${tenth(line.protein ?? 0)} g protein`}
                    {row.drink && !row.volumeOnly && " · Drink"}
                    {row.estimated && !row.volumeOnly && " · Estimated"}
                    {row.amount === null && " · Custom"}
                  </p>
                </div>
                <div className="flex flex-col items-end gap-1">
                  {row.amount !== null && row.onAmount ? (
                    <div className="flex items-center gap-1">
                      <label htmlFor={`${id}-${row.key}`} className="sr-only">
                        {row.name} amount in {row.unitLabel}
                      </label>
                      <input
                        id={`${id}-${row.key}`}
                        type="number"
                        inputMode="decimal"
                        min="0.01"
                        step="any"
                        required
                        disabled={disabled}
                        value={row.amount}
                        onChange={(event) => row.onAmount?.(event.target.value)}
                        className="tap w-[72px] rounded-[2px] border border-transparent border-b-[1.5px] border-b-teal/60 bg-teal-soft px-1.5 text-right font-semibold tabular-nums text-teal hover:border-border focus:border-input focus:bg-card"
                      />
                      {row.onDrink ? (
                        // The unit says which it is, and turns a food into a drink and back.
                        <button
                          type="button"
                          disabled={disabled}
                          aria-pressed={Boolean(row.drink)}
                          aria-label={`${row.name} is a drink`}
                          title={
                            row.drink
                              ? "A drink, in ml. Press to weigh it in grams."
                              : "In grams. Press if it is a drink."
                          }
                          onClick={() => row.onDrink?.(!row.drink)}
                          className="tap w-8 rounded-sm text-xs text-teal underline decoration-dotted underline-offset-4 hover:bg-muted"
                        >
                          {row.unit}
                        </button>
                      ) : (
                        <span className="w-8 text-center text-xs text-teal">
                          {row.unit}
                        </span>
                      )}
                    </div>
                  ) : null}
                  {line && line.protein !== null && (
                    <span
                      aria-hidden="true"
                      className="block h-1 w-16 overflow-hidden rounded-full bg-muted"
                      title={`${line.share}% of the meal's protein`}
                    >
                      <span
                        className="block h-full bg-teal"
                        style={{ width: `${line.share}%` }}
                      />
                    </span>
                  )}
                </div>
                <button
                  type="button"
                  disabled={disabled}
                  aria-label={`Remove ${row.name}`}
                  onClick={row.onRemove}
                  className="icon-button-destructive"
                >
                  <Trash2 aria-hidden="true" size={16} strokeWidth={1.7} />
                </button>
                {missing(row) && row.onAmount && (
                  <div className="col-span-full pt-1 pb-1">
                    <p className="mb-1.5 text-xs text-muted-foreground">
                      How much was it?
                    </p>
                    <UsualVolumes
                      name={row.name}
                      disabled={disabled}
                      onPick={(volume) => row.onAmount?.(String(volume))}
                    />
                  </div>
                )}
              </li>
            );
          })}
        </ul>
      )}
      {paired.length > 0 && (
        <div
          role="group"
          aria-label="Frequently paired with this meal"
          className="pt-1"
        >
          <p className="mb-1.5 text-xs text-muted-foreground">
            Frequently paired with this meal
          </p>
          <ul className="flex flex-wrap gap-2">
            {paired.map((suggestion) => {
              const amount =
                suggestion.grams != null
                  ? `${tenth(suggestion.grams)} g`
                  : `${suggestion.servings ?? 1} srv`;
              return (
                <li
                  key={`${suggestion.kind}-${suggestion.foodId ?? suggestion.recipeId}`}
                >
                  <button
                    type="button"
                    disabled={disabled}
                    onClick={() => onPair(suggestion)}
                    aria-label={`Add ${suggestion.name}, ${amount}`}
                    className="flex min-h-11 items-center gap-1.5 rounded-sm border border-border px-3 text-sm hover:bg-muted"
                  >
                    <span aria-hidden="true" className="text-teal">
                      +
                    </span>
                    {suggestion.name}
                    <span className="text-xs text-muted-foreground">
                      {amount}
                    </span>
                  </button>
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </section>
  );
}
