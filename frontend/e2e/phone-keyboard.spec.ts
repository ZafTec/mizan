import {
  expect,
  test,
  type BrowserContext,
  type Locator,
  type Page,
} from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

/**
 * The on-screen keyboard over the log forms (#151). The page asks the browser
 * to shrink under the keyboard, which a test does by shrinking the window:
 * what is typed in, and the button that saves it, must both stay on screen.
 */
const PHONE = { width: 375, height: 740 };
const WITH_KEYBOARD = { width: 375, height: 400 };

async function signIn(context: BrowserContext, data = {}) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data,
  });
  expect(result.ok()).toBeTruthy();
}

async function fixtureState(context: BrowserContext) {
  return (await context.request.get(`${apiURL}/__fixture/state`)).json();
}

async function onScreen(page: Page, target: Locator) {
  await expect
    .poll(async () => {
      const box = await target.boundingBox();
      const height = page.viewportSize()!.height;
      return box !== null && box.y >= 0 && box.y + box.height <= height + 1;
    })
    .toBe(true);
}

test.afterEach(async ({ context }) => {
  expect((await fixtureState(context)).unhandled).toEqual([]);
});

test("the page asks the keyboard to shrink it, not cover it", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/today");
  await expect(page.locator('meta[name="viewport"]')).toHaveAttribute(
    "content",
    /interactive-widget=resizes-content/,
  );
});

test("a meal can be searched, set and logged with the keyboard up", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.setViewportSize(PHONE);
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Meal Describe/ }).click();
  const sheet = page.getByRole("dialog", { name: "Logging" });
  const search = sheet.getByPlaceholder(/^Add food/);
  await search.fill("Greek");
  await page.setViewportSize(WITH_KEYBOARD);
  await onScreen(page, search);
  await onScreen(page, sheet.getByRole("button", { name: "Log meal" }));
});

test("a weigh-in can be typed and saved with the keyboard up", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.setViewportSize(PHONE);
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Measurement Weight/ }).click();
  const sheet = page.getByRole("dialog", { name: "Log a measurement" });
  const weight = sheet.getByLabel("Weight (kg)");
  await weight.focus();
  await page.setViewportSize(WITH_KEYBOARD);
  await onScreen(page, weight);
  await expect(weight).toHaveAttribute("inputmode", "decimal");
  const save = sheet.getByRole("button", { name: "Log measurement" });
  await save.scrollIntoViewIfNeeded();
  await onScreen(page, save);
});

test("a set can be typed in a past workout with the keyboard up", async ({
  context,
  page,
}) => {
  await signIn(context, { empty: true });
  await page.setViewportSize(PHONE);
  await page.goto("/workouts");
  await page.getByRole("button", { name: "Log a past workout" }).click();
  const sheet = page.getByRole("dialog");
  await sheet.getByPlaceholder("Search exercises").fill("Bench");
  await sheet.getByRole("button", { name: /Bench press.*Add/ }).click();
  const weight = sheet.getByLabel("Bench press, set 1, weight in kg");
  await weight.focus();
  await page.setViewportSize(WITH_KEYBOARD);
  await weight.scrollIntoViewIfNeeded();
  await onScreen(page, weight);
  // The save button pinned to the bottom does not cover it.
  const covered = await weight.evaluate((input) => {
    const box = input.getBoundingClientRect();
    const top = document.elementFromPoint(
      box.x + box.width / 2,
      box.y + box.height / 2,
    );
    return !input.contains(top) && !input.closest("label")?.contains(top);
  });
  expect(covered).toBe(false);
});
