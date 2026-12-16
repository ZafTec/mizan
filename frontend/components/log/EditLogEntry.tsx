"use client";

import { useId, useState } from "react";
import { useRouter } from "next/navigation";
import { Pencil } from "lucide-react";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { updateMealEntry } from "@/lib/api/meals";
import { MEAL_TYPES, formatMealType } from "@/lib/utils/mealType";
import { appToast, getErrorMessage } from "@/lib/toast";
import { changeList } from "@/components/motion/changeList";

/**
 * Changes one logged row in place (#234): its amount, meal or day. A row
 * logged by weight takes grams, one logged in servings takes servings. The
 * API scales the row's nutrition; this form does no arithmetic.
 */
export default function EditLogEntry({
  id,
  name,
  amountGrams,
  servings,
  mealType,
  date,
  today,
  open: controlledOpen,
  onOpenChange,
}: {
  id: string;
  name: string;
  amountGrams: number | null | undefined;
  servings: number;
  mealType: string;
  date: string;
  today: string;
  /** Opened from elsewhere (the Edit on a logged toast): no pencil, the opener holds the state. */
  open?: boolean;
  onOpenChange?: (open: boolean) => void;
}) {
  const fieldId = useId();
  const router = useRouter();
  const byWeight = amountGrams != null;
  const controlled = controlledOpen !== undefined;
  const [ownOpen, setOwnOpen] = useState(false);
  const open = controlled ? controlledOpen : ownOpen;
  const setOpen = (next: boolean) =>
    controlled ? onOpenChange?.(next) : setOwnOpen(next);
  const [amount, setAmount] = useState(
    String(byWeight ? amountGrams : servings),
  );
  const [meal, setMeal] = useState(mealType.toUpperCase());
  const [day, setDay] = useState(date);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const reset = () => {
    setAmount(String(byWeight ? amountGrams : servings));
    setMeal(mealType.toUpperCase());
    setDay(date);
    setError(null);
  };

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    const value = Number(amount);
    if (!(value > 0)) {
      setError(byWeight ? "Give the amount in grams." : "Give the servings.");
      return;
    }
    const original = byWeight ? amountGrams : servings;
    setBusy(true);
    setError(null);
    try {
      await updateMealEntry(id, {
        amountGrams: byWeight && value !== original ? value : null,
        servings: !byWeight && value !== original ? value : null,
        mealType: meal !== mealType.toUpperCase() ? meal : null,
        entryDate: day !== date ? day : null,
      });
      appToast.success(`${name} updated`);
      setOpen(false);
      changeList(() => router.refresh());
    } catch (caught) {
      setError(getErrorMessage(caught, "Could not change this entry."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      {!controlled && (
        <button
          type="button"
          className="icon-button"
          aria-label={`Change ${name}`}
          onClick={() => {
            reset();
            setOpen(true);
          }}
        >
          <Pencil size={15} />
        </button>
      )}
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Change {name}</DialogTitle>
            <DialogDescription>
              The calories and macros change with the amount.
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={save} className="space-y-4" noValidate>
            <div>
              <label htmlFor={`${fieldId}-amount`} className="label">
                {byWeight ? "Amount (g)" : "Servings"}
              </label>
              <input
                id={`${fieldId}-amount`}
                type="number"
                inputMode="decimal"
                min={0}
                step="any"
                className="input tabular-nums w-full"
                value={amount}
                onChange={(event) => setAmount(event.target.value)}
                autoFocus
              />
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div>
                <label htmlFor={`${fieldId}-meal`} className="label">
                  Meal
                </label>
                <select
                  id={`${fieldId}-meal`}
                  className="input w-full"
                  value={meal}
                  onChange={(event) => setMeal(event.target.value)}
                >
                  {[...new Set([...MEAL_TYPES, meal])].map((type) => (
                    <option key={type} value={type}>
                      {formatMealType(type)}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label htmlFor={`${fieldId}-date`} className="label">
                  Day
                </label>
                <input
                  id={`${fieldId}-date`}
                  type="date"
                  className="input w-full"
                  max={today}
                  value={day}
                  onChange={(event) => setDay(event.target.value)}
                />
              </div>
            </div>
            {error && (
              <p role="alert" className="input-error text-sm">
                {error}
              </p>
            )}
            <div className="flex gap-3">
              <button
                type="submit"
                className="btn-primary min-h-11 flex-1"
                disabled={busy}
              >
                {busy ? "Saving…" : "Save"}
              </button>
              <button
                type="button"
                className="btn-ghost min-h-11"
                onClick={() => setOpen(false)}
              >
                Cancel
              </button>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </>
  );
}
