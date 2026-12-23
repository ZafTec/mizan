"use client";

import { useCallback, useEffect, useState } from "react";
import { useSession } from "@/lib/auth-client";
import { useSubscription } from "@/lib/hooks/useSubscription";
import { clientApi } from "@/lib/api.client";
import { openCheckout, getBillingPortal, getPaddle } from "@/lib/paddle";
import {
  cadence,
  describeDeal,
  firstErrorMessage,
  formatMoney,
  pickPlans,
  yearlySavingPercent,
  type BillingPlan,
  type BillingTransaction,
  type MySubscription,
  type PlanChangePreview,
} from "@/lib/billing";
import { appToast } from "@/lib/toast";
import Loading from "@/components/Loading";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { Modal } from "@/components/ui/dialog";
import { ListSkeleton } from "@/components/ui/skeletons";
import { QuotaMeters } from "@/components/billing/QuotaMeters";
import { cn } from "@/lib/utils";

const PRO_PERKS = [
  "100 meal estimates a day, from words or a photo",
  "A working daily assistant allowance",
  "The Telegram bot",
  "Coach relationships",
];

function formatDate(value: string | null | undefined): string | null {
  if (!value) return null;
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? null
    : d.toLocaleDateString(undefined, {
        year: "numeric",
        month: "short",
        day: "numeric",
      });
}

/**
 * The billing page - docs/ARCHITECTURE.md#billing. A free account picks a plan
 * and checks out in Paddle's overlay. A subscriber sees what they pay and when,
 * switches between monthly and yearly with the cost shown first, cancels or
 * keeps the subscription, and downloads invoices. Card changes go to Paddle's
 * hosted portal, the one thing that must never touch these servers.
 */
export default function BillingView({ plans }: { plans: BillingPlan[] }) {
  const { data: session } = useSession();
  const user = session?.user;
  const { subscription, isPro, loading, refresh } = useSubscription();
  const [awaitingActivation, setAwaitingActivation] = useState(false);
  const [checkingOut, setCheckingOut] = useState<string | null>(null);

  const startCheckout = useCallback(
    async (plan: BillingPlan) => {
      if (!user?.id) {
        appToast.error("Please sign in first");
        return;
      }
      // The first call registers the checkout event handler; Paddle keeps
      // the handler from its first initialisation.
      const paddle = await getPaddle((event) => {
        const name = String(event?.name ?? "");
        if (name === "checkout.completed") {
          setAwaitingActivation(true);
        } else if (name === "checkout.closed") {
          setCheckingOut(null);
        }
      }).catch(() => undefined);
      if (!paddle) {
        appToast.error("Billing is not configured yet");
        return;
      }
      setCheckingOut(plan.id);
      const opened = await openCheckout({
        priceId: plan.paddlePriceId,
        discountId: plan.deal?.paddleDiscountId,
        userId: user.id,
        email: user.email ?? undefined,
      });

      if (!opened) {
        appToast.error("Could not open checkout");
        setCheckingOut(null);
      }
    },
    [user],
  );

  // Paddle provisions the subscription through the webhook, a few seconds
  // after checkout closes. Poll our own endpoint until the entitlement flips.
  useEffect(() => {
    if (!awaitingActivation) return;
    let tries = 0;
    const interval = setInterval(async () => {
      tries += 1;
      const next = await refresh();
      if (next?.isPro) {
        clearInterval(interval);
        setAwaitingActivation(false);
        setCheckingOut(null);
        appToast.success("You're on Pro. Welcome aboard.");
      } else if (tries >= 20) {
        clearInterval(interval);
        setAwaitingActivation(false);
        setCheckingOut(null);
        appToast.info(
          "Still waiting on Paddle",
          "Your payment went through. Pro switches on as soon as Paddle confirms it; refresh in a minute.",
        );
      }
    }, 3000);
    return () => clearInterval(interval);
  }, [awaitingActivation, refresh]);

  // Arriving from a pricing CTA or an upgrade prompt opens checkout directly.
  useEffect(() => {
    if (!user?.id || loading || isPro) return;
    const requested = new URLSearchParams(window.location.search).get(
      "checkout",
    );
    if (!requested) return;
    const { monthly, yearly } = pickPlans(plans);
    const plan =
      requested === "pro-yearly" ? (yearly ?? monthly) : (monthly ?? yearly);
    if (!plan) return;
    // After this render, so the overlay opens over a settled page. The URL
    // is cleared in the same tick, so a cancelled run leaves it for the next.
    const timer = setTimeout(() => {
      window.history.replaceState({}, "", "/billing");
      void startCheckout(plan);
    }, 0);
    return () => clearTimeout(timer);
  }, [user, loading, isPro, plans, startCheckout]);

  return (
    <div className="log-page space-y-10" data-testid="billing-page">
      <header className="log-page-header mb-0!">
        <div>
          <h1>Billing</h1>
          <p className="mt-1.5 text-muted-foreground">
            Your Mizan plan. Payments are handled by Paddle, our merchant of
            record.
          </p>
        </div>
      </header>

      {awaitingActivation && (
        <p
          role="status"
          className="flex min-h-11 items-center gap-3 rounded-md bg-teal-soft px-4 py-3 text-sm transition-opacity duration-medium ease-out starting:opacity-0"
        >
          <Loading size="sm" />
          Switching on Pro. This usually takes a few seconds.
        </p>
      )}

      {loading && !subscription ? (
        <ListSkeleton header={false} count={3} />
      ) : isPro && subscription ? (
        <Subscribed
          subscription={subscription}
          plans={plans}
          onChanged={refresh}
        />
      ) : (
        <ChoosePlan
          plans={plans}
          checkingOut={checkingOut}
          onChoose={startCheckout}
        />
      )}

      {user && <QuotaMeters />}

      {subscription?.hasBillingAccount && <History />}

      <p className="border-t border-border pt-4 text-[13px] text-muted-foreground">
        Prices in USD, taxes added where they apply. 14-day refund on your first
        subscription.{" "}
        <a
          href="https://zaftech.co/refunds"
          target="_blank"
          rel="noopener noreferrer"
          className="text-link"
        >
          Refund policy
        </a>
        {" · "}
        <a
          href="https://zaftech.co/terms"
          target="_blank"
          rel="noopener noreferrer"
          className="text-link"
        >
          Terms
        </a>
      </p>
    </div>
  );
}

