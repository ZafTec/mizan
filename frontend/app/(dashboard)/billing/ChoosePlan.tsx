"use client";

import { useState } from "react";
import {
  type BillingPlan,
  pickPlans,
  yearlySavingPercent,
  formatMoney,
  cadence,
  describeDeal,
} from "@/lib/billing";
import { EmptyState } from "@/components/ui/states";
import { cn } from "@/lib/utils";
import Loading from "@/components/Loading";
import { formatDate } from "./formatDate";

const PRO_PERKS = [
  "100 meal estimates a day, from words or a photo",
  "A working daily assistant allowance",
  "The Telegram bot",
  "Coach relationships",
];

export function ChoosePlan({
  plans,
  checkingOut,
  onChoose,
}: {
  plans: BillingPlan[];
  checkingOut: string | null;
  onChoose: (plan: BillingPlan) => void;
}) {
  const { monthly, yearly } = pickPlans(plans);
  const [interval, setBillingInterval] = useState<"month" | "year">(
    monthly ? "month" : "year",
  );
  const plan = interval === "year" ? (yearly ?? monthly) : (monthly ?? yearly);
  const saving = yearlySavingPercent(monthly, yearly);

  if (!plan) {
    return (
      <EmptyState className="border-t border-foreground">
        Pro is not on sale right now. Check back soon.
      </EmptyState>
    );
  }

  const deal = plan.deal;
  return (
    <section aria-labelledby="plan-title" className="card max-w-md p-6 sm:p-8">
      {monthly && yearly && (
        <div
          role="radiogroup"
          aria-label="Billing period"
          className="mb-5 grid grid-cols-2 rounded-md border border-border p-0.5 text-sm"
        >
          {(["month", "year"] as const).map((value) => (
            <button
              key={value}
              type="button"
              role="radio"
              aria-checked={interval === value}
              onClick={() => setBillingInterval(value)}
              className={cn(
                "min-h-11 rounded-[2px] px-3 font-medium transition-colors duration-instant",
                interval === value
                  ? "bg-foreground text-background"
                  : "text-muted-foreground hover:text-foreground",
              )}
            >
              {value === "month"
                ? "Monthly"
                : `Yearly${saving ? ` · save ${saving}%` : ""}`}
            </button>
          ))}
        </div>
      )}

      <h2 id="plan-title">{plan.name}</h2>
      <div className="mt-2 flex flex-wrap items-baseline gap-2">
        {deal ? (
          <>
            <span className="tabular-nums text-3xl font-semibold tracking-tight">
              {formatMoney(deal.discountedAmountCents, plan.currency)}
            </span>
            <span className="tabular-nums text-base text-muted-foreground line-through">
              {formatMoney(plan.amountCents, plan.currency)}
            </span>
          </>
        ) : (
          <span className="tabular-nums text-3xl font-semibold tracking-tight">
            {formatMoney(plan.amountCents, plan.currency)}
          </span>
        )}
        <span className="text-xs tracking-[0.14em] text-muted-foreground uppercase">
          {cadence(plan.interval)}
        </span>
      </div>
      {deal && (
        <p className="mt-2 text-sm font-medium text-teal">
          {deal.label}: {describeDeal(deal, plan.interval)}
          {deal.expiresAt ? `, until ${formatDate(deal.expiresAt)}` : ""}
        </p>
      )}
      <p className="mt-3 text-sm text-muted-foreground">
        {plan.trialDays ? `${plan.trialDays}-day free trial. ` : ""}Cancel
        anytime from this page.
      </p>
      <Perks />
      <button
        type="button"
        disabled={checkingOut !== null}
        onClick={() => onChoose(plan)}
        className="btn-primary mt-6 min-h-12 w-full"
      >
        {checkingOut === plan.id ? <Loading size="sm" /> : "Go Pro"}
      </button>
      <p className="mt-4 text-center text-[13px] text-muted-foreground">
        Rather run it yourself?{" "}
        <a
          href="https://github.com/ZafTec/mizan#self-hosting"
          className="text-link"
        >
          Read the setup guide
        </a>
      </p>
    </section>
  );
}

/** What Pro adds, as a ruled list. */
export function Perks() {
  return (
    <ul className="mt-4 border-t border-border">
      {PRO_PERKS.map((perk) => (
        <li key={perk} className="border-b border-border py-2.5 text-sm">
          {perk}
        </li>
      ))}
    </ul>
  );
}
