import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

type State = {
  writes: { path: string; body: Record<string, unknown> }[];
  unhandled: string[];
  hydration: { drinks: { name: string; volumeMl: number; date: string }[] };
};

async function signIn(
  context: BrowserContext,
  options: Record<string, unknown> = {},
) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: options,
  });
  expect(result.ok()).toBeTruthy();
  return ((await result.json()) as { today: string }).today;
}
async function state(context: BrowserContext) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json() as Promise<State>;
}
const written = (s: State, path: string) =>
  s.writes.filter((w) => w.path === path).map((w) => w.body);
const water = (page: Page) => page.getByRole("region", { name: "Water" });
const total = (page: Page) => page.getByTestId("water-total");
const photo = {
  name: "plate.jpg",
  mimeType: "image/jpeg",
  buffer: Buffer.from([0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10]),
};

test.beforeEach(async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
});
test.afterEach(async ({ context, page }) => {
  expect((await state(context)).unhandled).toEqual([]);
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
});

test("a glass is one tap on Today, and it can be taken back", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/today");
  await expect(total(page)).toHaveText("500 of 2,000 ml");

  await water(page).getByRole("button", { name: "+ 250 ml" }).click();
  await expect(total(page)).toHaveText("750 of 2,000 ml");
  await page.getByRole("button", { name: "Undo" }).click();
  await expect(total(page)).toHaveText("500 of 2,000 ml");
  await page.reload();
  await expect(total(page)).toHaveText("500 of 2,000 ml");
});

test("a tap that failed is the same drink on the second try", async ({
  context,
  page,
}) => {
  await signIn(context, {
    empty: true,
    writeFailures: { "/api/Hydration/drinks": 1 },
  });
  await page.goto("/today");
  const add = water(page).getByRole("button", { name: "+ 500 ml" });
  await add.click();
  await expect(
    page.getByText(/Could not save|could not be saved/),
  ).toBeVisible();
  await expect(total(page)).toHaveText("0 of 2,000 ml");
  await add.click();
  await expect(total(page)).toHaveText("500 of 2,000 ml");
  expect((await state(context)).hydration.drinks).toHaveLength(1);
});

test("a drink is corrected, removed, and the target is the person's own", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/today");

  await water(page)
    .getByRole("button", { name: /^Change Water/ })
    .click();
  const change = page.getByRole("dialog", { name: "Change Water" });
  await change.getByLabel("Amount (ml)").fill("0");
  await change.getByRole("button", { name: "Save" }).click();
  await expect(change).toContainText("from 1 to 5,000");
  await change.getByLabel("Amount (ml)").fill("400");
  await change.getByLabel("Drink", { exact: true }).fill("Mint tea");
  await change.getByRole("button", { name: "Save" }).click();
  await expect(total(page)).toHaveText("400 of 2,000 ml");
  await expect(water(page)).toContainText("Mint tea");

  await water(page).getByRole("button", { name: "Change target" }).click();
  const target = page.getByRole("dialog", { name: "Your water target" });
  await target.getByLabel("Daily target (ml)").fill("400");
  await target.getByRole("button", { name: "Save target" }).click();
  await expect(total(page)).toHaveText("400 of 400 ml · Target reached");

  await water(page)
    .getByRole("button", { name: /^Delete Mint tea/ })
    .click();
  await page.getByRole("button", { name: "Delete entry" }).click();
  await expect(total(page)).toHaveText("0 of 400 ml");
});

test("any amount of any drink is logged from the entry sheet", async ({
  context,
  page,
}) => {
  const today = await signIn(context, { empty: true });
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Water or a drink/ }).click();
  const sheet = page.getByRole("dialog", { name: "Log a drink" });

  await sheet.getByRole("button", { name: "Log drink" }).click();
  await expect(sheet).toContainText("Give the amount in ml");
  await sheet.getByRole("button", { name: /^Glass/ }).click();
  await expect(sheet.getByLabel("Amount (ml)")).toHaveValue("250");
  await sheet.getByLabel("Drink", { exact: true }).fill("Black coffee");
  await sheet.getByRole("button", { name: "Log drink" }).click();

  await expect(page.getByTestId("logged-toast")).toContainText(
    "Logged Black coffee, 250 ml",
  );
  await expect(total(page)).toHaveText("250 of 2,000 ml");
  expect(written(await state(context), "/api/Hydration/drinks")).toEqual([
    expect.objectContaining({
      volumeMl: 250,
      name: "Black coffee",
      date: today,
    }),
  ]);

  // Edit on the toast opens the drink itself.
  await page
    .getByTestId("logged-toast")
    .getByRole("button", { name: "Edit" })
    .click();
  await expect(
    page.getByRole("dialog", { name: "Change Black coffee" }),
  ).toBeVisible();
});

