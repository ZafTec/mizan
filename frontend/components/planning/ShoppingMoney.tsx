"use client";

import { useId, useState } from "react";
import {
  setShoppingListBudget,
  type PayShoppingListItemRequest,
  type ShoppingBudgetRequest,
  type ShoppingListDetail,
  type ShoppingListItem,
} from "@/lib/api/shoppingLists";
import { confidenceLabel, formatMoney, itemCount } from "@/lib/prices/format";
import { PRICE_UNITS } from "@/lib/prices/schema";
import { getErrorMessage } from "@/lib/toast";
import { Select } from "@/components/ui/select";
import { cn } from "@/lib/utils";

/**
 * What the list costs: still to buy, paid, and in all, against its budget when
 * it has one. The API counts a paid line at what was paid and a line at home
 * at nothing; this only prints its figures.
 */
export function ListMoney({
  list,
  onChanged,
}: {
  list: ShoppingListDetail;
  onChanged: () => Promise<void>;
}) {
  const id = useId();
  const [editing, setEditing] = useState(false);
  const priced = list.totalCost != null || list.paidTotal > 0;
  const budget = list.budget;
  const currency = list.budgetCurrency ?? list.currency;
  const compared = budget != null && list.budgetLeft != null;
  if (!priced && budget == null && !list.canEdit) return null;
  const toBuy = list.remainingCostToBuy ?? list.remainingCost;
  const facts = [
    {
      label: "To buy",
      value: toBuy != null ? formatMoney(toBuy, list.currency) : "No price",
    },
    { label: "Paid", value: formatMoney(list.paidTotal, list.currency) },
    {
      label: "In all",
      value:
        list.expectedTotal != null
          ? formatMoney(list.expectedTotal, list.currency)
          : "No price",
    },
  ];
  const notes = [
    list.costConfidence ? confidenceLabel(list.costConfidence) : null,
    list.unpricedCount > 0
      ? `${itemCount(list.unpricedCount)} without a price`
      : null,
  ].filter(Boolean);

  return (
    <section aria-label="Cost" data-testid="list-cost" className="space-y-3">
      {priced && (
        <dl className="facts-strip">
          {facts.map((fact) => (
            <div key={fact.label}>
              <dt className="text-sm text-muted-foreground">{fact.label}</dt>
              <dd className="nutrition-value text-base! break-words whitespace-normal! tabular-nums sm:text-xl!">
                {fact.value}
              </dd>
            </div>
          ))}
        </dl>
      )}
      {budget != null && (
        <div data-testid="list-budget">
          <p
            id={`${id}-budget`}
            className="mb-1.5 flex flex-wrap justify-between gap-x-4 text-sm tabular-nums"
          >
            <span className="text-muted-foreground">
              Budget {formatMoney(budget, currency)}
              {list.budgetFromPlan ? " from the plan" : ""}
            </span>
            {compared ? (
              <span
                className={cn(
                  "font-semibold",
                  list.overBudget && "text-destructive",
                )}
              >
                {formatMoney(Math.abs(list.budgetLeft!), currency)}{" "}
                {list.overBudget ? "over" : "left"}
              </span>
            ) : (
              currency !== list.currency && (
                <span className="text-muted-foreground">
                  Prices here are in {list.currency}
                </span>
              )
            )}
          </p>
          {compared && (
            <div
              role="meter"
              aria-labelledby={`${id}-budget`}
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={Math.min(
                100,
                Math.round((list.budgetShare ?? 0) * 100),
              )}
              className="h-1.5 overflow-hidden rounded-[1px] bg-muted"
            >
              <div
                className={cn(
                  "h-full origin-left transition-transform duration-slow ease-out",
                  list.overBudget ? "bg-destructive" : "bg-chart-1",
                )}
                style={{
                  transform: `scaleX(${Math.min(1, list.budgetShare ?? 0)})`,
                }}
              />
            </div>
          )}
        </div>
      )}
      {(notes.length > 0 || list.canEdit) && (
        <div className="flex flex-wrap items-center justify-between gap-x-4">
          <p className="text-xs text-muted-foreground">{notes.join(" · ")}</p>
          {list.canEdit && !editing && (
            <button
              type="button"
              className="text-link min-h-11 print:hidden"
              onClick={() => setEditing(true)}
            >
              {budget != null ? "Change the budget" : "Set a budget"}
            </button>
          )}
        </div>
      )}
      {editing && (
        <BudgetForm
          list={list}
          currency={currency}
          onDone={async () => {
            setEditing(false);
            await onChanged();
          }}
          onCancel={() => setEditing(false)}
        />
      )}
    </section>
  );
}

