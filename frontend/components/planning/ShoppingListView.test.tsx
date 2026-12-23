import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { clientApi } from "@/lib/api.client";
import ShoppingListView, { groupItems } from "./ShoppingListView";
import type {
  ShoppingListDetail,
  ShoppingListItem,
} from "@/lib/api/shoppingLists";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ refresh: vi.fn(), push: vi.fn() }),
}));
vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
vi.mock("@/lib/toast", () => ({
  appToast: { success: vi.fn(), error: vi.fn() },
  getErrorMessage: (error: unknown, fallback: string) =>
    error instanceof Error ? error.message : fallback,
}));

const item = (overrides: Partial<ShoppingListItem>): ShoppingListItem => ({
  id: "item",
  itemName: "Tomatoes",
  needsReview: false,
  sortOrder: 0,
  isChecked: false,
  haveAtHome: false,
  ...overrides,
});

const list: ShoppingListDetail = {
  id: "list-1",
  slug: "weekly-shop",
  name: "Weekly shop",
  userId: "user",
  totalItems: 2,
  checkedItems: 0,
  needsReviewCount: 1,
  canEdit: true,
  currency: "ETB",
  costCoverage: 0,
  unpricedCount: 0,
  planChangedSince: false,
  budgetFromPlan: false,
  paidTotal: 0,
  overBudget: false,
  atHomeItems: 0,
  createdAt: "2026-10-20T08:00:00Z",
  updatedAt: "2026-10-20T08:00:00Z",
  items: [
    item({ id: "tomatoes", itemName: "Tomatoes", grams: 500 }),
    item({
      id: "salt",
      itemName: "Salt",
      amount: 1,
      unit: "pinch",
      needsReview: true,
      reviewReason: "Not a catalogue food, so it has no price or weight.",
      sortOrder: 1,
    }),
  ],
};

beforeEach(() => {
  vi.clearAllMocks();
});
afterEach(cleanup);

describe("ticking an item", () => {
  it("ticks at once and keeps the tick when the API agrees", async () => {
    let resolve: () => void = () => {};
    vi.mocked(clientApi).mockImplementation(
      () =>
        new Promise<never>((done) => {
          resolve = () => done(undefined as never);
        }),
    );
    render(<ShoppingListView list={list} />);
    const box = screen.getByRole("checkbox", {
      name: /Tomatoes/,
    }) as HTMLInputElement;
    expect(box.checked).toBe(false);
    fireEvent.click(box);
    const ticked = () =>
      screen.getByRole("checkbox", { name: /Tomatoes/ }) as HTMLInputElement;
    expect(ticked().checked).toBe(true);
    // A ticked item moves to the basket at the end of the list.
    expect(screen.getByTestId("basket").textContent).toContain("Tomatoes");
    expect(screen.getByTestId("items-left").textContent).toBe("1 left of 2");
    // The sticky count changes in place and the bar grows by scale, not width.
    const progress = screen.getByRole("progressbar", {
      name: "1 of 2 checked",
    });
    expect(progress.getAttribute("aria-valuenow")).toBe("1");
    expect((progress.firstElementChild as HTMLElement).style.transform).toBe(
      "scaleX(0.5)",
    );
    const [path, options] = vi.mocked(clientApi).mock.calls[0];
    expect(path).toBe("/api/ShoppingLists/items/tomatoes/toggle");
    expect(options).toMatchObject({
      method: "PATCH",
      body: { isChecked: true },
    });
    expect(options?.headers?.["Idempotency-Key"]).toMatch(/[0-9a-f-]{36}/);
    resolve();
    await waitFor(() => expect(ticked().checked).toBe(true));
  });

  it("reverts the tick when the API refuses", async () => {
    vi.mocked(clientApi).mockRejectedValue(new Error("offline"));
    render(<ShoppingListView list={list} />);
    const box = screen.getByRole("checkbox", {
      name: /Salt/,
    }) as HTMLInputElement;
    fireEvent.click(box);
    const salt = () =>
      screen.getByRole("checkbox", { name: /Salt/ }) as HTMLInputElement;
    expect(salt().checked).toBe(true);
    await waitFor(() => expect(salt().checked).toBe(false));
    expect(screen.getByTestId("items-left").textContent).toBe("2 left of 2");
    expect(
      screen.getByRole("progressbar", { name: "0 of 2 checked" }),
    ).toBeTruthy();
  });

  it("shows the amounts and says why a line needs a check", () => {
    render(<ShoppingListView list={list} />);
    expect(screen.getByText("500 g")).toBeTruthy();
    expect(screen.getByText("1 pinch")).toBeTruthy();
    expect(screen.getByTestId("item-note").textContent).toBe(
      "Not a catalogue food, so it has no price or weight.",
    );
  });

  it("puts the API's amount text first, as kilograms or pounds", () => {
    render(
      <ShoppingListView
        list={{
          ...list,
          items: [
            item({
              id: "rice",
              itemName: "Rice",
              grams: 2100,
              amountText: "4.63 lb",
            }),
          ],
        }}
      />,
    );
    expect(screen.getByText("4.63 lb")).toBeTruthy();
  });
});

