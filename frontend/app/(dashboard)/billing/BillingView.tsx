"use client";

import { useState, useCallback, useEffect } from "react";
import { type BillingPlan, pickPlans } from "@/lib/billing";
import { useSession } from "@/lib/auth-client";
import { useSubscription } from "@/lib/hooks/useSubscription";
import { appToast } from "@/lib/toast";
import { getPaddle, openCheckout } from "@/lib/paddle";
import Loading from "@/components/Loading";
import { ListSkeleton } from "@/components/ui/skeletons";
import { QuotaMeters } from "@/components/billing/QuotaMeters";
import { Subscribed } from "./Subscribed";
import { ChoosePlan } from "./ChoosePlan";
import { History } from "./BillingHistory";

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