function BudgetForm({
  list,
  currency,
  onDone,
  onCancel,
}: {
  list: ShoppingListDetail;
  currency: string;
  onDone: () => Promise<void>;
  onCancel: () => void;
}) {
  const id = useId();
  const [amount, setAmount] = useState(
    list.budget != null ? String(list.budget) : "",
  );
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const save = async (budget: ShoppingBudgetRequest) => {
    setBusy(true);
    setError(null);
    try {
      await setShoppingListBudget(list.id, budget);
      await onDone();
    } catch (caught) {
      setError(getErrorMessage(caught, "Could not save the budget"));
      setBusy(false);
    }
  };

  return (
    <form
      aria-label="Budget"
      className="flex animate-enter flex-wrap items-end gap-3 border-b border-border pb-4 print:hidden"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (!(Number(amount) > 0)) {
          setError("The budget must be above zero.");
          return;
        }
        void save({
          amount: Number(amount),
          currency: list.budget != null ? currency : null,
          fromPlan: false,
        });
      }}
    >
      <div className="w-40">
        <label htmlFor={`${id}-amount`} className="label">
          Budget in {currency}
        </label>
        <input
          id={`${id}-amount`}
          type="number"
          inputMode="decimal"
          min={0}
          step="any"
          autoFocus
          className="input tabular-nums"
          value={amount}
          onChange={(event) => setAmount(event.target.value)}
          aria-invalid={error ? true : undefined}
        />
      </div>
      <div className="flex flex-wrap gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save budget
        </button>
        {list.mealPlanId && !list.budgetFromPlan && (
          <button
            type="button"
            className="btn-secondary btn-sm min-h-11"
            disabled={busy}
            onClick={() => void save({ fromPlan: true })}
          >
            Use the plan&apos;s
          </button>
        )}
        {list.budget != null && (
          <button
            type="button"
            className="btn-ghost btn-sm min-h-11"
            disabled={busy}
            onClick={() => void save({ amount: null, fromPlan: false })}
          >
            No budget
          </button>
        )}
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
      {error && (
        <p role="alert" className="input-error basis-full text-sm">
          {error}
        </p>
      )}
    </form>
  );
}

/** What was paid for one item. The amount is the line's own unless another is given. */
export function PaidForm({
  item,
  currency,
  onSubmit,
  onClear,
  onCancel,
}: {
  item: ShoppingListItem;
  currency: string;
  onSubmit: (value: PayShoppingListItemRequest) => Promise<void>;
  /** Takes back a price that was entered. */
  onClear?: () => Promise<void>;
  onCancel: () => void;
}) {
  const id = useId();
  const [price, setPrice] = useState(
    item.paidPrice != null ? String(item.paidPrice) : "",
  );
  const [other, setOther] = useState(false);
  const [quantity, setQuantity] = useState("");
  const [unit, setUnit] = useState("kg");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const run = async (work: () => Promise<void>, fallback: string) => {
    setBusy(true);
    setError(null);
    try {
      await work();
    } catch (caught) {
      setError(getErrorMessage(caught, fallback));
      setBusy(false);
    }
  };

  return (
    <form
      aria-label={`Paid for ${item.itemName}`}
      className="flex animate-enter flex-wrap items-end gap-3 border-b border-border py-4"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (!(Number(price) > 0)) {
          setError("Enter what you paid.");
          return;
        }
        if (other && !(Number(quantity) > 0)) {
          setError("Say how much you bought.");
          return;
        }
        void run(
          () =>
            onSubmit({
              price: Number(price),
              ...(other ? { quantity: Number(quantity), unit } : {}),
            }),
          "Could not save the price",
        );
      }}
    >
      <p className="basis-full font-medium break-words">{item.itemName}</p>
      <div className="w-36">
        <label htmlFor={`${id}-price`} className="label">
          You paid ({currency})
        </label>
        <input
          id={`${id}-price`}
          type="number"
          inputMode="decimal"
          min={0}
          step="any"
          autoFocus
          className="input tabular-nums"
          placeholder={
            item.costToBuy != null
              ? String(item.costToBuy)
              : item.cost != null
                ? String(item.cost)
                : undefined
          }
          value={price}
          onChange={(event) => setPrice(event.target.value)}
        />
      </div>
      {other ? (
        <>
          <div className="w-24">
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
            />
          </div>
          <div className="w-28">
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
        </>
      ) : (
        <button
          type="button"
          className="text-link min-h-11"
          onClick={() => setOther(true)}
        >
          Bought another amount
        </button>
      )}
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save
        </button>
        {onClear && (
          <button
            type="button"
            className="btn-ghost-destructive btn-sm min-h-11"
            disabled={busy}
            onClick={() => void run(onClear, "Could not take the price back")}
          >
            Take it back
          </button>
        )}
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
      {error && (
        <p role="alert" className="input-error basis-full text-sm">
          {error}
        </p>
      )}
    </form>
  );
}