function ChoosePlan({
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
      <p className="log-empty border-t border-foreground text-muted-foreground">
        Pro is not on sale right now. Check back soon.
      </p>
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
        <p className="mt-2 text-sm font-medium text-chart-1">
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
function Perks() {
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

function Subscribed({
  subscription,
  plans,
  onChanged,
}: {
  subscription: MySubscription;
  plans: BillingPlan[];
  onChanged: () => Promise<unknown>;
}) {
  const [busy, setBusy] = useState<
    "portal" | "cancel" | "resume" | "switch" | null
  >(null);
  const [confirmCancel, setConfirmCancel] = useState(false);
  const [preview, setPreview] = useState<{
    plan: BillingPlan;
    preview: PlanChangePreview;
  } | null>(null);

  const periodEnd = formatDate(subscription.currentPeriodEnd);
  const nextBilled = formatDate(subscription.nextBilledAt);
  const cancelsAt = formatDate(subscription.cancelsAt);
  const trialEnd = formatDate(subscription.trialEndsAt);
  const switchTo = plans.find(
    (p) => p.id !== subscription.planId && p.interval !== subscription.interval,
  );

  async function run<T>(
    action: typeof busy,
    work: () => Promise<T>,
    failure: string,
  ): Promise<T | null> {
    setBusy(action);
    try {
      return await work();
    } catch (error) {
      appToast.error(firstErrorMessage(error, failure));
      return null;
    } finally {
      setBusy(null);
    }
  }

  async function openPaymentPortal() {
    const portal = await run(
      "portal",
      getBillingPortal,
      "Could not reach Paddle. Try again in a moment.",
    );
    if (!portal) return;
    const url = portal.updatePaymentMethodUrl ?? portal.overviewUrl;
    window.open(url, "_blank", "noopener,noreferrer");
  }

  async function cancel() {
    let result: MySubscription;
    try {
      result = await clientApi<MySubscription>("/api/Subscriptions/cancel", {
        method: "POST",
      });
    } catch (error) {
      throw new Error(firstErrorMessage(error, "Could not cancel"));
    }
    await onChanged();
    appToast.success(
      "Subscription canceled",
      result.cancelsAt
        ? `You keep Pro until ${formatDate(result.cancelsAt)}.`
        : undefined,
    );
  }

  async function resume() {
    const result = await run(
      "resume",
      () =>
        clientApi<MySubscription>("/api/Subscriptions/resume", {
          method: "POST",
        }),
      "Could not keep the subscription",
    );
    if (result) {
      await onChanged();
      appToast.success("Your subscription continues");
    }
  }

  async function showSwitch(plan: BillingPlan) {
    const result = await run(
      "switch",
      () =>
        clientApi<PlanChangePreview>("/api/Subscriptions/change-plan/preview", {
          method: "POST",
          body: { planId: plan.id },
        }),
      "Could not price the change",
    );
    if (result) setPreview({ plan, preview: result });
  }

  async function confirmSwitch() {
    if (!preview) return;
    const result = await run(
      "switch",
      () =>
        clientApi<MySubscription>("/api/Subscriptions/change-plan", {
          method: "POST",
          body: { planId: preview.plan.id },
        }),
      "Could not switch plans",
    );
    if (result) {
      setPreview(null);
      await onChanged();
      appToast.success(`You're on ${preview.plan.name}`);
    }
  }

  if (subscription.isLifetime) {
    return (
      <section aria-labelledby="plan-title">
        <header className="log-section-header">
          <h2 id="plan-title">Lifetime Pro</h2>
        </header>
        <p className="pt-3 text-sm text-muted-foreground">
          Thanks for being a founding member. Every feature we ship next is
          already yours.
        </p>
      </section>
    );
  }

  return (
    <section aria-labelledby="plan-title">
      <header className="log-section-header">
        <h2 id="plan-title">Your plan</h2>
        <span className="text-sm text-muted-foreground capitalize">
          {subscription.status.replace("_", " ")}
        </span>
      </header>
      <div className="ledger-row flex-wrap">
        <div className="min-w-0 flex-1">
          <p className="text-[15px] font-medium">
            {subscription.planName ?? "Pro"}
          </p>
          <p className="mt-0.5 text-[13px] text-muted-foreground">
            {cancelsAt ? (
              <>
                Ends {cancelsAt}. You keep Pro until then, and nothing more is
                charged.
              </>
            ) : subscription.status === "trialing" && trialEnd ? (
              <>Free trial until {trialEnd}; the first payment is taken then.</>
            ) : nextBilled ? (
              <>Renews {nextBilled}.</>
            ) : periodEnd ? (
              <>Paid through {periodEnd}.</>
            ) : null}
          </p>
        </div>
        {subscription.amountCents != null && (
          <p className="tabular-nums shrink-0 text-right text-[15px] font-medium">
            {formatMoney(
              subscription.amountCents,
              subscription.currency ?? "USD",
            )}
            <span className="text-sm font-normal text-muted-foreground">
              {cadence(subscription.interval)}
            </span>
          </p>
        )}
      </div>
      {subscription.status === "past_due" && (
        <p role="alert" className="ledger-row text-sm text-destructive">
          The last payment did not go through. Update your payment method to
          keep Pro.
        </p>
      )}

      <Perks />

      {subscription.canManage && (
        <div className="flex flex-wrap items-center gap-2 pt-5">
          {cancelsAt ? (
            <button
              type="button"
              onClick={resume}
              disabled={busy !== null}
              className="btn-primary btn-sm min-h-11"
            >
              {busy === "resume" ? (
                <Loading size="sm" />
              ) : (
                "Keep my subscription"
              )}
            </button>
          ) : (
            switchTo && (
              <button
                type="button"
                onClick={() => showSwitch(switchTo)}
                disabled={busy !== null}
                className="btn-secondary btn-sm min-h-11"
              >
                {busy === "switch" && !preview ? (
                  <Loading size="sm" />
                ) : (
                  `Switch to ${switchTo.interval === "year" ? "yearly" : "monthly"}`
                )}
              </button>
            )
          )}
          <button
            type="button"
            onClick={openPaymentPortal}
            disabled={busy !== null}
            className="btn-secondary btn-sm min-h-11"
          >
            {busy === "portal" ? (
              <Loading size="sm" />
            ) : (
              "Update payment method"
            )}
          </button>
          {!cancelsAt && (
            <button
              type="button"
              onClick={() => setConfirmCancel(true)}
              disabled={busy !== null}
              className="btn-ghost-destructive btn-sm min-h-11 sm:ml-auto"
            >
              Cancel subscription
            </button>
          )}
        </div>
      )}

      <ConfirmDialog
        open={confirmCancel}
        onClose={() => setConfirmCancel(false)}
        onConfirm={cancel}
        title="Cancel Pro?"
        description={`Nothing more is charged. You keep Pro until ${nextBilled ?? periodEnd ?? "the end of the period you paid for"}, then the account returns to Free. Everything you have logged stays.`}
        confirmLabel="Cancel subscription"
        pendingLabel="Cancelling…"
        cancelLabel="Keep Pro"
      />

      <Modal
        open={preview !== null}
        onClose={() => setPreview(null)}
        title={preview ? `Switch to ${preview.plan.name}?` : ""}
        footer={
          <>
            <button
              type="button"
              onClick={() => setPreview(null)}
              className="btn-ghost"
            >
              Not now
            </button>
            <button
              type="button"
              onClick={confirmSwitch}
              disabled={busy !== null}
              className="btn-primary"
            >
              {busy === "switch" ? <Loading size="sm" /> : "Confirm switch"}
            </button>
          </>
        }
      >
        {preview && (
          <div>
            <dl className="space-y-2 text-sm">
              <div className="flex justify-between gap-4">
                <dt className="text-muted-foreground">
                  {preview.preview.dueNowCents < 0
                    ? "Credit toward later bills"
                    : "Charged now"}
                </dt>
                <dd className="tabular-nums font-medium">
                  {formatMoney(
                    Math.abs(preview.preview.dueNowCents),
                    preview.preview.currency,
                  )}
                </dd>
              </div>
              {preview.preview.nextAmountCents != null && (
                <div className="flex justify-between gap-4">
                  <dt className="text-muted-foreground">
                    Then
                    {preview.preview.nextBilledAt
                      ? ` from ${formatDate(preview.preview.nextBilledAt)}`
                      : ""}
                  </dt>
                  <dd className="tabular-nums font-medium">
                    {formatMoney(
                      preview.preview.nextAmountCents,
                      preview.preview.currency,
                    )}
                    {cadence(preview.plan.interval)}
                  </dd>
                </div>
              )}
            </dl>
            <p className="mt-3 text-xs text-muted-foreground">
              The time left on your current plan is credited. Taxes are included
              where they apply.
            </p>
          </div>
        )}
      </Modal>
    </section>
  );
}

function History() {
  const [transactions, setTransactions] = useState<BillingTransaction[] | null>(
    null,
  );
  const [opening, setOpening] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    clientApi<BillingTransaction[]>("/api/Subscriptions/transactions")
      .then((items) => !cancelled && setTransactions(items))
      .catch(() => !cancelled && setTransactions([]));
    return () => {
      cancelled = true;
    };
  }, []);

  async function download(id: string) {
    setOpening(id);
    try {
      const { url } = await clientApi<{ url: string }>(
        `/api/Subscriptions/transactions/${encodeURIComponent(id)}/invoice`,
      );
      window.open(url, "_blank", "noopener,noreferrer");
    } catch (error) {
      appToast.error(
        firstErrorMessage(error, "That invoice is not ready yet."),
      );
    } finally {
      setOpening(null);
    }
  }

  return (
    <section aria-labelledby="history-heading">
      <header className="log-section-header">
        <h2 id="history-heading">Payments</h2>
      </header>
      {transactions === null ? (
        <ListSkeleton header={false} count={2} />
      ) : transactions.length === 0 ? (
        <p className="log-empty text-muted-foreground">No payments yet.</p>
      ) : (
        <ul>
          {transactions.map((t) => (
            <li key={t.id} className="ledger-row">
              <div className="min-w-0 flex-1">
                <p className="text-[15px] font-medium">
                  {formatDate(t.billedAt) ?? "Pending"}
                </p>
                <p className="mt-0.5 text-[13px] text-muted-foreground">
                  {t.invoiceNumber
                    ? `Invoice ${t.invoiceNumber}`
                    : "No invoice"}
                  {t.status === "past_due" ? " · payment failed" : ""}
                </p>
              </div>
              <span className="tabular-nums shrink-0 text-right text-[15px] font-medium">
                {formatMoney(t.totalCents, t.currency)}
              </span>
              {t.invoiceNumber && (
                <button
                  type="button"
                  onClick={() => download(t.id)}
                  disabled={opening !== null}
                  aria-label={`Download invoice ${t.invoiceNumber}`}
                  className="btn-ghost btn-sm min-h-11 shrink-0"
                >
                  {opening === t.id ? <Loading size="sm" /> : "Download"}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
