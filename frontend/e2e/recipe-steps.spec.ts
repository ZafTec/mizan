import { expect, test, type BrowserContext } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const recipe = "/recipes/espinacas-con-garbanzos";

async function signIn(context: BrowserContext, data: object = {}) {
  await context.request.post(`${apiURL}/__fixture/session`, { data });
}

async function lastWrite(context: BrowserContext) {
  const state = (await (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json()) as {
    writes: { path: string; body: Record<string, unknown> }[];
    unhandled: unknown[];
  };
  expect(state.unhandled).toEqual([]);
  return state.writes.at(-1);
}

// #360: numbered steps under their parts, each with the amounts it needs.
test("a recipe shows its steps by part, with the amounts of each", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto(recipe);
  const section = page.getByRole("region", { name: "Instructions" });

  const sauce = section.getByRole("list", { name: "Sauce" });
  await expect(sauce).toContainText("Fry the garlic in the olive oil");
  await expect(
    sauce.getByRole("list", { name: "Amounts for this step" }).first(),
  ).toHaveText(/3 cloves garlic\s*50 ml olive oil/);
  // The numbers go on through the parts.
  await expect(section.getByRole("list", { name: "To finish" })).toHaveText(
    /^4Add the chickpeas.*500 g chickpeasEstimated, not in the source$/,
  );
  await expect(
    section.getByText("Keeps for 3 days in the fridge."),
  ).toBeVisible();
});

test("a recipe with no steps asks its owner for them, and says nothing to a reader", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/recipes/44444444-4444-4444-8444-444444444444");
  await expect(
    page.getByRole("button", { name: "Write the steps" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: /^Cook/ })).toHaveCount(0);

  await signIn(context, { recipe: { steps: [], notes: [], isOwner: false } });
  await page.goto(recipe);
  await expect(
    page.getByRole("heading", { name: "Ingredients" }),
  ).toBeVisible();
  await expect(page.getByRole("heading", { name: "Instructions" })).toHaveCount(
    0,
  );
  // The cooking view has nothing to show, so its address leads back here.
  await page.goto(`${recipe}/cook`);
  await expect(page).toHaveURL(new RegExp(`${recipe}$`));
});

// #361: the owner fixes, splits, moves, adds and removes steps where they read them.
test("the owner edits the steps in place", async ({ context, page }) => {
  await signIn(context);
  await page.goto(recipe);
  await page.getByRole("button", { name: "Edit steps" }).click();
  const form = page.getByRole("form", { name: "Instructions" });

  // Enter splits a step where the caret stands, and the caret follows.
  const first = form.getByLabel("Step 1", { exact: true });
  await first.fill("Wilt the spinach.");
  await first.press("End");
  await first.press("Enter");
  await page.keyboard.type("Drain it.");
  await expect(form.getByLabel("Step 2", { exact: true })).toHaveValue(
    "Drain it.",
  );

  // Backspace in an empty step removes it.
  await page.keyboard.press("Enter");
  await expect(form.getByLabel("Step 3", { exact: true })).toBeFocused();
  await page.keyboard.press("Backspace");
  await expect(form.getByLabel("Step 2", { exact: true })).toBeFocused();

  // A move keeps the focus on its button, and says what happened.
  const up = form.getByRole("button", { name: "Move step 2 up" });
  await up.click();
  await expect(form.getByLabel("Step 1", { exact: true })).toHaveValue(
    "Drain it.",
  );
  await expect(form.getByText("Step 2 is now Step 1")).toBeAttached();
  await expect(
    form.getByRole("button", { name: "Move step 1 up" }),
  ).toBeFocused();
  await form.getByRole("button", { name: "Move step 1 down" }).click();
  await expect(form.getByLabel("Step 2", { exact: true })).toHaveValue(
    "Drain it.",
  );

  await form.getByRole("button", { name: "Remove step 4" }).click();
  await form.getByLabel("Marked as an estimate").uncheck();
  await form.getByRole("button", { name: /Add a part/ }).click();
  await page.keyboard.type("To serve");
  await page.keyboard.press("Enter");
  await page.keyboard.type("Eat with bread.");
  await form.getByLabel("Notes (optional)").fill("Keeps for 2 days.");
  await form.getByRole("button", { name: "Save steps" }).click();
  await expect(page.getByText("Steps saved")).toBeVisible();

  const step = (text: string, section: string | null = null) => ({
    text,
    section,
    estimated: false,
  });
  expect(await lastWrite(context)).toEqual({
    path: "/api/Recipes/55555555-5555-4555-8555-555555555555/steps",
    body: {
      steps: [
        step("Wilt the spinach."),
        step("Drain it."),
        step("Fry the garlic in the olive oil for 2 minutes.", "Sauce"),
        step(
          "Add the chickpeas and the spinach, and simmer for 10 to 12 minutes.",
          "To finish",
        ),
        step("Eat with bread.", "To serve"),
      ],
      notes: ["Keeps for 2 days."],
    },
  });
  await expect(page.getByRole("list", { name: "To serve" })).toContainText(
    "Eat with bread.",
  );
});

