import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { clientApi } from "@/lib/api.client";
import type {
  BudgetCheck,
  MealPlanDetail,
  PlanBudget,
} from "@/lib/api/mealPlans";
import PlanBasics from "./PlanBasics";
import { BudgetBar, CheaperSwaps } from "./PlanMoney";

const undo = vi.fn();
vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
vi.mock("@/lib/toast", () => ({
  appToast: {
    success: vi.fn(),
    error: vi.fn(),
    undoable: (_: string, back: () => void) => undo.mockImplementation(back),
  },
  getErrorMessage: (_: unknown, fallback: string) => fallback,
}));

const targets = {
  macroMode: "None",
  calories: { value: null, source: null },
  protein: { value: null, source: null },
  maxCarbs: { value: null, source: null },
  fat: { value: null, source: null },
  goalMissing: false,
};
const entry = {
  id: "e1",
  dayIndex: 0,
  slot: "DINNER",
  kind: "Food",
  foodId: "salmon",
  foodName: "Salmon",
  grams: 200,
  sortOrder: 0,
  logged: false,
};
const plan = (budget?: Partial<PlanBudget>): MealPlanDetail =>
  ({
    id: "p1",
    slug: "week",
    canEdit: true,
    currency: "ETB",
    costCoverage: 0.8,
    totalCost: 900,
    entryCount: 1,
    days: [{ slots: [{ slot: "DINNER", entries: [entry] }] }],
    budget: budget && {
      amount: 1000,
      currency: "ETB",
      spent: 900,
      left: 100,
      share: 0.9,
      over: false,
      otherCurrency: false,
      unpricedItems: 0,
      ...budget,
    },
  }) as unknown as MealPlanDetail;

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

describe("the budget bar", () => {
  it.each([
    [
      "what is left",
      plan({}),
      "ETB 900.00 of ETB 1,000.00ETB 100.00 left80% priced",
    ],
    [
      "how much it is over",
      plan({ spent: 1100, left: -100, share: 1.1, over: true }),
      "ETB 1,100.00 of ETB 1,000.00ETB 100.00 over80% priced",
    ],
    [
      "that another currency is not compared",
      plan({ otherCurrency: true, spent: null, currency: "USD" }),
      "Budget USD 1,000.00. Prices here are in ETB, so they are not compared.",
    ],
    [
      "what is not counted",
      plan({ unpricedItems: 2 }),
      "ETB 900.00 of ETB 1,000.00ETB 100.00 left80% priced · 2 items without a price are not counted",
    ],
  ])("says %s", (_, value, text) => {
    render(<BudgetBar plan={value} />);
    expect(screen.getByTestId("budget-bar").textContent).toBe(text);
  });

  it("marks the budget with a tick once it is passed, and names the size of the overrun", () => {
    const { rerender } = render(<BudgetBar plan={plan({})} />);
    expect(screen.queryByTestId("budget-tick")).toBeNull();
    rerender(
      <BudgetBar
        plan={plan({ spent: 1250, left: -250, share: 1.25, over: true })}
      />,
    );
    // The track is what is spent, so the budget sits at 1 / 1.25 of it.
    expect(screen.getByTestId("budget-tick").style.left).toBe("80%");
    expect(screen.getByRole("meter").getAttribute("aria-valuetext")).toBe(
      "125% of the budget",
    );
  });

  it("shows the cost alone while editing a plan with no budget", () => {
    render(<BudgetBar plan={plan()} sticky />);
    expect(screen.getByTestId("budget-bar").textContent).toBe(
      "ETB 900.00 for this plan so far",
    );
  });
});

