import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

type State = {
  writes: { path: string; body: Record<string, unknown> }[];
  unhandled: string[];
};

async function signIn(context: BrowserContext, unread: number) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: { unread, aiPlanning: { consented: true } },
  });
  expect(result.ok()).toBeTruthy();
}
async function state(context: BrowserContext) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json() as Promise<State>;
}
const writesTo = (s: State, path: RegExp) =>
  s.writes.filter((w) => path.test(w.path));
const bell = (page: Page) =>
  page.getByRole("button", { name: /^Notifications/ });

test.afterEach(async ({ context }) => {
  expect((await state(context)).unhandled).toEqual([]);
});

test("a person opens notifications from the bell and reads one", async ({
  context,
  page,
}) => {
  await signIn(context, 2);
  await page.goto("/today");
  await expect(bell(page)).toHaveAccessibleName("Notifications, 2 unread");
  await expect(bell(page)).toHaveAttribute("aria-expanded", "false");
  await expect(bell(page)).toHaveAttribute(
    "aria-controls",
    "notifications-panel",
  );
  await bell(page).click();

  const panel = page.getByRole("complementary", { name: "Notifications" });
  await expect(bell(page)).toHaveAttribute("aria-expanded", "true");
  await expect(panel.getByText("2 unread")).toBeVisible();
  const newest = panel.getByRole("button", { name: /Achievement 2 unlocked/ });
  await expect(newest).toContainText("(unread)");
  await expect(newest).toBeFocused();
  await expect(
    panel.getByRole("button", { name: /You joined the Abebe household/ }),
  ).not.toContainText("(unread)");

  await newest.click();
  await expect(newest).not.toContainText("(unread)");
  await expect(panel.getByText("1 unread")).toBeVisible();
  await expect(bell(page)).toHaveAccessibleName("Notifications, 1 unread");
  expect(
    writesTo(await state(context), /^\/api\/Notifications\/[^/]+\/read$/),
  ).toHaveLength(1);
});

test("mark all read clears the count and the bell", async ({
  context,
  page,
}) => {
  await signIn(context, 3);
  await page.goto("/today");
  await bell(page).click();
  const panel = page.getByRole("complementary", { name: "Notifications" });
  await panel.getByRole("button", { name: "Mark all read" }).click();

  await expect(panel.getByText("All read")).toBeVisible();
  await expect(
    panel.getByRole("button", { name: "Mark all read" }),
  ).toHaveCount(0);
  await expect(panel.getByText("(unread)")).toHaveCount(0);
  await expect(bell(page)).toHaveAccessibleName("Notifications");
  expect(
    writesTo(await state(context), /^\/api\/Notifications\/read-all$/),
  ).toHaveLength(1);
});

test("Escape closes the panel and returns focus to the bell", async ({
  context,
  page,
}) => {
  await signIn(context, 1);
  await page.goto("/today");
  await bell(page).click();
  const panel = page.getByRole("complementary", { name: "Notifications" });
  await expect(
    panel.getByRole("button", { name: /Achievement 1/ }),
  ).toBeFocused();

  await page.keyboard.press("Escape");
  await expect(panel).toBeHidden();
  await expect(bell(page)).toBeFocused();
  await expect(bell(page)).toHaveAttribute("aria-expanded", "false");
});

test("an empty inbox says what will arrive there", async ({
  context,
  page,
}) => {
  await signIn(context, 0);
  await page.goto("/today");
  await bell(page).click();
  const panel = page.getByRole("complementary", { name: "Notifications" });
  await expect(
    panel.getByText(
      "Achievements, coach messages and household invites will land here.",
    ),
  ).toBeVisible();
  await expect(
    panel.getByRole("button", { name: "Close notifications" }),
  ).toBeFocused();
});

test("the /notifications link opens the panel over Today", async ({
  context,
  page,
}) => {
  await signIn(context, 1);
  await page.goto("/notifications");
  await page.waitForURL(/\/today$/);
  const panel = page.getByRole("complementary", { name: "Notifications" });
  await expect(
    panel.getByRole("button", { name: /Achievement 1/ }),
  ).toBeVisible();
  await expect(bell(page)).toHaveAttribute("aria-expanded", "true");
});

test("opening the assistant closes notifications, and the other way round", async ({
  context,
  page,
}) => {
  await signIn(context, 1);
  await page.goto("/today");
  await bell(page).click();
  const notifications = page.getByRole("complementary", {
    name: "Notifications",
  });
  await expect(notifications).toBeVisible();

  await page.getByRole("button", { name: "Ask Mizan" }).click();
  const assistant = page.getByRole("complementary", {
    name: "Mizan assistant",
  });
  await expect(assistant).toBeVisible();
  await expect(notifications).toBeHidden();
  await expect(bell(page)).toHaveAttribute("aria-expanded", "false");

  await bell(page).click();
  await expect(notifications).toBeVisible();
  await expect(assistant).toBeHidden();
});