// #362: one step at a time, with timers that outlive the step and a reload.
test("a person cooks step by step with a timer", async ({ context, page }) => {
  await signIn(context);
  await page.clock.install({ time: new Date("2026-12-25T10:00:00Z") });
  await page.goto(recipe);
  await page.getByRole("link", { name: "Cook step by step" }).click();
  await expect(page).toHaveURL(new RegExp(`${recipe}/cook$`));
  await expect(
    page.getByRole("heading", { name: "Step 1 of 4" }),
  ).toBeVisible();
  await expect(page.getByRole("button", { name: "Back" })).toBeDisabled();

  await page.getByRole("button", { name: "Next", exact: true }).click();
  await expect(
    page.getByRole("heading", { name: "Step 2 of 4 · Sauce" }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Start a 2 min timer" }).click();
  await page.keyboard.press("ArrowRight");
  await expect(
    page.getByRole("heading", { name: "Step 3 of 4 · Sauce" }),
  ).toBeVisible();
  await page.clock.runFor(30_000);
  const timers = page.getByRole("list", { name: "Timers" });
  await expect(timers).toContainText("1:30");

  // The place and the timer are still here after a reload.
  await page.reload();
  await expect(
    page.getByRole("heading", { name: "Step 3 of 4 · Sauce" }),
  ).toBeVisible();
  await page.clock.runFor(91_000);
  await expect(timers.getByRole("alert")).toHaveText("Time is up");
  await page
    .getByRole("button", { name: "Add a minute to the step 2 timer" })
    .click();
  await expect(timers).toContainText("1:00");
  await page.getByRole("button", { name: "Stop the step 2 timer" }).click();
  await expect(timers).toHaveCount(0);

  await page.getByRole("button", { name: "Ingredients" }).click();
  await expect(page.getByRole("dialog", { name: "Ingredients" })).toContainText(
    "3 cloves garlic",
  );
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);
  await expect(page).toHaveURL(/\/cook$/);

  await page.getByRole("button", { name: "Next", exact: true }).click();
  await page.getByRole("button", { name: "Finish" }).click();
  await expect(page.getByText("Keeps for 3 days in the fridge.")).toBeVisible();
  await page
    .getByRole("link", { name: "Back to the recipe", exact: true })
    .click();
  await expect(page).toHaveURL(new RegExp(`${recipe}$`));
});

test("the cooking view fits a phone and answers a swipe", async ({
  browser,
}) => {
  const context = await browser.newContext({
    viewport: { width: 360, height: 640 },
    hasTouch: true,
    isMobile: true,
  });
  await signIn(context);
  const page = await context.newPage();
  await page.goto(`${recipe}/cook`);
  const heading = page.getByRole("heading", { level: 2 });
  await expect(heading).toHaveText("Step 1 of 4");
  await expect(
    page.getByRole("button", { name: "Next", exact: true }),
  ).toBeInViewport({
    ratio: 1,
  });
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);

  const swipe = async (from: number, to: number) => {
    const main = page.getByRole("main");
    const at = (x: number) => [{ identifier: 1, clientX: x, clientY: 300 }];
    await main.dispatchEvent("touchstart", {
      touches: at(from),
      changedTouches: at(from),
      targetTouches: at(from),
    });
    await main.dispatchEvent("touchend", { changedTouches: at(to) });
  };
  await swipe(300, 80);
  await expect(heading).toHaveText("Step 2 of 4 · Sauce");
  await swipe(80, 300);
  await expect(heading).toHaveText("Step 1 of 4");
  await context.close();
});
