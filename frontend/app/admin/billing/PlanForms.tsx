"use client";

import { useState } from "react";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { type AdminBillingPlan, formatMoney } from "@/lib/billing";

/** "2.99" -> 299. Empty or unparseable input is NaN, which the API rejects with a message. */
export function toCents(dollars: string): number {
  return Math.round(Number.parseFloat(dollars) * 100);
}

interface NewPlan {
  name: string;
  description: string | null;
  interval: "month" | "year";
  amountCents: number;
  trialDays: number | null;
  sortOrder: number;
}

export function CreatePlan({
  pending,
  onCreate,
}: {
  pending: boolean;
  onCreate: (plan: NewPlan) => void;
}) {
  const [name, setName] = useState("Pro Monthly");
  const [interval, setIntervalValue] = useState<"month" | "year">("month");
  const [price, setPrice] = useState("2.99");
  const [trial, setTrial] = useState("");
  const [sortOrder, setSortOrder] = useState("0");

  return (
    <form
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        onCreate({
          name: name.trim(),
          description: null,
          interval,
          amountCents: toCents(price),
          trialDays: trial ? Number(trial) : null,
          sortOrder: Number(sortOrder) || 0,
        });
      }}
    >
      <h2 className="log-section-header text-[20px] font-semibold">New plan</h2>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Name" hint="Shown at checkout and on invoices.">
          <input
            className="input w-full"
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={100}
            required
          />
        </Field>
        <Field label="Billed">
          <Select
            value={interval}
            onChange={(next) => setIntervalValue(next as "month" | "year")}
            options={[
              { value: "month", label: "Monthly" },
              { value: "year", label: "Yearly" },
            ]}
          />
        </Field>
        <Field label="Price (USD)">
          <input
            className="input w-full tabular-nums"
            inputMode="decimal"
            value={price}
            onChange={(e) => setPrice(e.target.value)}
            required
          />
        </Field>
        <Field
          label="Free trial (days)"
          hint="Blank for none. A card is still required."
        >
          <input
            className="input w-full tabular-nums"
            type="number"
            inputMode="decimal"
            min={0}
            max={90}
            value={trial}
            onChange={(e) => setTrial(e.target.value)}
          />
        </Field>
        <Field label="Order" hint="Lower shows first.">
          <input
            className="input w-full tabular-nums"
            type="number"
            inputMode="decimal"
            min={0}
            max={1000}
            value={sortOrder}
            onChange={(e) => setSortOrder(e.target.value)}
          />
        </Field>
      </div>
      <button type="submit" className="btn-primary" disabled={pending}>
        Create in Paddle
      </button>
    </form>
  );
}

/** A dialog footer for a form in the body: the submit names the form. */
export function FormActions({
  form,
  pending,
  submit,
  onCancel,
}: {
  form: string;
  pending: boolean;
  submit: string;
  onCancel: () => void;
}) {
  return (
    <>
      <button type="button" className="btn-ghost" onClick={onCancel}>
        Cancel
      </button>
      <button
        type="submit"
        form={form}
        className="btn-primary"
        disabled={pending}
      >
        {submit}
      </button>
    </>
  );
}

export function Reprice({
  plan,
  onSave,
}: {
  plan: AdminBillingPlan;
  onSave: (amountCents: number, trialDays: number | null) => void;
}) {
  const [price, setPrice] = useState((plan.amountCents / 100).toFixed(2));
  const [trial, setTrial] = useState(
    plan.trialDays ? String(plan.trialDays) : "",
  );

  return (
    <form
      id="reprice-plan"
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        onSave(toCents(price), trial ? Number(trial) : null);
      }}
    >
      <p className="text-sm text-muted-foreground">
        Creates a new price in Paddle and archives the current one. The{" "}
        {plan.subscribers} existing subscriber(s) keep paying{" "}
        {formatMoney(plan.amountCents, plan.currency)}; deals limited to this
        plan carry over.
      </p>
      <Field label="Price (USD)">
        <input
          className="input w-full tabular-nums"
          inputMode="decimal"
          value={price}
          onChange={(e) => setPrice(e.target.value)}
          required
        />
      </Field>
      <Field label="Free trial (days)">
        <input
          className="input w-full tabular-nums"
          type="number"
          inputMode="decimal"
          min={0}
          max={90}
          value={trial}
          onChange={(e) => setTrial(e.target.value)}
        />
      </Field>
    </form>
  );
}

export function EditPlan({
  plan,
  onSave,
}: {
  plan: AdminBillingPlan;
  onSave: (body: {
    name: string;
    description: string | null;
    sortOrder: number;
  }) => void;
}) {
  const [name, setName] = useState(plan.name);
  const [description, setDescription] = useState(plan.description ?? "");
  const [sortOrder, setSortOrder] = useState(String(plan.sortOrder));

  return (
    <form
      id="edit-plan"
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        onSave({
          name: name.trim(),
          description: description.trim() || null,
          sortOrder: Number(sortOrder) || 0,
        });
      }}
    >
      <Field
        label="Name"
        hint="Mizan's label. Paddle keeps the name the price was created with."
      >
        <input
          className="input w-full"
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={100}
          required
        />
      </Field>
      <Field label="Description">
        <textarea
          className="input w-full"
          rows={2}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          maxLength={500}
        />
      </Field>
      <Field label="Order">
        <input
          className="input w-full tabular-nums"
          type="number"
          inputMode="decimal"
          min={0}
          max={1000}
          value={sortOrder}
          onChange={(e) => setSortOrder(e.target.value)}
        />
      </Field>
    </form>
  );
}