test("on a phone the notifications are a sheet that holds focus", async ({
  context,
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await signIn(context, 1);
  await page.goto("/today");
  await bell(page).click();

  const sheet = page.getByRole("dialog", { name: "Notifications" });
  await expect(sheet).toBeVisible();
  const box = await sheet.boundingBox();
  expect(box?.width).toBe(360);
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  const row = sheet.getByRole("button", { name: /Achievement 1/ });
  await expect(row).toBeFocused();

  // Tab stays inside the sheet.
  for (let step = 0; step < 4; step += 1) await page.keyboard.press("Tab");
  expect(
    await page.evaluate(
      () => !!document.activeElement?.closest("#notifications-panel"),
    ),
  ).toBe(true);

  await sheet.getByRole("button", { name: "Close notifications" }).click();
  await expect(sheet).toBeHidden();
  await expect(bell(page)).toBeFocused();
});

test("on a tablet the notifications are a drawer over the page, which keeps its width", async ({
  context,
  page,
}) => {
  await page.setViewportSize({ width: 775, height: 900 });
  await signIn(context, 1);
  await page.goto("/today");
  const main = page.locator("#app-content");
  const before = (await main.boundingBox())?.width;
  const ask = page.getByRole("button", { name: "Ask Mizan" });
  expect((await ask.boundingBox())?.height).toBeLessThanOrEqual(44);

  await bell(page).click();
  const drawer = page.getByRole("dialog", { name: "Notifications" });
  await expect(drawer).toBeVisible();
  await expect(
    drawer.getByRole("button", { name: /Achievement 1/ }),
  ).toBeFocused();
  // The drawer slides in, so its edge settles on the viewport's within a subpixel.
  await expect
    .poll(async () => {
      const box = await drawer.boundingBox();
      return Math.round((box?.x ?? 0) + (box?.width ?? 0));
    })
    .toBe(775);
  expect((await drawer.boundingBox())?.width).toBe(420);
  expect((await main.boundingBox())?.width).toBe(before);
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);

  await page.keyboard.press("Escape");
  await expect(drawer).toBeHidden();
  await expect(bell(page)).toBeFocused();
});

test("a badge takes two lines, those of one day share a row, and other notices keep their facts and actions", async ({
  context,
  page,
}) => {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: { card: true, aiPlanning: { consented: true } },
  });
  expect(result.ok()).toBeTruthy();
  await page.goto("/today");
  await bell(page).click();

  const panel = page.getByRole("complementary", { name: "Notifications" });
  const row = (text: string) =>
    panel.getByRole("listitem").filter({ hasText: text });
  const goal = row("You reached your target weight");
  await expect(goal).toContainText("Target 75 kg");
  await expect(goal.getByRole("button", { name: "Open goal" })).toBeVisible();

  const badge = row("First Meal");
  await expect(badge.locator("img")).toHaveAttribute(
    "src",
    "/badges/128/achievement-first-meal.png",
  );
  await expect(badge).toContainText("Log your first meal · +10");
  await expect(badge).not.toContainText("Nutrition");
  await expect(badge.getByRole("button")).toHaveCount(1);

  const day = row("2 badges earned");
  await expect(day).toContainText("Gold Badge, Century Club");
  await day.getByRole("button").click();
  await expect(page).toHaveURL(/\/achievements$/);
  expect(
    writesTo(await state(context), /^\/api\/Notifications\/[^/]+\/read$/),
  ).toHaveLength(2);

  await badge.getByRole("button").click();
  await expect(page).toHaveURL(/\/achievements\?badge=first-meal$/);
});

test("a coach's message leads to the conversation, and is read there", async ({
  context,
  page,
}) => {
  await context.request.post(`${apiURL}/__fixture/session`, {
    data: { coached: true, aiPlanning: { consented: true } },
  });
  await page.goto("/today");
  await expect(bell(page)).toHaveAccessibleName("Notifications, 1 unread");
  await bell(page).click();
  const panel = page.getByRole("complementary", { name: "Notifications" });
  const notice = panel.getByRole("listitem").filter({
    hasText: "Hana sent you a message",
  });
  await expect(notice).toContainText("How was the long run?");
  await notice.getByRole("button", { name: /^Hana sent/ }).click();

  await expect(page).toHaveURL(/\/messaging\?with=hana$/);
  await expect(page.getByText("How was the long run?").first()).toBeVisible();
  await expect
    .poll(async () => writesTo(await state(context), /\/look$/).length)
    .toBeGreaterThan(0);
  await page.reload();
  await expect(bell(page)).toHaveAccessibleName("Notifications");
});
