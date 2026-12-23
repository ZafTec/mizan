"use client";

import { useId, useState } from "react";
import FoodSearch from "@/components/planning/FoodSearch";
import { Select } from "@/components/ui/select";
import { createManualPrice, type PriceRegionOverview } from "@/lib/api/prices";
import type { FoodChoice } from "@/lib/planning/rules";
import { formatMoney } from "@/lib/prices/format";
import {
  parseManualPrice,
  PRICE_UNITS,
  type ManualPriceForm,
} from "@/lib/prices/schema";
import { appToast, getErrorMessage } from "@/lib/toast";

type Errors = Partial<Record<keyof ManualPriceForm, string>>;

/** A price an administrator enters: seen in a shop, or a rough estimate. Without `food` it asks which one. */
export default function PriceForm({
  region,
  food: fixedFood,
  onDone,
  onCancel,
}: {
  region: Pick<PriceRegionOverview, "code" | "currency">;
  food?: FoodChoice;
  onDone: () => void;
  onCancel: () => void;
}) {
  const id = useId();
  const [chosen, setChosen] = useState<FoodChoice | null>(null);
  const food = fixedFood ?? chosen;
  const [price, setPrice] = useState("");
  const [quantity, setQuantity] = useState("1");
  const [unit, setUnit] = useState("kg");
  const [estimate, setEstimate] = useState(false);
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const parsed = parseManualPrice({
      foodId: food?.id ?? "",
      regionCode: region.code,
      price,
      quantity,
      unit,
      confidence: estimate ? "Estimated" : "Observed",
    });
    if (parsed.errors) {
      setErrors(parsed.errors);
      return;
    }
    setErrors({});
    setFailure(null);
    setBusy(true);
    try {
      await createManualPrice(parsed.value);
      appToast.success(
        `${food?.name}: ${formatMoney(parsed.value.price, region.currency)} for ${parsed.value.quantity} ${parsed.value.unit} saved`,
      );
      onDone();
    } catch (error) {
      setFailure(getErrorMessage(error, "Could not save the price"));
      setBusy(false);
    }
  };

  const problem =
    errors.price ?? errors.quantity ?? errors.unit ?? errors.regionCode;

  return (
    <form
      onSubmit={submit}
      noValidate
      aria-label={fixedFood ? `Price for ${fixedFood.name}` : "New price"}
      className="mt-3 flex animate-enter flex-wrap items-end gap-3"
    >
      {!fixedFood && (
        <div className="basis-full">
          <FoodSearch
            label="Food"
            value={chosen ? [chosen] : []}
            onChange={(next) => setChosen(next.at(-1) ?? null)}
            error={errors.foodId}
          />
        </div>
      )}
      <div className="w-32 max-sm:flex-1 max-sm:basis-full">
        <label htmlFor={`${id}-price`} className="label">
          Price ({region.currency})
        </label>
        <input
          id={`${id}-price`}
          type="number"
          inputMode="decimal"
          min={0}
          step="any"
          autoFocus={!!fixedFood}
          className="input tabular-nums"
          value={price}
          onChange={(event) => setPrice(event.target.value)}
          aria-invalid={errors.price ? true : undefined}
        />
      </div>
      <div className="w-24 max-sm:flex-1">
        <label htmlFor={`${id}-quantity`} className="label">
          For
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
      <div className="w-28 max-sm:flex-1">
        <label htmlFor={`${id}-unit`} className="label">
          Unit
        </label>
        <Select
          id={`${id}-unit`}
          value={unit}
          onChange={setUnit}
          options={PRICE_UNITS.map((value) => ({ value, label: value }))}
        />
      </div>
      <label className="flex min-h-11 items-center gap-2 text-sm">
        <input
          type="checkbox"
          className="size-5 accent-brand-700"
          checked={estimate}
          onChange={(event) => setEstimate(event.target.checked)}
        />
        A rough estimate
      </label>
      <div className="flex gap-2 sm:ml-auto">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          {busy ? "Saving…" : "Save price"}
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
      {(problem || failure) && (
        <p role="alert" className="basis-full text-sm text-destructive">
          {problem ?? failure}
        </p>
      )}
    </form>
  );
}
