"use client";

import type { MealPlanDetail } from "@/lib/api/mealPlans";
import {
  NO_PRICES,
  weekLabel,
  formatMoney,
  formatCoverage,
  confidenceLabel,
} from "@/lib/prices/format";

/**
 * The week's cost, how much of the plan has a price and
 * how sure that price is. Every number is the API's. A plan shorter than a
 * week leads with what its days cost, because its week is only projected
 * (#193). A plan with no priced item says so (#138).
 */
export function PlanCost({ plan }: { plan: MealPlanDetail }) {
  if (plan.weeklyCost == null)
    return plan.entryCount > 0 ? (
      <p
        className="text-sm text-muted-foreground"
        data-testid="plan-without-prices"
      >
        {NO_PRICES}
      </p>
    ) : null;
  const projected = plan.weeklyCostIsProjected && plan.totalCost != null;
  return (
    <section aria-label="Plan cost" className="facts-strip">
      <div data-testid="plan-weekly-cost">
        <p className="text-sm text-muted-foreground">
          {projected
            ? `Cost for ${plan.durationDays} ${plan.durationDays === 1 ? "day" : "days"}`
            : weekLabel(false)}
        </p>
        <p className="tabular-nums nutrition-value text-xl! break-words sm:text-2xl!">
          {formatMoney(
            projected ? plan.totalCost! : plan.weeklyCost,
            plan.currency,
          )}
        </p>
        {projected && (
          <p className="tabular-nums mt-1 text-sm text-muted-foreground">
            {weekLabel(true)}: {formatMoney(plan.weeklyCost, plan.currency)}
          </p>
        )}
        {plan.totalCostToBuy != null &&
          plan.totalCost != null &&
          plan.totalCostToBuy !== plan.totalCost && (
            <p className="tabular-nums mt-1 text-sm text-muted-foreground">
              {formatMoney(plan.totalCostToBuy, plan.currency)} for the whole
              plan in whole packs
            </p>
          )}
      </div>
      <div data-testid="plan-cost-coverage">
        <p className="text-sm text-muted-foreground">Priced</p>
        <p className="tabular-nums nutrition-value">
          {formatCoverage(plan.costCoverage)}
        </p>
        {plan.costConfidence && (
          <p className="mt-1 text-sm text-muted-foreground">
            {confidenceLabel(plan.costConfidence)}
          </p>
        )}
      </div>
      <div>
        <p className="text-sm text-muted-foreground">Without a price</p>
        <p className="tabular-nums nutrition-value">
          {plan.unpricedItems.length}
        </p>
      </div>
    </section>
  );
}
