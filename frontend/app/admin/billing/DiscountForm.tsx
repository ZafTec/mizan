"use client";

import { useState } from "react";
import type { AdminBillingPlan } from "@/lib/billing";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { toCents } from "./PlanForms";

interface NewDiscount {
  label: string;
  code: string | null;
  type: "percentage" | "flat";
  amount: number;
  recurring: boolean;
  maximumRecurringIntervals: number | null;
  expiresAt: string | null;
  planIds: string[];
}

export function CreateDiscount({
  plans,
  pending,
  onCreate,
}: {
  plans: AdminBillingPlan[];
  pending: boolean;
  onCreate: (discount: NewDiscount) => void;
}) {
  const [label, setLabel] = useState("");
  const [code, setCode] = useState("");
  const [type, setType] = useState<"percentage" | "flat">("percentage");
  const [amount, setAmount] = useState("20");
  const [recurring, setRecurring] = useState(false);
  const [periods, setPeriods] = useState("");
  const [expires, setExpires] = useState("");
  const [planIds, setPlanIds] = useState<string[]>([]);

  return (
    <form
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        onCreate({
          label: label.trim(),
          code: code.trim() || null,
          type,
          amount: type === "flat" ? toCents(amount) : Number(amount),
          recurring,
          maximumRecurringIntervals:
            recurring && periods ? Number(periods) : null,
          expiresAt: expires
            ? new Date(`${expires}T23:59:59`).toISOString()
            : null,
          planIds,
        });
      }}
    >
      <div className="border-b border-foreground pb-3">
        <h2 className="text-[20px] font-semibold">New discount</h2>
        <p className="text-xs text-muted-foreground">
          Leave the code blank for a deal: checkout applies it and the pricing
          page shows it. A yearly deal is a discount limited to the yearly plan.
        </p>
      </div>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field
          label="Label"
          hint='Shown on the pricing page, e.g. "Launch offer".'
        >
          <input
            className="input w-full"
            value={label}
            onChange={(e) => setLabel(e.target.value)}
            maxLength={100}
            required
          />
        </Field>
        <Field label="Code" hint="Optional. 3 to 16 letters or digits.">
          <input
            className="input w-full uppercase"
            value={code}
            onChange={(e) => setCode(e.target.value)}
            maxLength={16}
          />
        </Field>
        <Field label="Type">
          <Select
            value={type}
            onChange={(next) => setType(next as "percentage" | "flat")}
            options={[
              { value: "percentage", label: "Percentage off" },
              { value: "flat", label: "Amount off (USD)" },
            ]}
          />
        </Field>
        <Field label={type === "percentage" ? "Percent" : "Amount (USD)"}>
          <input
            className="input w-full tabular-nums"
            inputMode="decimal"
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
            required
          />
        </Field>
        <Field label="Expires" hint="Blank for no end date.">
          <input
            className="input w-full"
            type="date"
            value={expires}
            onChange={(e) => setExpires(e.target.value)}
          />
        </Field>
        <div className="space-y-2">
          <label className="flex items-center gap-2 text-sm text-foreground">
            <input
              type="checkbox"
              checked={recurring}
              onChange={(e) => setRecurring(e.target.checked)}
            />
            Applies to renewals too
          </label>
          {recurring && (
            <Field
              label="For how many billing periods"
              hint="Blank for as long as the subscription runs."
            >
              <input
                className="input w-full tabular-nums"
                type="number"
                inputMode="decimal"
                min={1}
                max={120}
                value={periods}
                onChange={(e) => setPeriods(e.target.value)}
              />
            </Field>
          )}
        </div>
      </div>
      {plans.length > 0 && (
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium text-foreground">
            Applies to (none checked means every plan)
          </legend>
          <div className="flex flex-wrap gap-4">
            {plans.map((plan) => (
              <label
                key={plan.id}
                className="flex items-center gap-2 text-sm text-muted-foreground"
              >
                <input
                  type="checkbox"
                  checked={planIds.includes(plan.id)}
                  onChange={(e) =>
                    setPlanIds((ids) =>
                      e.target.checked
                        ? [...ids, plan.id]
                        : ids.filter((id) => id !== plan.id),
                    )
                  }
                />
                {plan.name}
              </label>
            ))}
          </div>
        </fieldset>
      )}
      <button type="submit" className="btn-primary" disabled={pending}>
        Create in Paddle
      </button>
    </form>
  );
}
