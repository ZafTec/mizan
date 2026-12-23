"use client";

import { useId, useState } from "react";
import FoodSearch from "@/components/planning/FoodSearch";
import { Select } from "@/components/ui/select";
import { updatePriceAlias, type PriceSourceAlias } from "@/lib/api/prices";
import type { FoodChoice } from "@/lib/planning/rules";
import { matchOutcome } from "@/lib/prices/format";
import {
  parseAliasMapping,
  PRICE_UNITS,
  type AliasMappingForm,
} from "@/lib/prices/schema";
import { appToast, getErrorMessage } from "@/lib/toast";

/** The size to start from: what a person set, what the name says, or what the listing says. */
export function sizeOf(alias: PriceSourceAlias): {
  quantity: number | null;
  unit: string | null;
} {
  if (alias.quantity != null && alias.unit)
    return { quantity: alias.quantity, unit: alias.unit };
  if (alias.suggestedQuantity != null && alias.suggestedUnit)
    return { quantity: alias.suggestedQuantity, unit: alias.suggestedUnit };
  return { quantity: null, unit: null };
}

/** Choose the food a product is and how much one holds. Saving stores its price. */
export default function MatchForm({
  alias,
  food: initialFood,
  onDone,
  onCancel,
}: {
  alias: PriceSourceAlias;
  food?: FoodChoice;
  onDone: () => void;
  onCancel: () => void;
}) {
  const id = useId();
  const size = sizeOf(alias);
  const [food, setFood] = useState<FoodChoice | null>(initialFood ?? null);
  const [quantity, setQuantity] = useState(
    String(size.quantity ?? alias.lastSeenQuantity ?? ""),
  );
  const [unit, setUnit] = useState(size.unit ?? alias.lastSeenUnit ?? "");
  const [errors, setErrors] = useState<
    Partial<Record<keyof AliasMappingForm, string>>
  >({});
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    const parsed = parseAliasMapping({
      foodId: food?.id ?? "",
      quantity,
      unit,
    });
    if (parsed.errors) {
      setErrors(parsed.errors);
      return;
    }
    setErrors({});
    setFailure(null);
    setBusy(true);
    try {
      const result = await updatePriceAlias(alias.id, {
        ...parsed.value,
        ignored: false,
      });
      appToast.success(
        matchOutcome(result.price, alias.productName, food?.name ?? "the food"),
      );
      onDone();
    } catch (error) {
      setFailure(getErrorMessage(error, "Could not match the product"));
      setBusy(false);
    }
  };

  return (
    <form
      onSubmit={save}
      aria-label={`Match ${alias.productName}`}
      className="mt-3 grid animate-enter gap-3 sm:grid-cols-[minmax(0,1fr)_auto_auto_auto] sm:items-end"
    >
      <FoodSearch
        label="Food"
        value={food ? [food] : []}
        onChange={(next) => setFood(next.at(-1) ?? null)}
        error={errors.foodId}
      />
      <div className="grid grid-cols-2 gap-3 sm:contents">
        <div className="sm:w-24">
          <label htmlFor={`${id}-quantity`} className="label">
            One holds
          </label>
          <input
            id={`${id}-quantity`}
            type="number"
            inputMode="decimal"
            min={0}
            step="any"
            className="input tabular-nums"
            value={quantity}
            onChange={(event) => setQuantity(event.target.value)}
            aria-invalid={errors.quantity ? true : undefined}
          />
        </div>
        <div className="sm:w-28">
          <label htmlFor={`${id}-unit`} className="label">
            Unit
          </label>
          <Select
            id={`${id}-unit`}
            value={unit}
            onChange={setUnit}
            options={[
              { value: "", label: "None" },
              ...PRICE_UNITS.map((value) => ({ value, label: value })),
            ]}
          />
        </div>
      </div>
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          {busy ? "Saving…" : "Save"}
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
      {(errors.quantity || errors.unit || failure) && (
        <p role="alert" className="text-sm text-destructive sm:col-span-4">
          {errors.quantity ?? errors.unit ?? failure}
        </p>
      )}
    </form>
  );
}
