import { expect, test, type BrowserContext, type Page } from "@playwright/test";
import { ACTIVE_PLAN_ID, LIST_ID } from "./fixture-planning";
import {
  BAG_ALIAS_ID,
  OATS_ALIAS_ID,
  OPEN_REPORT_ID,
  RICE_ID,
  STARTER_FOODS,
  YOGURT_ALIAS_ID,
  type PricesOptions,
} from "./fixture-prices";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const YOGURT_ID = "11111111-1111-4111-8111-111111111111";
const OATS_ID = "22222222-2222-4222-8222-222222222222";

type Options = { role?: string; prices?: PricesOptions };
type State = {
  unhandled: string[];
  writes: { path: string; body: Record<string, unknown>; key?: string }[];
};

async function signIn(context: BrowserContext, options: Options = {}) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: options,
  });
  expect(result.ok()).toBeTruthy();
}
async function state(context: BrowserContext) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json() as Promise<State>;
}
async function noOverflow(page: Page) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
}
/** Buttons a thumb has to hit are at least 44 px high (DESIGN.md). */
async function bigEnough(page: Page, testId: string) {
  const small = await page
    .getByTestId(testId)
    .getByRole("button")
    .evaluateAll((buttons) =>
      buttons
        .filter((button) => {
          const { height } = button.getBoundingClientRect();
          return height > 0 && height < 44;
        })
        .map(
          (button) => button.getAttribute("aria-label") ?? button.textContent,
        ),
    );
  expect(small).toEqual([]);
}
const writesTo = (s: State, pattern: RegExp) =>
  s.writes.filter((w) => pattern.test(w.path));

test("a person sees a food's price and reports a wrong one", async ({
  page,
  context,
}) => {
  await signIn(context);
  await page.goto(`/ingredients/${YOGURT_ID}`);
  const block = page.getByRole("region", { name: "Price" });
  await expect(block).toContainText("ETB 180.00 for 500 g");
  await expect(block).toContainText("ETB 360.00 per kg");
  await expect(block).toContainText("Observed");
  await expect(block).toContainText("Arada Mart");

  await block.getByRole("button", { name: "Report a wrong price" }).click();
  const dialog = page.getByRole("dialog", { name: "Report a wrong price" });
  await dialog.getByRole("button", { name: "Send report" }).click();
  await expect(dialog.getByText("Price is a number")).toBeVisible();
  expect(writesTo(await state(context), /price-reports$/)).toEqual([]);

  await dialog.getByLabel("Price (ETB)").fill("200");
  await expect(dialog.getByLabel("Quantity")).toHaveValue("500");
  await expect(dialog.getByLabel("Unit")).toHaveText("g");
  await dialog.getByLabel("Note (optional)").fill("Shola market");
  await dialog.getByRole("button", { name: "Send report" }).click();
  await expect(
    dialog.getByText("Thanks, an administrator will check it."),
  ).toBeVisible();

  const s = await state(context);
  const [report] = writesTo(s, /price-reports$/);
  expect(report.path).toBe(`/api/Foods/${YOGURT_ID}/price-reports`);
  expect(report.body).toEqual({
    suggestedPrice: 200,
    quantity: 500,
    unit: "g",
    note: "Shola market",
  });
  expect(report.key).toBeTruthy();
  expect(s.unhandled).toEqual([]);
});

