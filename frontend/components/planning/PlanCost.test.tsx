import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import type { MealPlanDetail } from "@/lib/api/mealPlans";
import { NO_PRICES } from "@/lib/prices/format";
import { PlanCost } from "./PlanDetail";

const plan = (change: Partial<MealPlanDetail>) =>
  ({
    currency: "ETB",
    durationDays: 7,
    entryCount: 3,
    totalCost: 700,
    weeklyCost: 700,
    weeklyCostIsProjected: false,
    costCoverage: 1,
    costConfidence: "Observed",
    unpricedItems: [],
    ...change,
  }) as MealPlanDetail;

describe("what a plan costs", () => {
  afterEach(cleanup);

  it("is the week's cost for a whole week", () => {
    render(<PlanCost plan={plan({})} />);
    const cost = screen.getByTestId("plan-weekly-cost").textContent;
    expect(cost).toContain("Cost a week");
    expect(cost).toContain("ETB 700.00");
    expect(cost).not.toContain("At this rate");
  });

  it("is its days' cost for a shorter plan, with the week as a projection", () => {
    render(
      <PlanCost
        plan={plan({
          durationDays: 2,
          totalCost: 76,
          weeklyCost: 266,
          weeklyCostIsProjected: true,
        })}
      />,
    );
    const cost = screen.getByTestId("plan-weekly-cost").textContent;
    expect(cost).toContain("Cost for 2 daysETB 76.00");
    expect(cost).toContain("At this rate, a week: ETB 266.00");
  });

  it("says that nothing has a price, and says nothing for an empty plan", () => {
    const { rerender, container } = render(
      <PlanCost plan={plan({ weeklyCost: null, totalCost: null })} />,
    );
    expect(screen.getByText(NO_PRICES)).toBeTruthy();
    rerender(
      <PlanCost
        plan={plan({ weeklyCost: null, totalCost: null, entryCount: 0 })}
      />,
    );
    expect(container.textContent).toBe("");
  });
});