describe("cheaper swaps", () => {
  const swaps = {
    planId: "p1",
    currency: "ETB",
    overBy: 100,
    swaps: [
      {
        entryId: "e1",
        dayIndex: 0,
        slot: "DINNER",
        fromName: "Salmon",
        toName: "Tuna",
        saving: 120,
        entry: {
          dayIndex: 0,
          slot: "DINNER",
          kind: "Food",
          foodId: "tuna",
          grams: 200,
        },
      },
    ],
  };

  it("are found at once when over budget, and one can be undone", async () => {
    vi.mocked(clientApi).mockResolvedValue(swaps as never);
    const changed = vi.fn();
    render(
      <CheaperSwaps
        plan={plan({ over: true, left: -100 })}
        onChanged={changed}
      />,
    );
    const button = await screen.findByRole("button", {
      name: "Swap Salmon for Tuna",
    });
    expect(screen.getByText("saves ETB 120.00")).toBeTruthy();
    fireEvent.click(button);
    await waitFor(() => expect(changed).toHaveBeenCalledTimes(1));
    const puts = () =>
      vi
        .mocked(clientApi)
        .mock.calls.filter(([, options]) => options?.method === "PUT")
        .map(([path, options]) => [
          path,
          (options?.body as { foodId: string }).foodId,
        ]);
    expect(puts()).toEqual([["/api/MealPlans/p1/entries/e1", "tuna"]]);

    undo();
    await waitFor(() => expect(changed).toHaveBeenCalledTimes(2));
    expect(puts().at(-1)).toEqual(["/api/MealPlans/p1/entries/e1", "salmon"]);
  });

  it("wait to be asked for when the plan is inside its budget", async () => {
    vi.mocked(clientApi).mockResolvedValue({
      ...swaps,
      overBy: null,
      swaps: [],
    } as never);
    render(<CheaperSwaps plan={plan({})} onChanged={vi.fn()} />);
    expect(clientApi).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Find cheaper swaps" }));
    expect(await screen.findByText(/No priced food/)).toBeTruthy();
  });
});

describe("the plan basics", () => {
  const values = {
    startDate: "2026-10-20",
    durationDays: "7",
    people: "2",
    weeklyBudget: "",
    dailyBudget: "",
  };
  const check: BudgetCheck = {
    level: "short",
    message: "ETB 500.00 a week is not enough.",
    weeklyBudget: 500,
    currency: "ETB",
    people: 2,
    pricedItems: 40,
    targets,
  };

  it("ask the API whether the budget is enough, with what is typed on the form", async () => {
    vi.mocked(clientApi).mockResolvedValue(check as never);
    render(
      <PlanBasics
        values={{ ...values, weeklyBudget: "500" }}
        errors={{}}
        onChange={vi.fn()}
        targets={{ macroMode: "Custom", targetProtein: "150" }}
      />,
    );
    await waitFor(() =>
      expect(screen.getByTestId("budget-check").textContent).toBe(
        check.message,
      ),
    );
    expect(vi.mocked(clientApi).mock.calls[0][0]).toBe(
      "/api/MealPlans/budget-check?WeeklyBudget=500&People=2&MacroMode=Custom&TargetProtein=150",
    );
    expect(
      screen.getByLabelText("Weekly budget (optional)").parentElement
        ?.textContent,
    ).toBe("ETB");
  });

  it("use a template's budget until the person plans without one", async () => {
    vi.mocked(clientApi).mockResolvedValue({
      ...check,
      level: "enough",
      weeklyBudget: 1400,
    } as never);
    const onDecline = vi.fn();
    render(
      <PlanBasics
        values={values}
        errors={{}}
        onChange={vi.fn()}
        fixedDays={7}
        template={{ templateId: "t1", declined: false, onDecline }}
      />,
    );
    expect(
      await screen.findByText(/The template's budget is used/),
    ).toBeTruthy();
    expect(vi.mocked(clientApi).mock.calls[0][0]).toBe(
      "/api/MealPlans/budget-check?PlanId=t1&People=2",
    );
    fireEvent.click(
      screen.getByRole("button", { name: "Plan without a budget" }),
    );
    expect(onDecline).toHaveBeenCalledWith(true);
  });

  it("never stand in the way when the check fails, and check nothing for a client", async () => {
    vi.mocked(clientApi).mockRejectedValue(new Error("down"));
    const { rerender } = render(
      <PlanBasics values={values} errors={{}} onChange={vi.fn()} />,
    );
    await waitFor(() => expect(clientApi).toHaveBeenCalledTimes(1));
    expect(screen.getByTestId("budget-check").textContent).toBe("");
    rerender(
      <PlanBasics
        values={{ ...values, people: "3" }}
        errors={{}}
        onChange={vi.fn()}
        unchecked="In Sam's currency."
      />,
    );
    expect(screen.getByText("In Sam's currency.")).toBeTruthy();
    await new Promise((done) => setTimeout(done, 400));
    expect(clientApi).toHaveBeenCalledTimes(1);
  });
});