test("a plan says once what it costs against its budget, and names its unpriced items", async ({
  page,
  context,
}) => {
  await signIn(context);
  await page.goto(`/meal-plan/${ACTIVE_PLAN_ID}`);
  const bar = page.getByTestId("budget-bar");
  await expect(bar).toContainText("ETB 665.50 of ETB 600.00");
  await expect(bar).toContainText(
    "80% priced · Estimated, a rough guess · 1 item without a price is not counted",
  );
  await expect(bar.getByTestId("budget-tick")).toBeVisible();
  await expect(page.getByRole("region", { name: "Plan cost" })).toHaveCount(0);
  await expect(page.getByText("ETB 65.50 over")).toHaveCount(1);
  // Today is day 3 of the plan: breakfast, the yogurt lunch and a meal out,
  // over the 120 daily budget, which the API marks on the day.
  await expect(page.getByRole("tabpanel").getByTestId("day-cost")).toHaveText(
    "Cost of the day ETB 138.50",
  );
  await expect(page.getByRole("tabpanel")).toContainText(
    "ETB 138.50 this day is over the ETB 120.00 daily budget.",
  );
  const unpriced = page.getByRole("region", { name: "Without a price" });
  await expect(unpriced.getByRole("listitem")).toHaveCount(1);
  await expect(unpriced).toContainText("Eat out");
  await expect(unpriced).toContainText("No catalogue food is linked.");
  const s = await state(context);
  expect(s.unhandled).toEqual([]);
});

test("a shopping list shows per-item costs and the total", async ({
  page,
  context,
}) => {
  await signIn(context);
  await page.goto(`/shopping-lists/${LIST_ID}`);
  const cost = page.getByTestId("list-cost");
  await expect(cost).toContainText("To buyETB 558.00");
  await expect(cost).toContainText("In allETB 665.50");
  await expect(cost).toContainText(
    "Estimated, a rough guess · 1 item without a price",
  );
  const row = (name: RegExp) =>
    page.getByRole("listitem").filter({ has: page.getByLabel(name) });
  await expect(row(/Greek yogurt/).getByTestId("item-cost")).toHaveText(
    "ETB 558.00",
  );
  // The oats are ticked, so they sit in the folded basket.
  await page.getByTestId("basket").getByText("In the basket").click();
  await expect(row(/Rolled oats/).getByTestId("item-cost")).toHaveText(
    "ETB 107.50",
  );
  await expect(row(/Eat out/).getByTestId("item-cost")).toHaveCount(0);
  const s = await state(context);
  expect(s.unhandled).toEqual([]);
});

test("a region without prices shows no cost", async ({ page, context }) => {
  await signIn(context, { prices: { regionCode: "ET-DD" } });
  await page.goto(`/meal-plan/${ACTIVE_PLAN_ID}`);
  await expect(page.getByTestId("meal-plan-detail-page")).toBeVisible();
  await expect(page.getByRole("region", { name: "Plan cost" })).toHaveCount(0);
  await expect(page.getByTestId("day-cost")).toHaveCount(0);
  await expect(
    page.getByRole("region", { name: "Without a price" }),
  ).toHaveCount(0);

  await page.goto(`/shopping-lists/${LIST_ID}`);
  await expect(page.getByTestId("items-left")).toBeVisible();
  await expect(page.getByTestId("list-cost")).not.toContainText("To buy");
  await expect(page.getByTestId("item-cost")).toHaveCount(0);

  await page.goto(`/ingredients/${YOGURT_ID}`);
  const block = page.getByRole("region", { name: "Price" });
  await expect(block).toContainText("No price for your region yet.");
  await expect(
    block.getByRole("button", { name: "Report a wrong price" }),
  ).toBeVisible();
  const s = await state(context);
  expect(s.unhandled).toEqual([]);
});

