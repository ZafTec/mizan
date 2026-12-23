import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import * as Dialog from "@radix-ui/react-dialog";
import { createRef } from "react";
import { ApiError } from "@/lib/api";
import { clientApi } from "@/lib/api.client";
import { readDraft, saveDraft } from "../mealDraft";
import {
  ASSISTANT_PAUSE_MS,
  assistantPaused,
  readsAsSentence,
} from "../assistant";
import MealSheet, { type LoggedMeal } from "./MealSheet";

const { refresh } = vi.hoisted(() => ({ refresh: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
vi.mock("@/lib/hooks/useSubscription", () => ({
  useSubscription: () => ({ isPro: false }),
}));

const yogurt = {
  id: "food-yogurt",
  name: "Greek yogurt",
  servingSize: 150,
  servingUnit: "g",
  caloriesPer100g: 97,
  proteinPer100g: 10,
  carbsPer100g: 4,
  fatPer100g: 5,
};
// The sheet labels the day it logs to as "Today" only on today's date, so the story runs on today.
const today = new Date().toISOString().slice(0, 10);
const day = {
  date: today,
  eaten: { calories: 1240, proteinGrams: 96, carbsGrams: 110, fatGrams: 42 },
  targets: {
    calories: 2200,
    proteinGrams: 160,
    carbsGrams: 250,
    fatGrams: null,
  },
  leftNow: { calories: 960, proteinGrams: 64, carbsGrams: 140, fatGrams: null },
  leftAfterMeal: {
    calories: 814,
    proteinGrams: 49,
    carbsGrams: 134,
    fatGrams: null,
  },
};

type Call = { path: string; body?: unknown; headers?: Record<string, string> };
let calls: Call[];
let textAnswer: () => Promise<unknown>;

/** The API as the sheet sees it: every figure comes from here, the sheet computes none. */
function api(
  path: string,
  options: {
    method?: string;
    body?: unknown;
    headers?: Record<string, string>;
  } = {},
) {
  calls.push({ path, body: options.body, headers: options.headers });
  if (path === "/api/Meals/preview") {
    const lines = (options.body as { lines: { key: string }[] }).lines;
    return Promise.resolve({
      lines: lines.map((line, index) => ({
        key: line.key,
        calories: 146 + index,
        proteinGrams: 15,
        carbsGrams: 6,
        fatGrams: 7.5,
        proteinShare: Math.round(100 / lines.length),
      })),
      calories: lines.length ? 146 * lines.length : 0,
      proteinGrams: 15 * lines.length,
      carbsGrams: 6 * lines.length,
      fatGrams: 7.5 * lines.length,
      complete: true,
      balance: lines.length ? { protein: 34, carbs: 14, fat: 52 } : undefined,
      day,
    });
  }
  if (path.startsWith("/api/Meals/suggestions"))
    return Promise.resolve({
      mealType: "LUNCH",
      quick: [
        {
          kind: "food",
          foodId: "food-yogurt",
          name: "Greek yogurt",
          grams: 150,
          calories: 145.5,
          proteinGrams: 15,
          timesLogged: 3,
        },
      ],
      paired: path.includes("foodIds=food-yogurt")
        ? [
            {
              kind: "food",
              foodId: "food-oats",
              name: "Rolled oats",
              grams: 40,
              calories: 155.6,
              proteinGrams: 6.8,
              timesLogged: 2,
            },
          ]
        : [],
    });
  if (path.startsWith("/api/Foods/search"))
    return Promise.resolve({
      items: path.includes("SearchTerm=greek") ? [yogurt] : [],
    });
  if (path.startsWith("/api/Recipes"))
    return Promise.resolve({ items: [], recipes: [] });
  if (path === "/api/Nutrition/ai/analyze-text") return textAnswer();
  if (path === "/api/Nutrition/log")
    return Promise.resolve({
      id: `row-${calls.length}`,
      groupId: null,
      calories: 145.5,
      proteinGrams: 15,
      carbsGrams: 6,
      fatGrams: 7.5,
      message: "",
      unlockedAchievements: [],
    });
  if (path === "/api/Meals")
    return Promise.resolve({
      id: `custom-${calls.length}`,
      success: true,
      warnings: [],
    });
  return Promise.reject(new Error(`Unexpected ${path}`));
}

function sheet(onLogged = vi.fn()) {
  render(
    <Dialog.Root open>
      <Dialog.Content aria-describedby={undefined}>
        <MealSheet
          userId="me"
          titleRef={createRef()}
          initialDate={today}
          initialMealType="LUNCH"
          timeZone="UTC"
          onLogged={onLogged}
          onBusyChange={() => {}}
        />
      </Dialog.Content>
    </Dialog.Root>,
  );
  return onLogged;
}

beforeEach(() => {
  calls = [];
  window.localStorage.clear();
  window.sessionStorage.clear();
  textAnswer = () =>
    Promise.reject(
      new ApiError(503, "Service Unavailable", {
        errorCode: "ai_provider_misconfigured",
      }),
    );
  vi.mocked(clientApi).mockImplementation(api as typeof clientApi);
});
afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

describe("the logging sheet", () => {
  it("opens on what is left of the day, from the server", async () => {
    sheet();
    expect(
      await screen.findByText(
        "Today: 1,240 of 2,200 kcal · 96 of 160 g protein",
      ),
    ).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Logging Lunch" })).toBeTruthy();
    expect(screen.getByText("Add food to build your meal.")).toBeTruthy();
  });

  it("adds a usual item in one tap, offers what is paired with it, and shows the server's balance", async () => {
    sheet();
    fireEvent.click(
      await screen.findByRole("button", { name: "Add Greek yogurt" }),
    );

    expect(
      (
        (await screen.findByLabelText(
          "Greek yogurt amount in grams",
        )) as HTMLInputElement
      ).value,
    ).toBe("150");
    fireEvent.click(
      await screen.findByRole("button", { name: "Add Rolled oats, 40 g" }),
    );
    expect(
      await screen.findByLabelText("Rolled oats amount in grams"),
    ).toBeTruthy();
    expect(
      await screen.findByRole("img", {
        name: "Energy from protein 34%, carbs 14%, fat 52%",
      }),
    ).toBeTruthy();
    expect(
      screen.getByText("After this meal: 814 kcal left, 49 g protein to go."),
    ).toBeTruthy();
  });

  it("keeps 4 items open on desktop and shrinks past 6 items", async () => {
    saveDraft("me", {
      date: today,
      mealType: "LUNCH",
      selected: [1, 2, 3, 4].map((n) => ({
        key: `k${n}`,
        item: {
          id: `f${n}`,
          kind: "food" as const,
          name: `Food ${n}`,
          detail: "Food",
          servingSize: 100,
          calories: 100,
          protein: 5,
        },
        amount: "100",
      })),
      proposed: [],
      manual: [],
    });
    sheet();
    expect(await screen.findByLabelText("Food 1 amount in grams")).toBeTruthy();
    cleanup();

    saveDraft("me", {
      date: today,
      mealType: "LUNCH",
      selected: [1, 2, 3, 4, 5, 6, 7].map((n) => ({
        key: `k${n}`,
        item: {
          id: `f${n}`,
          kind: "food" as const,
          name: `Food ${n}`,
          detail: "Food",
          servingSize: 100,
          calories: 100,
          protein: 5,
        },
        amount: "100",
      })),
      proposed: [],
      manual: [],
    });
    sheet();
    const summary = await screen.findByRole("button", {
      name: /7 items · 1,022 kcal · 105 g protein/,
    });
    expect(screen.queryByLabelText("Food 1 amount in grams")).toBeNull();
    fireEvent.click(summary);
    expect(screen.getByLabelText("Food 1 amount in grams")).toBeTruthy();
  });

  it("searches the same words when the assistant is down, and stays on search", async () => {
    sheet();
    const box = screen.getByRole("combobox", { name: /Add food/ });
    fireEvent.change(box, { target: { value: "greek yogurt and two eggs" } });
    fireEvent.keyDown(box, { key: "Enter" });

    expect(
      await screen.findByText(
        "The assistant is not answering right now. These are search results instead.",
      ),
    ).toBeTruthy();
    expect(assistantPaused()).toBe(true);
    expect((box as HTMLInputElement).value).toBe("greek yogurt and two eggs");
    // While it is paused the box offers no assistant row, only matches.
    await waitFor(() =>
      expect(
        screen.queryByRole("option", { name: /Ask the assistant/ }),
      ).toBeNull(),
    );
    expect(
      screen.getByRole("button", { name: "Try the assistant again" }),
    ).toBeTruthy();
  });

  it("stops waiting for an assistant that does not answer", async () => {
    textAnswer = () => new Promise(() => {});
    sheet();
    const box = screen.getByRole("combobox", { name: /Add food/ });
    fireEvent.change(box, { target: { value: "two eggs and toast" } });
    fireEvent.keyDown(box, { key: "Enter" });
    expect(await screen.findByText("Reading your description…")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Stop" }));
    expect(
      await screen.findByText("Stopped. Search results are below."),
    ).toBeTruthy();
    expect((box as HTMLInputElement).disabled).toBe(false);
  });

  it("puts the assistant's proposal in the meal for the person to check", async () => {
    textAnswer = () =>
      Promise.resolve({
        foods: [
          {
            name: "Scrambled eggs",
            portionGrams: 120,
            per100g: {
              calories: 150,
              proteinGrams: 10,
              carbsGrams: 2,
              fatGrams: 11,
            },
          },
        ],
        totalCalories: 180,
        confidence: 0.8,
      });
    sheet();
    const box = screen.getByRole("combobox", { name: /Add food/ });
    fireEvent.change(box, { target: { value: "two scrambled eggs" } });
    fireEvent.keyDown(box, { key: "Enter" });
    expect(
      (
        (await screen.findByLabelText(
          "Scrambled eggs amount in grams",
        )) as HTMLInputElement
      ).value,
    ).toBe("120");
    expect(
      screen.getByText(/Estimated from your description at 80% confidence/),
    ).toBeTruthy();
    expect((box as HTMLInputElement).value).toBe("");
  });

  it("logs every item, names what it logged for Undo, and clears the draft", async () => {
    const onLogged = sheet();
    fireEvent.click(
      await screen.findByRole("button", { name: "Add Greek yogurt" }),
    );
    await screen.findByLabelText("Greek yogurt amount in grams");
    expect(readDraft("me")?.selected).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Log meal" }));

    await waitFor(() => expect(onLogged).toHaveBeenCalled());
    const meal = onLogged.mock.calls[0][0] as LoggedMeal;
    expect(meal.mealType).toBe("LUNCH");
    expect(meal.refs).toEqual([
      expect.objectContaining({
        name: "Greek yogurt",
        amountGrams: 150,
        date: today,
        mealType: "LUNCH",
      }),
    ]);
    expect(
      calls.find((call) => call.path === "/api/Nutrition/log")?.body,
    ).toEqual(
      expect.objectContaining({
        foodId: "food-yogurt",
        amountGrams: 150,
        entryDate: today,
        mealType: "LUNCH",
      }),
    );
    expect(readDraft("me")).toBeNull();
  });
});

describe("the sheet as a page (the Telegram Mini App, #308)", () => {
  function page(onLogged = vi.fn()) {
    render(
      <MealSheet
        standalone
        userId="me"
        initialDate={today}
        initialMealType="LUNCH"
        timeZone="UTC"
        onLogged={onLogged}
        onBusyChange={() => {}}
      />,
    );
    return onLogged;
  }

  it("needs no dialog around it and names the meal in a heading", async () => {
    page();
    expect(
      await screen.findByRole("heading", { name: "Logging Lunch" }),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Log meal" })).toBeTruthy();
  });

  it("keeps only what did not save after a partial failure, so a retry logs nothing twice", async () => {
    let failOats = true;
    vi.mocked(clientApi).mockImplementation(((path: string, options = {}) => {
      const body = (options as { body?: { foodId?: string } }).body;
      if (
        path === "/api/Nutrition/log" &&
        body?.foodId === "food-oats" &&
        failOats
      ) {
        calls.push({ path, body });
        return Promise.reject(new Error("Connection lost. Try again."));
      }
      return api(path, options as never);
    }) as typeof clientApi);
    const onLogged = page();
    fireEvent.click(
      await screen.findByRole("button", { name: "Add Greek yogurt" }),
    );
    fireEvent.click(
      await screen.findByRole("button", { name: "Add Rolled oats, 40 g" }),
    );
    await screen.findByLabelText("Rolled oats amount in grams");

    fireEvent.click(screen.getByRole("button", { name: "Log meal" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "1 item was saved",
    );
    expect(screen.queryByLabelText("Greek yogurt amount in grams")).toBeNull();
    expect(screen.getByLabelText("Rolled oats amount in grams")).toBeTruthy();

    failOats = false;
    fireEvent.click(screen.getByRole("button", { name: "Log meal" }));
    await waitFor(() => expect(onLogged).toHaveBeenCalledOnce());
    const yogurtWrites = calls.filter(
      (call) =>
        call.path === "/api/Nutrition/log" &&
        (call.body as { foodId?: string })?.foodId === "food-yogurt",
    );
    expect(yogurtWrites).toHaveLength(1);
  });
});

describe("what goes to the assistant", () => {
  it.each([
    ["greek yogurt", false],
    ["chicken breast fillet", false],
    ["two eggs and toast", true],
    ["150 g rice", true],
    ["eggs, toast", true],
    ["a bowl of shiro with injera", true],
  ])("%s goes to the assistant: %s", (text, expected) => {
    expect(readsAsSentence(text)).toBe(expected);
  });

  it("pauses for a few minutes after an outage", () => {
    window.sessionStorage.setItem(
      "mizan:assistant-paused-until",
      String(Date.now() + ASSISTANT_PAUSE_MS),
    );
    expect(assistantPaused()).toBe(true);
    expect(assistantPaused(Date.now() + ASSISTANT_PAUSE_MS + 1)).toBe(false);
  });
});

describe("the draft", () => {
  it("is dropped when it is two days old or empty", () => {
    saveDraft("me", {
      date: "2026-12-16",
      mealType: "LUNCH",
      selected: [],
      proposed: [],
      manual: [],
    });
    expect(readDraft("me")).toBeNull();
    window.localStorage.setItem(
      "mizan:meal-draft:v1:me",
      JSON.stringify({
        date: "2026-12-14",
        mealType: "LUNCH",
        selected: [{ key: "a" }],
        proposed: [],
        manual: [],
        updatedAt: Date.now() - 49 * 3600_000,
      }),
    );
    expect(readDraft("me")).toBeNull();
  });
});
