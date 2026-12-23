import { expect, test, type BrowserContext, type Page } from "@playwright/test";
import { choose } from "./select";
import type { components } from "../types/api.generated";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
async function signIn(
  context: BrowserContext,
  options: {
    userId?: string;
    empty?: boolean;
    unread?: number;
    failures?: string[];
    writeFailures?: Record<string, number>;
    household?: {
      otherMembers?: number;
      lists?: number;
      plans?: number;
      staleOnce?: boolean;
    };
    recipeGroup?: boolean;
  } = {},
) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: options,
  });
  expect(result.ok()).toBeTruthy();
  return (await result.json()) as { today: string };
}
async function noOverflow(page: Page) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
}
async function fixtureState(context: BrowserContext) {
  return (await context.request.get(`${apiURL}/__fixture/state`)).json();
}

test("signed-out spine pages require sign-in", async ({ page }) => {
  await page.goto("/today");
  await expect(page).toHaveURL(/\/login/);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
});

test("More keeps secondary features accessible", async ({ context, page }) => {
  await signIn(context);
  await page.goto("/more");
  await expect(
    page.getByRole("heading", { name: "More", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("link", { name: /Recipes/ }).first(),
  ).toBeVisible();
  await expect(
    page.getByRole("link", { name: /Profile & Settings/ }).first(),
  ).toBeVisible();
  await page
    .getByRole("searchbox", { name: "Search features" })
    .fill("billing");
  await expect(
    page.getByRole("link", { name: /Billing/ }).first(),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: /Recipes/ })).toHaveCount(0);
  await page
    .getByRole("searchbox", { name: "Search features" })
    .fill("nonexistent feature");
  await expect(
    page.getByRole("heading", { name: "No matching features" }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Clear search", exact: true })
    .last()
    .click();
  await expect(
    page.getByRole("link", { name: /Recipes/ }).first(),
  ).toBeVisible();
  await noOverflow(page);
});

test("Today presents all three logs and the four spine destinations", async ({
  context,
  page,
}, testInfo) => {
  await signIn(context);
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await page.goto("/today");
  for (const name of ["Today", "Meals", "Training", "Measurements"])
    await expect(
      page.getByRole("heading", { name, exact: true }),
    ).toBeVisible();
  const meals = page.getByRole("region", { name: "Meals" });
  await expect(meals.getByText("Greek yogurt", { exact: true })).toBeVisible();
  await expect(page.getByText("Upper body", { exact: true })).toBeVisible();
  await expect(
    page.getByRole("meter", { name: "Calories", exact: true }),
  ).toHaveAttribute("aria-valuenow", "389");
  for (const route of ["today", "history", "progress", "more"])
    await expect(
      page.locator(`nav a[href='/${route}']:visible`).first(),
    ).toBeVisible();
  await expect(page.getByRole("link", { name: /notifications/i })).toHaveCount(
    0,
  );
  await noOverflow(page);
  expect(errors).toEqual([]);
  expect((await fixtureState(context)).unhandled).toEqual([]);
  await page.screenshot({
    path: testInfo.outputPath("today-desktop.png"),
    fullPage: true,
  });
});

test("Today shows each meal's total and a logged recipe's total as the API sends them", async ({
  context,
  page,
}) => {
  const { today } = await signIn(context, { recipeGroup: true });
  await page.goto("/today");
  const diary = (await (
    await context.request.get(`${apiURL}/api/Meals?date=${today}`)
  ).json()) as components["schemas"]["FoodDiaryResult"];
  const kcal = (value: number) => `${Math.round(value).toLocaleString()} kcal`;
  const meals = page.getByRole("region", { name: "Meals" });
  for (const meal of diary.meals)
    await expect(
      meals
        .getByRole("group", {
          name: meal.mealType.charAt(0) + meal.mealType.slice(1).toLowerCase(),
          exact: true,
        })
        .getByTestId("meal-calories"),
    ).toHaveText(kcal(meal.totals.calories));
  expect(diary.groups).toHaveLength(1);
  await expect(meals.getByTestId("recipe-group-calories")).toHaveText(
    kcal(diary.groups[0].totals.calories),
  );
  expect((await fixtureState(context)).unhandled).toEqual([]);
});

test("History opens a dated log and logging preserves that date", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/history");
  await expect(
    page.getByRole("heading", { name: "History", exact: true }),
  ).toBeVisible();
  await page
    .getByRole("link", { name: /View log for/ })
    .nth(1)
    .click();
  await expect(page).toHaveURL(/\/today\?date=/);
  const selectedDate = new URL(page.url()).searchParams.get("date");
  expect(selectedDate).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  await expect(
    page.getByText("Chicken and rice", { exact: true }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Add measurement", exact: true })
    .click();
  const dialog = page.getByRole("dialog", { name: "Log a measurement" });
  await expect(dialog.getByLabel("Date", { exact: true })).toHaveValue(
    selectedDate!,
  );
  await dialog.getByLabel("Weight (kg)").fill("73.8");
  await dialog
    .getByRole("button", { name: "Log measurement", exact: true })
    .click();
  await expect(dialog).not.toBeVisible();
  await expect(page).toHaveURL(new RegExp(`/today\\?date=${selectedDate}`));
  await expect(page.getByText("73.8", { exact: false }).first()).toBeVisible();
  expect((await fixtureState(context)).writes.at(-1)).toMatchObject({
    path: "/api/BodyMeasurements",
    body: { date: selectedDate, weightKg: 73.8 },
  });
});

test("a meal can be composed and saved over the current page", async ({
  context,
  page,
}) => {
  const { today } = await signIn(context);
  await page.goto("/today");
  await page.getByRole("button", { name: "Add meal", exact: true }).click();
  const dialog = page.getByRole("dialog", { name: /^Logging / });
  // What is left of the day is the API's, in the header.
  await expect(dialog.getByTestId("sheet-day")).toContainText("of 2,200 kcal");
  await dialog.getByRole("button", { name: "Change", exact: true }).click();
  await choose(dialog.getByLabel("Meal", { exact: true }), "Lunch");
  await expect(
    dialog.getByRole("heading", { name: "Logging Lunch" }),
  ).toBeVisible();
  const box = dialog.getByRole("combobox", { name: /Add food/ });
  await box.fill("Greek");
  await dialog.getByRole("option", { name: /^Greek yogurt/ }).click();
  await dialog.getByLabel("Greek yogurt amount in grams").fill("150");
  await box.fill("Yogurt and oats");
  await dialog.getByRole("option", { name: /^Yogurt and oats/ }).click();
  // The running total is what the API's preview says the meal comes to.
  const previewed = page.waitForResponse(
    (response) =>
      response.url().endsWith("/api/Meals/preview") &&
      response.request().postData()?.includes('"servings":0.5') === true,
  );
  await dialog.getByLabel("Yogurt and oats amount in servings").fill("0.5");
  const served = (await (
    await previewed
  ).json()) as components["schemas"]["MealPreviewResult"];
  await expect(dialog.getByTestId("meal-form-total")).toHaveText(
    `${Math.round(served.calories)} kcal`,
  );
  await expect(
    dialog.getByRole("img", { name: /^Energy from protein/ }),
  ).toBeVisible();
  await dialog.getByRole("button", { name: "Log meal", exact: true }).click();
  await expect(dialog).not.toBeVisible();
  await expect(page.getByTestId("logged-toast")).toContainText(
    "Logged Lunch, 2 items",
  );
  await expect(page).toHaveURL(/\/today$/);
  // The diary's lunch, not the planned lunch above it, which has the same heading.
  await expect(
    page
      .getByRole("region", { name: "Meals" })
      .getByRole("heading", { name: "Lunch", exact: true }),
  ).toBeVisible();
  await page.reload();
  await expect(
    page
      .getByRole("region", { name: "Meals" })
      .getByText("Yogurt and oats", { exact: true }),
  ).toBeVisible();
  const state = await fixtureState(context);
  expect(state.writes).toHaveLength(2);
  // The grams typed go to the API as they are; the server turns them into servings.
  expect(state.writes[0]).toMatchObject({
    path: "/api/Nutrition/log",
    body: { amountGrams: 150, mealType: "LUNCH", entryDate: today },
  });
  expect(state.writes[0].body).not.toHaveProperty("servings");
  expect(state.writes[1]).toMatchObject({
    path: "/api/Nutrition/log",
    body: { servings: 0.5, mealType: "LUNCH", entryDate: today },
  });
  expect(state.unhandled).toEqual([]);
});

test("a meal closed before it is logged waits as a draft on Today", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/today");
  await page.getByRole("button", { name: "Add meal", exact: true }).click();
  const dialog = page.getByRole("dialog", { name: /^Logging / });
  await dialog.getByRole("tab", { name: "Quick" }).click();
  await dialog.getByRole("button", { name: "Add Greek yogurt" }).click();
  // What the person pairs with it is offered once it is in the meal.
  await dialog
    .getByRole("button", { name: "Add Rolled oats, 40 g", exact: true })
    .click();
  await expect(dialog.getByLabel("Rolled oats amount in grams")).toHaveValue(
    "40",
  );
  await dialog.getByRole("button", { name: "Close logging" }).click();
  await expect(dialog).not.toBeVisible();

  const bar = page.getByTestId("draft-bar");
  await expect(bar).toContainText("draft, 2 items");
  await page.reload();
  await expect(bar).toContainText("draft, 2 items");
  await bar.getByRole("button", { name: "Resume" }).click();
  await expect(dialog.getByLabel("Greek yogurt amount in grams")).toHaveValue(
    "150",
  );
  // The meal is in the sheet, so the bar steps aside while it is open.
  await expect(bar).toHaveCount(0);
  await dialog.getByRole("button", { name: "Close logging" }).click();
  await bar.getByRole("button", { name: "Discard" }).click();
  await expect(bar).toHaveCount(0);
  expect((await fixtureState(context)).writes).toEqual([]);
});

test("one tap on Today's quick row logs the usual, and Undo takes it back", async ({
  context,
  page,
}) => {
  const { today } = await signIn(context);
  await page.goto("/today");
  const quick = page.getByRole("region", { name: /^Quick add to/ });
  await quick.getByRole("button", { name: /^Log Greek yogurt, 150 g/ }).click();
  const toast = page.getByTestId("logged-toast");
  await expect(toast).toContainText("Logged Greek yogurt, 150 g");
  let state = await fixtureState(context);
  expect(state.writes.at(-1)).toMatchObject({
    path: "/api/Nutrition/log",
    body: {
      foodId: "11111111-1111-4111-8111-111111111111",
      amountGrams: 150,
      entryDate: today,
    },
  });
  const logged = state.meals.length;
  await toast.getByRole("button", { name: "Undo" }).click();
  await expect(page.getByText("Undone")).toBeVisible();
  state = await fixtureState(context);
  expect(state.meals).toHaveLength(logged - 1);

  // Edit opens the change form for the row it logged.
  await quick.getByRole("button", { name: /^Log Greek yogurt, 150 g/ }).click();
  // The undone toast may still be leaving; Edit is on the newest one.
  await toast.last().getByRole("button", { name: "Edit" }).click();
  await expect(
    page.getByRole("dialog", { name: "Change Greek yogurt" }),
  ).toBeVisible();
  expect((await fixtureState(context)).unhandled).toEqual([]);
});

test("a multi-item meal becomes a reusable recipe", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/today");
  await page
    .getByRole("button", { name: "Save as recipe", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByLabel("Recipe name")
    .fill("My morning bowl");
  await page.getByRole("button", { name: "Save recipe", exact: true }).click();
  await expect(page.getByRole("dialog")).not.toBeVisible();
  await page.getByRole("button", { name: "Add meal", exact: true }).click();
  await page
    .getByRole("combobox", { name: /Add food/ })
    .fill("My morning bowl");
  await expect(
    page.getByRole("option", { name: /^My morning bowl/ }),
  ).toBeVisible();
  expect((await fixtureState(context)).writes.at(-1)).toMatchObject({
    path: "/api/Recipes/promote",
    body: { title: "My morning bowl", mealType: "BREAKFAST" },
  });
});

test("Progress offers nutrition, bodyweight and exercise trends with readable data", async ({
  context,
  page,
}, testInfo) => {
  await signIn(context);
  await page.goto("/progress");
  for (const name of [
    "Progress",
    "Calories (kcal)",
    "Protein (g)",
    "Bodyweight (kg)",
    "Strength",
  ])
    await expect(
      page.getByRole("heading", { name, exact: true }),
    ).toBeVisible();
  await expect(page.getByLabel("Exercise", { exact: true })).toHaveText(
    "Bench press",
  );
  await page.getByText("View data", { exact: true }).first().click();
  await expect(
    page.getByRole("columnheader", { name: "Calories (kcal)" }),
  ).toBeVisible();
  await page.getByRole("link", { name: "7 days", exact: true }).click();
  await expect(page).toHaveURL(/days=7/);
  await expect(
    page.getByRole("link", { name: "7 days", exact: true }),
  ).toHaveAttribute("aria-current", "page");
  await noOverflow(page);
  await page.screenshot({
    path: testInfo.outputPath("progress-desktop.png"),
    fullPage: true,
  });
});

test("mobile logging fits the viewport and Escape restores focus", async ({
  context,
  page,
}, testInfo) => {
  await signIn(context, { empty: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/today");
  await expect(page.getByText("Your meals go here.")).toBeVisible();
  const trigger = page.getByRole("button", {
    name: "Log an entry",
    exact: true,
  });
  await trigger.click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await page.getByRole("button", { name: /^Measurement Weight/ }).click();
  const dialog = page.getByRole("dialog", { name: "Log a measurement" });
  await noOverflow(page);
  const box = await dialog.boundingBox();
  expect(box!.width).toBeLessThanOrEqual(390);
  await page.screenshot({
    path: testInfo.outputPath("measurement-mobile.png"),
    fullPage: true,
  });
  await page.keyboard.press("Escape");
  await expect(dialog).not.toBeVisible();
  await expect(trigger).toBeFocused();
  await noOverflow(page);
});

test("an unavailable log displays a retry state", async ({ context, page }) => {
  await signIn(context, { failures: ["/api/Meals"] });
  await page.goto("/today");
  await expect(
    page.getByRole("heading", { name: "Something went wrong" }),
  ).toBeVisible();
  await expect(page.getByRole("button", { name: /Try again/i })).toBeVisible();
  await expect(page.getByText("Your meals go here.")).toHaveCount(0);
});

test("a workout draft survives a reload", async ({ context, page }) => {
  await signIn(context, { empty: true });
  await page.goto("/workout/active");
  await page.getByRole("button", { name: /Empty workout/ }).click();
  await page.getByLabel("Workout name").fill("Evening session");
  await page.getByPlaceholder("Search exercises").fill("Bench");
  await page.getByRole("button", { name: /Bench press.*Add/ }).click();
  await expect(page.getByText("Session saved", { exact: true })).toBeVisible();
  await page.reload();
  await page.getByRole("button", { name: "Resume", exact: true }).click();
  await expect(page.getByLabel("Workout name")).toHaveValue("Evening session");
  await expect(
    page.getByRole("heading", { name: "Bench press", exact: true }),
  ).toBeVisible();
  expect((await fixtureState(context)).draft).not.toBeNull();
  await page.getByLabel("Weight (kg) for set 1", { exact: true }).fill("60");
  await page
    .getByRole("button", { name: "Complete set 1", exact: true })
    .click();
  await page
    .getByRole("button", { name: "Finish workout", exact: true })
    .click();
  // Two sets were not ticked, so finishing asks which to log.
  await page.getByRole("button", { name: "Log the 1 done" }).click();
  await expect(
    page.getByText("Workout finished", { exact: true }),
  ).toBeVisible();
  const state = await fixtureState(context);
  expect(state.draft).toBeNull();
  expect(state.workouts[0]).toMatchObject({
    name: "Evening session",
    exercises: [{ sets: [{ weightKg: 60, completed: true }] }],
  });
});

test("a custom meal accepts entered nutrition without leaving More", async ({
  context,
  page,
}) => {
  await signIn(context, { empty: true });
  await page.goto("/more");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Meal Describe/ }).click();
  await page.getByRole("tab", { name: "Foods" }).click();
  await page.getByRole("button", { name: "Add a custom food" }).click();
  await page.getByLabel("Food name", { exact: true }).fill("Homemade smoothie");
  for (const [name, value] of [
    ["Calories (kcal)", "310"],
    ["Protein (g)", "24"],
    ["Carbs (g)", "40"],
    ["Fat (g)", "6"],
  ])
    await page.getByLabel(name, { exact: true }).fill(value);
  await page.getByRole("button", { name: "Add to meal", exact: true }).click();
  await page.getByRole("button", { name: "Log meal", exact: true }).click();
  await expect(page.getByRole("dialog")).not.toBeVisible();
  await expect(page).toHaveURL(/\/more$/);
  await page.goto("/today");
  await expect(
    page.getByText("Homemade smoothie", { exact: true }),
  ).toBeVisible();
  expect((await fixtureState(context)).writes.at(-1)).toMatchObject({
    path: "/api/Meals",
    body: {
      name: "Homemade smoothie",
      calories: 310,
      proteinGrams: 24,
      servings: 1,
    },
  });
});

test("failed measurement writes keep entered values for a successful retry", async ({
  context,
  page,
}) => {
  await signIn(context, {
    empty: true,
    writeFailures: { "/api/BodyMeasurements": 1 },
  });
  await page.goto("/today");
  await page
    .getByRole("button", { name: "Add measurement", exact: true })
    .click();
  const dialog = page.getByRole("dialog", { name: "Log a measurement" });
  await dialog.getByLabel("Weight (kg)").fill("75.1");
  await dialog
    .getByRole("button", { name: "Log measurement", exact: true })
    .click();
  await expect(dialog.getByRole("alert")).toContainText("Please try again");
  await expect(dialog.getByLabel("Weight (kg)")).toHaveValue("75.1");
  await dialog
    .getByRole("button", { name: "Log measurement", exact: true })
    .click();
  await expect(dialog).not.toBeVisible();
  await expect(page.getByText("75.1", { exact: false }).first()).toBeVisible();
  expect((await fixtureState(context)).writes).toHaveLength(1);
});

test("delete requires confirmation and updates the day", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/today");
  await page
    .getByRole("button", { name: "Delete Rolled oats", exact: true })
    .click();
  await page.getByRole("button", { name: "Keep entry", exact: true }).click();
  await expect(
    page
      .getByRole("region", { name: "Meals" })
      .getByText("Rolled oats", { exact: true }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Delete Rolled oats", exact: true })
    .click();
  await page.getByRole("button", { name: "Delete entry", exact: true }).click();
  await expect(
    page
      .getByRole("region", { name: "Meals" })
      .getByText("Rolled oats", { exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Save as recipe", exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("meter", { name: "Calories", exact: true }),
  ).toHaveAttribute("aria-valuenow", "194");
});

test("recipes are searched, sorted and filtered by macros, protein share and time", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/recipes");
  await page.getByLabel("Search recipes").fill("oats");
  // The macro, time and date filters wait behind one disclosure.
  await page.getByText("Filters", { exact: true }).click();
  await page.getByLabel("Protein at least (g)").fill("20");
  await page.getByLabel("Calories at most (kcal)").fill("600");
  await page.getByLabel("Time at most (min)").fill("30");
  await page.getByLabel("Added from").fill("2026-09-01");
  // Picking a sort applies the whole form at once, with no Apply.
  await choose(page.getByLabel("Sort by"), "Most protein per calorie");

  await page.waitForURL(/maxMinutes=30/);
  const url = new URL(page.url());
  expect(Object.fromEntries(url.searchParams)).toMatchObject({
    search: "oats",
    sort: "proteinCalorieRatio",
    minProtein: "20",
    maxCalories: "600",
    maxMinutes: "30",
    addedFrom: "2026-09-01",
  });
  // The page asks the API, which filters and sorts every match before paging.
  await expect
    .poll(async () => {
      const searches = (await fixtureState(context)).recipeSearches as string[];
      return Object.fromEntries(new URLSearchParams(searches.at(-1)));
    })
    .toEqual({
      SearchTerm: "oats",
      Page: "1",
      PageSize: "12",
      IncludePublic: "true",
      FavoritesOnly: "false",
      SortBy: "proteinCalorieRatio",
      MinProtein: "20",
      MaxCalories: "600",
      MaxTotalMinutes: "30",
      AddedFrom: "2026-09-01",
    });
  await expect(page.getByText("Filters · 4 active")).toBeVisible();
  await page.getByRole("link", { name: "Clear all" }).click();
  await expect(page).toHaveURL(/\/recipes$/);
});

test("a recipe says when it was added and when it was last edited", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/recipes/44444444-4444-4444-8444-444444444444");
  await expect(page.getByTestId("recipe-dates")).toHaveText(
    "Added Sep 1, 2026 · Edited Nov 20, 2026",
  );
  await page.goto("/recipes");
  await choose(page.getByLabel("Sort by"), "Recently edited");
  await page.waitForURL(/sort=updatedAt/);
  await expect
    .poll(async () => {
      const searches = (await fixtureState(context)).recipeSearches as string[];
      const last = new URLSearchParams(searches.at(-1));
      return [last.get("SortBy"), last.get("SortOrder")];
    })
    .toEqual(["updatedAt", "desc"]);
});

test("recipe detail explains which ingredients stop its nutrition", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/recipes/44444444-4444-4444-8444-444444444444");
  await expect(
    page.getByRole("heading", { name: "Imported lentil stew", exact: true }),
  ).toBeVisible();
  await expect(page.getByRole("note")).toHaveText(
    /need a linked food and a weight in grams: 1 lemon \(50g\)\./,
  );
  await expect(page.getByRole("note")).not.toContainText("salt to taste");
});

test("recipe detail preselects the recipe and saves quantities inline", async ({
  context,
  page,
}) => {
  await signIn(context);
  const route = "/recipes/33333333-3333-4333-8333-333333333333";
  await page.goto(route);
  await expect(
    page.getByRole("heading", { name: "Yogurt and oats", exact: true }),
  ).toBeVisible();
  // Log and Edit sit in the header, beside the title.
  const header = page.locator("header.log-page-header");
  await expect(
    header.getByRole("button", { name: "Log this recipe", exact: true }),
  ).toBeVisible();
  await expect(
    header.getByRole("link", { name: "Edit", exact: true }),
  ).toHaveAttribute("href", "#ingredients");
  await page.getByRole("button", { name: "Adjust quantities" }).click();
  await page.getByLabel("Greek yogurt", { exact: true }).fill("250");
  await page
    .getByRole("button", { name: "Save quantities", exact: true })
    .click();
  await expect(page.getByText("250 g", { exact: true })).toBeVisible();
  await page
    .getByRole("button", { name: "Log this recipe", exact: true })
    .first()
    .click();
  const dialog = page.getByRole("dialog", { name: /^Logging / });
  await expect(
    dialog.getByLabel("Yogurt and oats amount in servings"),
  ).toHaveValue("1");
  await dialog.getByRole("button", { name: "Log meal", exact: true }).click();
  await expect(dialog).not.toBeVisible();
  await expect(page).toHaveURL(route);
  await page
    .getByRole("button", { name: "Use as ingredient", exact: true })
    .click();
  await page.getByLabel("Finished batch weight (g)").fill("300");
  await page
    .getByRole("button", { name: "Save ingredient", exact: true })
    .click();
  await expect(
    page.getByText("Ingredient saved", { exact: true }).first(),
  ).toBeVisible();
  const state = await fixtureState(context);
  expect(state.writes[0]).toMatchObject({
    path: "/api/Recipes/33333333-3333-4333-8333-333333333333",
    body: { ingredients: [{ amount: 250 }, { amount: 50 }] },
  });
  expect(state.writes.at(-1)).toMatchObject({ body: { yieldGrams: 300 } });
  expect(state.unhandled).toEqual([]);
});

test("historical repeat and template workouts retain the selected date", async ({
  context,
  page,
}) => {
  const { today } = await signIn(context);
  const date = new Date(`${today}T12:00:00Z`);
  date.setUTCDate(date.getUTCDate() - 3);
  const selectedDate = date.toISOString().slice(0, 10);
  await page.goto(`/workout/active?date=${selectedDate}`);
  await page.getByRole("button", { name: /Repeat last/ }).click();
  await expect(page.getByLabel("Date", { exact: true })).toHaveValue(
    selectedDate,
  );
  await expect(
    page.getByRole("heading", { name: "Bench press", exact: true }),
  ).toBeVisible();
  await signIn(context, { userId: "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb" });
  await page.goto(`/workout/active?date=${selectedDate}`);
  await page.getByRole("button", { name: /Simple strength/ }).click();
  await expect(page.getByLabel("Date", { exact: true })).toHaveValue(
    selectedDate,
  );
  await expect(page.getByLabel("Workout name")).toHaveValue("Simple strength");
});

test("a shared browser does not offer another account's workout draft", async ({
  context,
  page,
}) => {
  await signIn(context, { empty: true });
  await page.goto("/workout/active");
  await page.getByRole("button", { name: /Empty workout/ }).click();
  await page.getByLabel("Workout name").fill("Private session for Alex");
  await expect(page.getByText("Session saved", { exact: true })).toBeVisible();
  await page.evaluate(() =>
    localStorage.setItem(
      "mizan-workout-draft",
      localStorage.getItem(
        "mizan-workout-draft:aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
      )!,
    ),
  );
  await signIn(context, {
    empty: true,
    userId: "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb",
  });
  const resolvedDraft = page.waitForResponse((response) =>
    response.url().includes("/api/Workouts/draft"),
  );
  await page.goto("/workout/active");
  await resolvedDraft;
  await expect(
    page.getByRole("button", { name: /Empty workout/ }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Resume workout?" }),
  ).toHaveCount(0);
  await expect(
    page.getByText("Private session for Alex", { exact: true }),
  ).toHaveCount(0);
});

test("a sole owner deletes a household only after confirming its plans", async ({
  context,
  page,
}) => {
  await signIn(context, { household: { lists: 1, plans: 2, staleOnce: true } });
  await page.goto("/profile/household");
  const trigger = page.getByRole("button", { name: "Delete", exact: true });
  await trigger.click();
  const dialog = page.getByRole("dialog", { name: "Delete Home?" });
  await expect(dialog.getByText("1 shopping list with 3 items")).toBeVisible();
  await expect(
    dialog.getByText("2 meal plans with 10 planned meals"),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Delete household", exact: true }),
  ).toHaveCount(0);

  await page.keyboard.press("Escape");
  await expect(dialog).not.toBeVisible();
  await expect(trigger).toBeFocused();
  expect((await fixtureState(context)).writes).toEqual([]);

  await trigger.click();
  await dialog
    .getByRole("button", { name: "Delete plans and household", exact: true })
    .click();
  await expect(dialog.getByRole("alert")).toContainText(
    "changed after you opened",
  );
  await expect(dialog.getByText("2 shopping lists with 6 items")).toBeVisible();
  expect((await fixtureState(context)).writes).toEqual([]);

  await dialog
    .getByRole("button", { name: "Delete plans and household", exact: true })
    .click();
  await expect(dialog).not.toBeVisible();
  await expect(
    page.getByText("You're not a member of any household yet."),
  ).toBeVisible();
  const state = await fixtureState(context);
  expect(state.writes).toEqual([
    {
      path: "/api/Households/55555555-5555-4555-8555-555555555555",
      body: { version: "v2", deletePlans: true },
    },
  ]);
  expect(state.unhandled).toEqual([]);
});

test("an owner with other members is told to remove them first", async ({
  context,
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(context, { household: { otherMembers: 2 } });
  await page.goto("/profile/household");
  await page.getByRole("button", { name: "Delete", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText(
    "2 other members still belong to this household",
  );
  await expect(dialog.getByRole("button", { name: /Delete/ })).toHaveCount(0);
  await dialog
    .getByRole("button", { name: "Close", exact: true })
    .first()
    .click();
  await noOverflow(page);
  expect((await fixtureState(context)).writes).toEqual([]);
});

test("pricing and billing show the plans on sale, with the yearly deal", async ({
  context,
  page,
}) => {
  await page.goto("/");
  const pricing = page.locator("#pricing");
  await expect(pricing.getByText("$2.99")).toBeVisible();
  await expect(pricing.getByText(/or \$24\/yr — save 33%/)).toBeVisible();
  await expect(
    pricing.getByText(/Launch offer: 25% off your first payment/),
  ).toBeVisible();

  await signIn(context);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/billing");
  const period = page.getByRole("radiogroup", { name: "Billing period" });
  await expect(period.getByRole("radio", { name: "Monthly" })).toHaveAttribute(
    "aria-checked",
    "true",
  );
  await expect(page.getByText("$2.99", { exact: true })).toBeVisible();
  await period.getByRole("radio", { name: /Yearly/ }).focus();
  await page.keyboard.press("Enter");
  await expect(period.getByRole("radio", { name: /Yearly/ })).toHaveAttribute(
    "aria-checked",
    "true",
  );
  await expect(page.getByText("$18", { exact: true })).toBeVisible();
  await expect(page.getByText(/7-day free trial/)).toBeVisible();
  await expect(page.getByRole("button", { name: "Go Pro" })).toBeEnabled();
  // Each daily allowance says used against the limit in words.
  const allowance = page.getByRole("region", { name: "Today's allowance" });
  await expect(allowance).toContainText("Assistant requests");
  await expect(allowance).toContainText("0 of 20");
  await noOverflow(page);
});

test("A person deletes a whole logged recipe only after confirming", async ({
  context,
  page,
}) => {
  await signIn(context, { recipeGroup: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/today");
  const meals = page.getByRole("region", { name: "Meals" });
  await meals.getByText("Misir wat").click();
  await meals.getByRole("button", { name: "Delete whole recipe" }).click();
  const dialog = page.getByRole("alertdialog");
  await expect(dialog).toContainText("every ingredient row");
  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  expect(
    (await fixtureState(context)).writes.filter((w: { path: string }) =>
      w.path.includes("/groups/"),
    ),
  ).toEqual([]);

  await meals.getByRole("button", { name: "Delete whole recipe" }).click();
  await page
    .getByRole("alertdialog")
    .getByRole("button", { name: "Delete recipe" })
    .click();
  await expect(page.getByRole("alertdialog")).toBeHidden();
  await expect(meals.getByText("Misir wat")).toHaveCount(0);
  await noOverflow(page);
  const state = await fixtureState(context);
  expect(state.writes.map((w: { path: string }) => w.path)).toContain(
    "/api/Meals/groups/9a000000-0000-4000-8000-000000000001",
  );
  expect(state.unhandled).toEqual([]);
});