test("switching region changes the currency shown", async ({
  page,
  context,
}) => {
  await signIn(context);
  // The settings page renders the same on the server and in the browser.
  const hydration: string[] = [];
  page.on("console", (message) => {
    if (message.type() === "error" && /hydrat/i.test(message.text()))
      hydration.push(message.text());
  });
  page.on("pageerror", (error) => {
    if (/hydrat/i.test(error.message)) hydration.push(error.message);
  });
  await page.goto(`/ingredients/${YOGURT_ID}`);
  await expect(page.getByRole("region", { name: "Price" })).toContainText(
    "ETB 180.00",
  );

  await page.goto("/profile/settings");
  const zone = page.getByLabel("Time zone");
  await expect(zone).toHaveText(/^UTC/);
  // The browser's own list arrives after hydration, with each zone's offset.
  // The long list filters as you type, and Escape leaves it unchanged.
  await zone.click();
  const zones = page.getByRole("listbox");
  await page.getByRole("combobox", { name: "Search time zone" }).fill("addis");
  await expect(zones.getByRole("option")).toHaveText([
    /^Africa\/Addis Ababa\s*GMT\+3$/,
  ]);
  await expect(
    page.getByRole("status").filter({ hasText: /^1 of \d+$/ }),
  ).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(zones).toHaveCount(0);
  await expect(zone).toBeFocused();
  await expect(zone).toHaveText(/^UTC/);

  const select = page.getByLabel("Price region");
  await expect(select).toHaveText(/^Addis Ababa\s*ETB$/);
  await select.click();
  await expect(page.getByRole("listbox").getByRole("option")).toHaveText([
    /^Addis Ababa\s*ETB$/,
    /^Dire Dawa\s*ETB$/,
    /^Nairobi\s*KES$/,
  ]);
  await page.keyboard.press("ArrowDown");
  await page.keyboard.press("ArrowDown");
  await page.keyboard.press("Enter");
  await expect(
    page.getByText("Prices now come from Nairobi, in KES"),
  ).toBeVisible();

  await page.goto(`/ingredients/${YOGURT_ID}`);
  await expect(page.getByRole("region", { name: "Price" })).toContainText(
    "KES 220.00 for 500 g",
  );
  const s = await state(context);
  expect(writesTo(s, /^\/api\/Users\/me$/).map((w) => w.body)).toEqual([
    { priceRegionCode: "KE-NBO" },
  ]);
  expect(hydration).toEqual([]);
  expect(s.unhandled).toEqual([]);
});

test("the prices console opens on the foods without a price, and one press fixes one", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin" });
  await page.goto("/admin/prices");
  const tabs = page.getByRole("navigation", { name: "Prices" });
  await expect(
    tabs.getByRole("link", { name: "Needs a price 1" }),
  ).toHaveAttribute("aria-current", "page");
  await expect(page.getByLabel("Region")).toHaveText(/^Addis Ababa\s*ETB$/);
  const foods = page.getByRole("region", { name: "Foods that need a price" });
  const rice = foods.getByRole("listitem", { name: "Brown rice" });
  await expect(rice).toContainText("5 meals in plans, 2 items on lists");
  const oats = foods.getByRole("listitem", {
    name: "Rolled oats",
    exact: true,
  });
  await expect(oats).toContainText("rough estimate ETB 250.00 per kg");
  await expect(oats).toContainText("Arada Mart · ETB 145.00 · 500 g");
  await page.screenshot({
    path: "test-results/admin-prices.png",
    fullPage: true,
  });

  // A shop's product: matching it stores its price, so the food leaves the list.
  await oats
    .getByRole("button", { name: "Use Quaker oats 500g for Rolled oats" })
    .click();
  await expect(
    page.getByText("Quaker oats 500g is Rolled oats. Its price is saved."),
  ).toBeVisible();
  await expect(oats).toHaveCount(0);
  await rice
    .getByRole("button", { name: "Use what people paid for Brown rice" })
    .click();
  await expect(
    page.getByText(
      "Every food that plans and lists use in Addis Ababa has a price.",
    ),
  ).toBeVisible();

  await tabs.getByRole("link", { name: "Price book" }).click();
  const book = page.getByRole("region", { name: "Price book" });
  await expect(
    book.getByRole("listitem", { name: "Rolled oats, ETB 145.00" }),
  ).toContainText("ETB 290.00 per kg");
  await expect(
    book.getByRole("listitem", { name: "Brown rice, ETB 118.50" }),
  ).toBeVisible();

  const s = await state(context);
  expect(
    writesTo(s, /^\/api\/admin\/prices\/aliases\//).map((w) => w.body),
  ).toEqual([{ foodId: OATS_ID, quantity: 500, unit: "g", ignored: false }]);
  expect(
    writesTo(s, /^\/api\/admin\/prices\/prices$/).map((w) => w.body),
  ).toEqual([
    expect.objectContaining({
      foodId: RICE_ID,
      regionCode: "ET-AA",
      price: 118.5,
      quantity: 1,
      unit: "kg",
      confidence: "Observed",
    }),
  ]);
  expect(s.unhandled).toEqual([]);
});