test("a mixed photo asks for the glass nobody can measure, and logs each thing where it belongs", async ({
  context,
  page,
}) => {
  await signIn(context, {
    pro: true,
    empty: true,
    photoWithDrinks: true,
    writeFailures: { "/api/Hydration/drinks": 1 },
  });
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Meal/ }).click();
  await page.getByLabel("Meal photo").setInputFiles(photo);

  const meal = page.getByRole("region", { name: "Your meal" });
  await expect(meal.getByLabel("Cola can amount in ml")).toHaveValue("330");
  await expect(meal.getByLabel("Water amount in ml")).toHaveValue("");
  await expect(meal).toContainText("Counts as water");

  // Nothing is saved while the glass has no amount.
  const log = page.getByRole("button", { name: "Log meal" });
  await log.click();
  expect(written(await state(context), "/api/Meals")).toEqual([]);
  await meal
    .getByRole("group", { name: "How much Water?" })
    .getByRole("button", { name: /^Glass/ })
    .click();
  await expect(meal.getByLabel("Water amount in ml")).toHaveValue("250");

  // The water fails once: what was saved leaves the meal, and only the rest is tried again.
  await log.click();
  await expect(page.getByText(/1 item was saved/)).toBeVisible();
  await log.click();
  await expect(page.getByRole("dialog")).toBeHidden();

  const s = await state(context);
  expect(written(s, "/api/Meals")).toEqual([
    expect.objectContaining({ name: "Chicken and rice", amountGrams: 350 }),
    expect.objectContaining({ name: "Cola can", volumeMl: 330 }),
  ]);
  expect(s.hydration.drinks.map((d) => [d.name, d.volumeMl])).toEqual([
    ["Water", 250],
    ["Cola can", 330],
  ]);
  await expect(total(page)).toHaveText("580 of 2,000 ml");
  await expect(water(page)).toContainText("330 ml · Also in your meals");

  // Undo takes the meal and the water back together.
  await page.getByRole("button", { name: "Undo" }).click();
  await expect(total(page)).toHaveText("0 of 2,000 ml");
});

test("a food the person marks as a drink counts in both logs, and stops when they take it back", async ({
  context,
  page,
}) => {
  await signIn(context, { empty: true });
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry", exact: true }).click();
  await page.getByRole("button", { name: /^Meal/ }).click();
  await page.getByRole("combobox", { name: /Add food/ }).fill("Greek");
  await page
    .getByRole("option", { name: /Greek yogurt/ })
    .first()
    .click();
  const meal = page.getByRole("region", { name: "Your meal" });
  const drink = meal.getByRole("button", { name: "Greek yogurt is a drink" });
  await expect(drink).toHaveAttribute("aria-pressed", "false");
  await drink.click();
  await expect(meal.getByLabel("Greek yogurt amount in ml")).toBeVisible();
  await expect(meal).toContainText("Drink");
  await drink.click();
  await expect(meal.getByLabel("Greek yogurt amount in grams")).toBeVisible();
  await drink.click();
  await meal.getByLabel("Greek yogurt amount in ml").fill("200");
  await page.getByRole("button", { name: "Log meal" }).click();
  await expect(page.getByRole("dialog")).toBeHidden();
  expect(written(await state(context), "/api/Nutrition/log")).toEqual([
    expect.objectContaining({ amountGrams: 200, volumeMl: 200 }),
  ]);
  await expect(total(page)).toHaveText("200 of 2,000 ml");
});

test("glasses counted in this browser move to the account once", async ({
  context,
  page,
}) => {
  const today = await signIn(context, { empty: true });
  await page.addInitScript((date) => {
    if (sessionStorage.getItem("seeded")) return;
    sessionStorage.setItem("seeded", "1");
    localStorage.setItem(`mizan-hydration-${date}`, "3");
    localStorage.setItem("mizan-hydration-2026-01-05", "0");
  }, today);
  await page.goto("/habits");
  await expect(total(page)).toHaveText("750 of 2,000 ml");
  await page.reload();
  await expect(total(page)).toHaveText("750 of 2,000 ml");
  expect(written(await state(context), "/api/Hydration/drinks")).toHaveLength(
    1,
  );
  expect(
    await page.evaluate(() =>
      Object.keys(localStorage).filter((k) => k.startsWith("mizan-hydration-")),
    ),
  ).toEqual([]);
});
