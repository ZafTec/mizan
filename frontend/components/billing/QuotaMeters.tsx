"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { getMyAiUsage, type MyAiUsage } from "@/lib/api/ai";
import { ListSkeleton } from "@/components/ui/skeletons";
import { cn } from "@/lib/utils";
import { readQuota } from "./quota";

/**
 * One allowance: its name, used against the limit in words, and one thin bar.
 * The bar is a 3px track with one mark drawn by scaleX from the left, so a
 * new reading changes in place without a layout. A used-up allowance says so
 * in words; the bar's colour only repeats it.
 */
export function QuotaMeter({
  label,
  used,
  limit,
}: {
  label: string;
  used: number;
  limit: number;
}) {
  const reading = readQuota(used, limit);
  return (
    <li className="ledger-row flex-col items-stretch justify-center gap-2">
      <div className="flex items-baseline justify-between gap-3">
        <span className="text-[15px] font-medium">{label}</span>
        <span className="tabular-nums text-right text-sm text-muted-foreground">
          {reading.state && (
            <span className="font-medium text-foreground">
              {reading.state} ·{" "}
            </span>
          )}
          {reading.text}
        </span>
      </div>
      {limit > 0 && (
        <span
          aria-hidden="true"
          className="block h-[3px] overflow-hidden bg-border"
        >
          <span
            className={cn(
              "block h-full origin-left rounded-r-[2px] transition-transform duration-slow ease-out",
              reading.state ? "bg-destructive" : "bg-foreground",
            )}
            style={{ transform: `scaleX(${reading.share})` }}
          />
        </span>
      )}
    </li>
  );
}

/**
 * What the plan allows each day and how much of it today has used: the
 * assistant, meal estimates and meal plan drafts, each its own allowance.
 * Hidden if the usage cannot be read; billing works without it.
 */
export function QuotaMeters() {
  const [usage, setUsage] = useState<MyAiUsage | null | "failed">(null);

  useEffect(() => {
    let cancelled = false;
    getMyAiUsage(1)
      .then((value) => !cancelled && setUsage(value))
      .catch(() => !cancelled && setUsage("failed"));
    return () => {
      cancelled = true;
    };
  }, []);

  if (usage === "failed") return null;

  const resets =
    usage &&
    new Date(usage.today.resetsAt).toLocaleTimeString([], {
      hour: "numeric",
      minute: "2-digit",
    });

  return (
    <section aria-labelledby="allowance-title" data-testid="billing-quotas">
      <header className="log-section-header">
        <h2 id="allowance-title">Today&apos;s allowance</h2>
        {usage && (
          <span className="text-sm text-muted-foreground">
            {usage.today.plan}
          </span>
        )}
      </header>
      {!usage ? (
        <ListSkeleton header={false} count={3} />
      ) : (
        <>
          <ul>
            <QuotaMeter
              label="Assistant requests"
              used={usage.today.requestsUsed}
              limit={usage.today.requestLimit}
            />
            <QuotaMeter
              label="Meals estimated"
              used={usage.estimates.requestsUsed}
              limit={usage.estimates.requestLimit}
            />
            <QuotaMeter
              label="Meal plans drafted"
              used={usage.planning.requestsUsed}
              limit={usage.planning.requestLimit}
            />
          </ul>
          <p className="pt-3 text-[13px] text-muted-foreground">
            Resets at {resets}.{" "}
            <Link
              href="/profile/settings#assistant-usage"
              className="text-link"
            >
              Usage in Settings
            </Link>
          </p>
        </>
      )}
    </section>
  );
}