test("an administrator matches products by hand, ignores one, and takes a match back", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin", prices: { secondSuggestion: true } });
  await page.goto("/admin/prices?view=match");
  const products = page.getByRole("region", { name: "Products to match" });
  const oats = products.getByRole("listitem", { name: "Quaker oats 500g" });
  await expect(oats).toContainText("Arada Mart · ETB 145.00 · 500 g");
  await expect(
    oats.getByRole("link", { name: "Quaker oats 500g" }),
  ).toHaveAttribute(
    "href",
    "https://aradamart.net/product-page/quaker-oats-500g",
  );
  // The food Mizan suggests is one press.
  await oats
    .getByRole("button", { name: "Use Rolled oats for Quaker oats 500g" })
    .click();
  await expect(oats).toHaveCount(0);
  // And one press back, from the message.
  await page.getByRole("button", { name: "Undo" }).first().click();
  await expect(oats).toBeVisible();

  // A product with no suggestion asks for its food and how much one holds.
  const bag = products.getByRole("listitem", { name: "Reusable shopping bag" });
  await bag
    .getByRole("button", { name: "Choose a food for Reusable shopping bag" })
    .click();
  const form = page.getByRole("form", { name: "Match Reusable shopping bag" });
  await form.getByRole("button", { name: "Save" }).click();
  await expect(form.getByText("Choose a food")).toBeVisible();
  await form.getByRole("button", { name: "Cancel" }).click();
  await bag
    .getByRole("button", { name: "Not a food: Reusable shopping bag" })
    .click();
  await expect(bag).toHaveCount(0);

  // Everything whose name leaves no doubt goes at once, except a match that a person took back.
  await products
    .getByRole("button", { name: "Accept the clear matches" })
    .click();
  await expect(
    page.getByText("1 matched, 1 price saved, 1 still waiting"),
  ).toBeVisible();
  await expect(oats).toBeVisible();

  await products.getByRole("link", { name: "Matched by Mizan" }).click();
  const auto = products.getByRole("listitem", { name: "Greek yogurt 1kg" });
  await expect(auto).toContainText("Greek yogurt · price saved");
  await auto.getByRole("button", { name: "Undo Greek yogurt 1kg" }).click();
  await expect(auto).toHaveCount(0);
  await products.getByRole("link", { name: "Waiting" }).click();
  await expect(
    products.getByRole("listitem", { name: "Greek yogurt 1kg" }),
  ).toBeVisible();

  const s = await state(context);
  const undone = writesTo(s, /\/undo$/).map((w) => w.path);
  expect(undone).toEqual([
    `/api/admin/prices/aliases/${OATS_ALIAS_ID}/undo`,
    `/api/admin/prices/aliases/${YOGURT_ALIAS_ID}/undo`,
  ]);
  expect(
    writesTo(s, new RegExp(`/aliases/${BAG_ALIAS_ID}$`)).map((w) => w.body),
  ).toEqual([{ foodId: null, quantity: null, unit: null, ignored: true }]);
  expect(s.writes.every((w) => w.key)).toBe(true);
  expect(s.unhandled).toEqual([]);
});

