"use client";

import { useState } from "react";
import {
  type MySubscription,
  type BillingPlan,
  type PlanChangePreview,
  firstErrorMessage,
  formatMoney,
  cadence,
} from "@/lib/billing";
import { appToast } from "@/lib/toast";
import { getBillingPortal } from "@/lib/paddle";
import { clientApi } from "@/lib/api.client";
import { ErrorNote } from "@/components/ui/states";
import Loading from "@/components/Loading";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { Modal } from "@/components/ui/dialog";
import { formatDate } from "./formatDate";
import { Perks } from "./ChoosePlan";

export function Subscribed({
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
        <ErrorNote className="ledger-row">
          The last payment did not go through. Update your payment method to
          keep Pro.
        </ErrorNote>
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