describe("what is at home and what was paid", () => {
  const budgeted: ShoppingListDetail = {
    ...list,
    mealPlanId: "plan",
    totalCost: 60,
    remainingCost: 60,
    expectedTotal: 60,
    budget: 100,
    budgetCurrency: "ETB",
    budgetFromPlan: true,
    budgetLeft: 40,
    budgetShare: 0.6,
  };

  it("ticks what is at home, which then needs no buying", async () => {
    vi.mocked(clientApi).mockResolvedValue(undefined as never);
    render(<ShoppingListView list={list} />);
    fireEvent.click(
      screen.getByRole("button", { name: "Tick what is at home" }),
    );
    fireEvent.click(screen.getByRole("checkbox", { name: /Tomatoes/ }));
    const [path, options] = vi.mocked(clientApi).mock.calls[0];
    expect(path).toBe("/api/ShoppingLists/items/tomatoes");
    expect(options).toMatchObject({
      method: "PUT",
      body: { haveAtHome: true },
    });
    expect(screen.getByTestId("items-left").textContent).toBe("1 left of 1");
    fireEvent.click(screen.getByRole("button", { name: "Done" }));
    expect(screen.getByTestId("at-home").textContent).toContain("Tomatoes");
    fireEvent.click(
      screen.getByRole("button", { name: "Buy Tomatoes after all" }),
    );
    await waitFor(() =>
      expect(screen.getByTestId("items-left").textContent).toBe("2 left of 2"),
    );
  });

  it("shows the budget and what is left of it", () => {
    render(<ShoppingListView list={budgeted} />);
    expect(screen.getByTestId("list-budget").textContent).toBe(
      "Budget ETB 100.00 from the planETB 40.00 left",
    );
  });

  it("sends what was paid for a ticked item, and refuses an empty price", async () => {
    const paid = {
      ...budgeted,
      items: [{ ...budgeted.items[0], isChecked: true }],
    };
    vi.mocked(clientApi).mockImplementation(
      async (_, options) =>
        (options?.method === "PUT"
          ? { price: 45, currency: "ETB", pricePerKg: 90 }
          : { ...paid, paidTotal: 45 }) as never,
    );
    render(<ShoppingListView list={paid} />);
    fireEvent.click(
      screen.getByRole("button", { name: "Enter what you paid for Tomatoes" }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    expect(screen.getByRole("alert").textContent).toBe("Enter what you paid.");
    expect(clientApi).not.toHaveBeenCalled();
    fireEvent.change(screen.getByLabelText("You paid (ETB)"), {
      target: { value: "45" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() =>
      expect(screen.getByTestId("list-cost").textContent).toContain(
        "PaidETB 45.00",
      ),
    );
    const [path, options] = vi.mocked(clientApi).mock.calls[0];
    expect(path).toBe("/api/ShoppingLists/items/tomatoes/paid");
    expect(options?.body).toEqual({ price: 45 });
  });
});

describe("grouping items", () => {
  it("groups by cooking session when any item has one, else by category", () => {
    const bySession = groupItems([
      item({ id: "a", prepSessionId: "s1", prepSessionTitle: "Sunday batch" }),
      item({ id: "b", category: "Produce" }),
    ]);
    expect(bySession.map((group) => group.title)).toEqual([
      "Sunday batch",
      "Any time",
    ]);
    const byCategory = groupItems([
      item({ id: "a", category: "Produce", sortOrder: 1 }),
      item({ id: "b", sortOrder: 0 }),
    ]);
    expect(byCategory.map((group) => group.title)).toEqual([
      "Other",
      "Produce",
    ]);
  });
});