test("a product can be pressed while the one before it is still leaving", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin", prices: { secondSuggestion: true } });
  await page.goto("/admin/prices?view=match");
  // Any row animation lasts far longer than the press below may take.
  await page.addStyleTag({
    content:
      "::view-transition-group(*), ::view-transition-old(*), ::view-transition-new(*) { animation-duration: 10s !important; }",
  });
  const products = page.getByRole("region", { name: "Products to match" });
  const oats = products.getByRole("listitem", { name: "Quaker oats 500g" });
  await oats
    .getByRole("button", { name: "Use Rolled oats for Quaker oats 500g" })
    .click();
  await expect(oats).toHaveCount(0);
  await products
    .getByRole("button", { name: "Choose a food for Reusable shopping bag" })
    .click({ timeout: 3_000 });
  await expect(
    page.getByRole("form", { name: "Match Reusable shopping bag" }),
  ).toBeVisible();
  expect((await state(context)).unhandled).toEqual([]);
});

test("an administrator adds a price by hand, deletes one, and imports the starter foods", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin" });
  await page.goto("/admin/prices?view=book");
  const book = page.getByRole("region", { name: "Price book" });
  await book.getByRole("button", { name: "New price" }).click();
  const form = page.getByRole("form", { name: "New price" });
  await form.getByRole("button", { name: "Save price" }).click();
  await expect(form.getByText("Choose a food")).toBeVisible();
  await form.getByRole("searchbox", { name: "Food" }).fill("oats");
  await form.getByRole("button", { name: "Add Rolled oats" }).click();
  await form.getByLabel("Price (ETB)").fill("260");
  await form.getByRole("button", { name: "Save price" }).click();
  const added = book.getByRole("listitem", { name: "Rolled oats, ETB 260.00" });
  await expect(added).toContainText("Observed");
  await added.getByRole("button", { name: /^Delete the price/ }).click();
  await page
    .getByRole("alertdialog", { name: "Delete this price of Rolled oats?" })
    .getByRole("button", { name: "Delete" })
    .click();
  await expect(added).toHaveCount(0);

  const button = page.getByRole("button", { name: "Import starter foods" });
  await button.click();
  const result = page.getByRole("status").filter({ hasText: "added" });
  await expect(result).toContainText("2 added, 3 already in the catalogue.");
  await expect(result).toContainText(STARTER_FOODS.join(", "));
  await button.click();
  await expect(result).toContainText("0 added, 5 already in the catalogue.");
  const s = await state(context);
  expect(writesTo(s, /import-starter-foods$/)).toHaveLength(2);
  expect(s.unhandled).toEqual([]);
});

test("an administrator opens a price report from the notifications", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin" });
  await page.goto("/notifications");
  const row = page.getByRole("button", {
    name: /Price report for Greek yogurt/,
  });
  await expect(row).toContainText("200 ETB for 500 g.");
  await expect(row).toContainText("(unread)");
  await row.click();

  await page.waitForURL(/\/admin\/prices\?view=reports$/);
  const reports = page.getByRole("region", { name: "Reports" });
  await expect(
    reports.getByRole("listitem", { name: "Report on Greek yogurt" }),
  ).toBeVisible();
  // A notification from before the views had addresses still lands there.
  await page.goto("/admin/prices#reports");
  await page.waitForURL(/\/admin\/prices\?view=reports$/);
  const s = await state(context);
  expect(writesTo(s, /^\/api\/Notifications\/[^/]+\/read$/)).toHaveLength(1);
  expect(s.unhandled).toEqual([]);
});

test("an administrator accepts a report", async ({ page, context }) => {
  await signIn(context, { role: "admin" });
  await page.goto("/admin/prices?view=reports");
  const reports = page.getByRole("region", { name: "Reports" });
  const report = reports.getByRole("listitem", {
    name: "Report on Greek yogurt",
  });
  await expect(report).toContainText(
    "Shown ETB 360.00 per kg · Suggested ETB 400.00 per kg",
  );
  await expect(report).toContainText("ETB 200.00 for 500 g");
  await expect(report).toContainText("Shola market price this week.");

  await report
    .getByRole("button", { name: "Accept the report on Greek yogurt" })
    .click();
  await expect(reports.getByText("No open reports.")).toBeVisible();

  await reports.getByRole("link", { name: "Accepted" }).click();
  await expect(page).toHaveURL(/status=Accepted/);
  await expect(
    reports.getByRole("listitem", { name: "Report on Greek yogurt" }),
  ).toContainText("Accepted");
  await expect(
    reports.getByRole("listitem", { name: "Report on Rolled oats" }),
  ).toBeVisible();

  const s = await state(context);
  const accepted = writesTo(s, /\/reports\/[^/]+\/accept$/);
  expect(accepted.map((w) => w.path)).toEqual([
    `/api/admin/prices/reports/${OPEN_REPORT_ID}/accept`,
  ]);
  expect(accepted[0].key).toBeTruthy();
  expect(s.unhandled).toEqual([]);
});

test("Run now starts a source, and says why it cannot when the worker is missing", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin" });
  await page.goto("/admin/prices?view=sources");
  const sources = page.getByRole("region", { name: "Sources" });
  await expect(
    sources.getByRole("listitem", { name: "Asbeza, ET-AA" }),
  ).toContainText("The store renders prices in the browser");
  const arada = sources.getByRole("listitem", { name: "Arada Mart, ET-AA" });
  await expect(arada).toContainText("succeeded, 312 prices");
  const run = arada.getByRole("button", { name: "Run Arada Mart now" });
  await run.click();
  await expect(arada.getByRole("status")).toContainText("Run started.");
  expect(writesTo(await state(context), /\/run$/)[0].key).toBeTruthy();

  // A shop Mizan can already read is one press to add.
  await sources.getByRole("button", { name: "Add Target, KE-NBO" }).click();
  await expect(
    sources.getByRole("listitem", { name: "Target, KE-NBO" }),
  ).toBeVisible();
  expect((await state(context)).unhandled).toEqual([]);

  for (const [runOutcome, reason] of [
    ["unconfigured", "Set Prices:WorkerUrl on the API"],
    ["unreachable", "The prices worker did not answer."],
  ] as const) {
    await signIn(context, { role: "admin", prices: { runOutcome } });
    await page.reload();
    await expect(sources).toContainText(reason);
    await expect(run).toBeDisabled();
    await expect(run).toHaveAccessibleDescription(new RegExp(reason));
    expect((await state(context)).unhandled).toEqual([]);
  }
});

test("the admin prices page and the food page fit a phone", async ({
  page,
  context,
}) => {
  await signIn(context, { role: "admin" });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/admin/prices");
  await expect(page.getByTestId("admin-prices-page")).toBeVisible();
  await noOverflow(page);
  await page
    .getByRole("button", { name: "Enter a price for Brown rice" })
    .click();
  await expect(
    page.getByRole("form", { name: "Price for Brown rice" }),
  ).toBeVisible();
  await noOverflow(page);
  await page.screenshot({
    path: "test-results/admin-prices-phone.png",
    fullPage: true,
  });
  for (const view of ["match", "book", "sources", "reports"]) {
    await page.goto(`/admin/prices?view=${view}`);
    await expect(page.getByTestId("admin-prices-page")).toBeVisible();
    await noOverflow(page);
    await bigEnough(page, "admin-prices-page");
    await page.screenshot({
      path: `test-results/admin-prices-${view}-phone.png`,
      fullPage: true,
    });
  }

  await page.goto(`/ingredients/${OATS_ID}`);
  const block = page.getByRole("region", { name: "Price" });
  await expect(block).toContainText("Estimated, a rough guess");
  await noOverflow(page);
  await block.getByRole("button", { name: "Report a wrong price" }).click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await noOverflow(page);
  const s = await state(context);
  expect(s.unhandled).toEqual([]);
});
