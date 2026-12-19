import { expect, test, type BrowserContext, type Page } from "@playwright/test";
import {
  ACTIVE_PLAN_ID,
  LIST_ID,
  type PlanningOptions,
} from "./fixture-planning";
import type { TelegramOpening, TelegramOutcome } from "./fixture-tg";

/**
 * The Telegram Mini App: the bot's Open buttons land on /tg pages, which sign
 * in from Telegram's initData through the bot service (played by the fixture)
 * and show the plan day or the list without the app's shell.
 */
const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const TELEGRAM_SCRIPT = "https://telegram.org/js/telegram-web-app.js";

type State = {
  unhandled: string[];
  writes: { path: string; body: Record<string, unknown> }[];
};
type Opening = { initData: string; token: string; hash: string };

type MainButtonState = {
  text: string;
  visible: boolean;
  active: boolean;
  progress: boolean;
};

/**
 * What Telegram's WebView provides: window.Telegram.WebApp with the signed
 * initData, the main button and the back arrow. The real script is answered with nothing, so
 * no test reaches telegram.org; `__telegram` records what the page asked of
 * Telegram and presses the main button the way Telegram would.
 */
async function openTelegram(
  page: Page,
  context: BrowserContext,
  outcome: TelegramOutcome,
  {
    inTelegram = true,
    planning,
  }: { inTelegram?: boolean; planning?: PlanningOptions } = {},
): Promise<Opening> {
  const result = await context.request.post(`${apiURL}/__fixture/telegram`, {
    data: { outcome, session: planning ? { planning } : undefined },
  });
  expect(result.ok()).toBeTruthy();
  const { initData, token } = (await result.json()) as {
    initData: string;
    token: string;
  };
  await context.route(TELEGRAM_SCRIPT, (route) =>
    route.fulfill({ contentType: "application/javascript", body: "" }),
  );
  await page.addInitScript(
    ({ initData }) => {
      const calls: string[] = [];
      const opened: string[] = [];
      const handlers = new Set<() => void>();
      const mainButton = {
        text: "",
        visible: false,
        active: true,
        progress: false,
      };
      const MainButton = {
        setText: (text: string) => ((mainButton.text = text), MainButton),
        show: () => ((mainButton.visible = true), MainButton),
        hide: () => ((mainButton.visible = false), MainButton),
        enable: () => ((mainButton.active = true), MainButton),
        disable: () => ((mainButton.active = false), MainButton),
        showProgress: () => ((mainButton.progress = true), MainButton),
        hideProgress: () => ((mainButton.progress = false), MainButton),
        onClick: (handler: () => void) => (handlers.add(handler), MainButton),
        offClick: (handler: () => void) => (
          handlers.delete(handler),
          MainButton
        ),
      };
      const backHandlers = new Set<() => void>();
      const backButton = { visible: false };
      const BackButton = {
        show: () => ((backButton.visible = true), BackButton),
        hide: () => ((backButton.visible = false), BackButton),
        onClick: (handler: () => void) => (
          backHandlers.add(handler),
          BackButton
        ),
        offClick: (handler: () => void) => (
          backHandlers.delete(handler),
          BackButton
        ),
      };
      Object.assign(window, {
        __telegram: {
          calls,
          opened,
          mainButton,
          backButton,
          pressBackButton: () => {
            if (!backButton.visible) return false;
            backHandlers.forEach((handler) => handler());
            return true;
          },
          // Telegram calls the handlers only for a visible, active button.
          pressMainButton: () => {
            if (!mainButton.visible || !mainButton.active) return false;
            handlers.forEach((handler) => handler());
            return true;
          },
        },
        Telegram: {
          WebApp: {
            initData,
            colorScheme: "light",
            themeParams: { bg_color: "#ffffff", text_color: "#000000" },
            ready: () => calls.push("ready"),
            expand: () => calls.push("expand"),
            openLink: (url: string) => opened.push(url),
            MainButton,
            BackButton,
          },
        },
      });
    },
    { initData: inTelegram ? initData : "" },
  );
  return {
    initData,
    token,
    hash: new URLSearchParams(initData).get("hash")!,
  };
}

async function state(context: BrowserContext, opening: Opening) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`, {
      headers: { cookie: `mizan_session=${opening.token}` },
    })
  ).json() as Promise<State>;
}
async function exchanges(context: BrowserContext, opening: Opening) {
  const result = await context.request.get(
    `${apiURL}/__fixture/telegram?hash=${opening.hash}`,
  );
  return ((await result.json()) as TelegramOpening).exchanges;
}
async function telegramCalls(page: Page) {
  return page.evaluate(
    () =>
      (
        window as unknown as {
          __telegram: { calls: string[]; opened: string[] };
        }
      ).__telegram,
  );
}
type TelegramWindow = {
  __telegram: { mainButton: MainButtonState; pressMainButton(): boolean };
};
async function mainButton(page: Page) {
  return page.evaluate(() => ({
    ...(window as unknown as TelegramWindow).__telegram.mainButton,
  }));
}
async function pressMainButton(page: Page) {
  expect(
    await page.evaluate(() =>
      (window as unknown as TelegramWindow).__telegram.pressMainButton(),
    ),
  ).toBe(true);
}
async function noOverflow(page: Page) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
}
async function sessionCookie(context: BrowserContext) {
  return (await context.cookies()).find(
    (cookie) => cookie.name === "mizan_session",
  )?.value;
}
const tomorrow = () => {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
};

test("a person opens the plan day from the bot's button and logs an entry", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  // The /plan tomorrow card's Open button.
  const response = await page.goto(
    `/tg/plan?planId=${ACTIVE_PLAN_ID}&day=${tomorrow()}`,
  );
  expect(response?.status()).toBe(200);
  expect(new URL(page.url()).pathname).toBe("/tg/plan");

  await expect(
    page.getByRole("heading", { name: "Steady week" }),
  ).toBeVisible();
  await expect(page.getByRole("navigation")).toHaveCount(0);
  await expect(page.getByRole("link", { name: "Meal plans" })).toHaveCount(0);
  await expect(page.getByRole("tab", { name: /, today$/ })).toHaveAttribute(
    "aria-selected",
    "false",
  );
  const panel = page.getByRole("tabpanel");
  await expect(panel).toContainText("Rolled oats");
  await panel.getByRole("button", { name: "Log Rolled oats" }).click();
  await expect(panel.getByLabel("Rolled oats logged")).toBeVisible();

  expect(await sessionCookie(context)).toBe(opening.token);
  expect(await exchanges(context, opening)).toEqual([
    { initData: opening.initData, authorization: null },
  ]);
  expect((await telegramCalls(page)).calls).toEqual(["ready", "expand"]);
  const s = await state(context, opening);
  const logs = s.writes.filter((write) =>
    /\/entries\/[^/]+\/log$/.test(write.path),
  );
  expect(logs).toHaveLength(1);
  expect(logs[0].path).toBe(
    `/api/MealPlans/${ACTIVE_PLAN_ID}/entries/e2000004-0000-4000-8000-000000000004/log`,
  );
  expect(s.unhandled).toEqual([]);
});

test("a person opens the shopping list from the bot's button and ticks an item", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  await page.goto(`/tg/shopping-list?listId=${LIST_ID}`);
  const list = page.getByTestId("shopping-list-page");
  await expect(list).toHaveAttribute("data-hydrated", "true");
  await expect(
    page.getByRole("heading", { name: "Steady week shopping" }),
  ).toBeVisible();
  await expect(page.getByRole("button", { name: "Delete list" })).toHaveCount(
    0,
  );
  const before = await page.getByTestId("items-left").textContent();

  // A ticked item moves to the basket at the end of the list.
  await page.getByRole("checkbox", { name: "Greek yogurt" }).click();
  await expect(page.getByTestId("basket")).toContainText("Greek yogurt");
  await expect(page.getByTestId("items-left")).not.toHaveText(before ?? "");

  const s = await state(context, opening);
  const toggles = s.writes.filter((write) => write.path.endsWith("/toggle"));
  expect(toggles).toHaveLength(1);
  expect(toggles[0].body).toEqual({ isChecked: true });
  expect(s.unhandled).toEqual([]);
});

test("a person makes the day's shopping list from Telegram's main button", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  await page.goto(`/tg/plan?planId=${ACTIVE_PLAN_ID}`);
  await expect(
    page.getByRole("heading", { name: "Steady week" }),
  ).toBeVisible();
  await expect
    .poll(() => mainButton(page))
    .toEqual({
      text: "Update shopping list",
      visible: true,
      active: true,
      progress: false,
    });

  await pressMainButton(page);
  await page.waitForURL(/\/tg\/shopping-list\?list=/);
  await expect(
    page.getByRole("heading", { name: "Steady week shopping" }),
  ).toBeVisible();

  const s = await state(context, opening);
  const made = s.writes.filter(
    (write) => write.path === `/api/MealPlans/${ACTIVE_PLAN_ID}/shopping-list`,
  );
  expect(made).toHaveLength(1);
  // The plan already has a list, so the list is updated in place and keeps its ticks.
  expect(made[0].body).toEqual({ name: null, replaceListId: LIST_ID });
  expect(s.unhandled).toEqual([]);
});

test("a person clears the ticked items from Telegram's main button", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  await page.goto(`/tg/shopping-list?listId=${LIST_ID}`);
  await expect(page.getByTestId("shopping-list-page")).toHaveAttribute(
    "data-hydrated",
    "true",
  );
  await page.getByTestId("basket").getByText("In the basket").click();
  await expect(
    page.getByRole("checkbox", { name: "Rolled oats" }),
  ).toBeChecked();
  await expect
    .poll(() => mainButton(page))
    .toMatchObject({ text: "Clear basket", visible: true, active: true });

  await pressMainButton(page);
  await page
    .getByRole("alertdialog", { name: "Clear the basket?" })
    .getByRole("button", { name: "Clear the basket" })
    .click();
  await expect(page.getByRole("checkbox", { name: "Rolled oats" })).toHaveCount(
    0,
  );
  // Nothing is ticked any more, so the button goes away.
  await expect.poll(async () => (await mainButton(page)).visible).toBe(false);

  const s = await state(context, opening);
  const cleared = s.writes.filter((write) =>
    write.path.endsWith("/clear-checked"),
  );
  expect(cleared.map((write) => write.path)).toEqual([
    `/api/ShoppingLists/${LIST_ID}/clear-checked`,
  ]);
  expect(s.unhandled).toEqual([]);
});

test("the shopping list button without a list opens the newest list", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in", {
    planning: { olderList: true },
  });
  await page.goto("/tg/shopping-list");
  const list = page.getByTestId("shopping-list-page");
  await expect(list).toHaveAttribute("data-hydrated", "true");
  await expect(
    page.getByRole("heading", { name: "Steady week shopping" }),
  ).toBeVisible();
  await expect(page.getByText("Brown rice")).toHaveCount(0);

  // A ticked item moves to the basket at the end of the list.
  await page.getByRole("checkbox", { name: "Greek yogurt" }).click();
  await expect(page.getByTestId("basket")).toContainText("Greek yogurt");

  const s = await state(context, opening);
  const toggles = s.writes.filter((write) => write.path.endsWith("/toggle"));
  expect(toggles.map(({ path, body }) => ({ path, body }))).toEqual([
    {
      path: "/api/ShoppingLists/items/i1000000-0000-4000-8000-000000000001/toggle",
      body: { isChecked: true },
    },
  ]);
  expect(s.unhandled).toEqual([]);
});

test("a person without a shopping list is told so", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in", {
    planning: { none: true },
  });
  await page.goto("/tg/shopping-list");
  await expect(page.getByText("No shopping list yet.")).toBeVisible();
  await expect(
    page.getByRole("link", { name: "Shopping lists" }),
  ).toHaveAttribute("href", "/meal-plan/shopping-list");
  expect((await mainButton(page)).visible).toBe(false);
  const s = await state(context, opening);
  expect(s.writes).toEqual([]);
  expect(s.unhandled).toEqual([]);
});

test("a chat that is not linked is told to link the account", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "not_linked");
  await page.goto(`/tg/plan?planId=${ACTIVE_PLAN_ID}`);
  await expect(
    page.getByText("Link your Telegram account first."),
  ).toBeVisible();
  await page.getByRole("button", { name: "Link account" }).click();
  expect((await telegramCalls(page)).opened).toEqual([
    `${new URL(page.url()).origin}/profile/settings/telegram`,
  ]);
  expect(await sessionCookie(context)).toBeUndefined();
  expect(await exchanges(context, opening)).toHaveLength(1);
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test("a Free account is shown the upgrade", async ({ page, context }) => {
  const opening = await openTelegram(page, context, "upgrade_required");
  await page.goto(`/tg/shopping-list?listId=${LIST_ID}`);
  await expect(
    page.getByText("The Telegram bot is part of Mizan Pro."),
  ).toBeVisible();
  await page.getByRole("button", { name: "Upgrade to Pro" }).click();
  expect((await telegramCalls(page)).opened).toEqual([
    `${new URL(page.url()).origin}/billing`,
  ]);
  expect(await sessionCookie(context)).toBeUndefined();
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test("a stale opening shows the bot service's reason", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "invalid_init_data");
  await page.goto("/tg/plan");
  await expect(
    page.getByText("initData has expired; open the Mini App again."),
  ).toBeVisible();
  expect(await sessionCookie(context)).toBeUndefined();
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test("the page opened outside Telegram says to open it from the bot", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in", {
    inTelegram: false,
  });
  const response = await page.goto(`/tg/plan?planId=${ACTIVE_PLAN_ID}`);
  // Signed out and still here: the Mini App signs itself in.
  expect(new URL(page.url()).pathname).toBe("/tg/plan");
  expect(response?.headers()["x-frame-options"]).toBeUndefined();
  expect(response?.headers()["content-security-policy"]).toContain(
    "https://web.telegram.org",
  );
  await expect(
    page.getByText("Open this page from the Telegram bot."),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Open Mizan" })).toHaveAttribute(
    "href",
    "/today",
  );
  expect(await exchanges(context, opening)).toEqual([]);
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test("a person opens the Mini App home and sees today, the next planned meal and the list", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  await page.goto("/tg");
  const home = page.getByTestId("tg-home");
  await expect(home.getByRole("heading", { level: 1 })).toHaveText(/^Hi /);
  await expect(home.getByRole("region", { name: "Today" })).toContainText(
    /kcal (left |over )?of 2,200/,
  );
  const next = home.getByRole("region", { name: "Next on your plan" });
  await expect(next).toBeVisible();
  await expect(
    home.getByRole("link", { name: /Today's plan/ }),
  ).toHaveAttribute("href", "/tg/plan");
  await expect(
    home.getByRole("link", { name: /Shopping list/ }),
  ).toHaveAttribute("href", "/tg/shopping-list");
  await expect(home.getByRole("link", { name: /Shopping list/ })).toContainText(
    /\d+ items? · \d+ ticked/,
  );
  // Every link stays inside the Mini App; the full app opens in the browser.
  for (const href of await home
    .getByRole("link")
    .evaluateAll((links) => links.map((link) => link.getAttribute("href"))))
    expect(href).toMatch(/^\/tg(\/|$)/);
  await page.setViewportSize({ width: 360, height: 780 });
  await noOverflow(page);
  await home.getByRole("button", { name: "Open in browser" }).click();
  expect((await telegramCalls(page)).opened).toEqual([
    expect.stringMatching(/\/today$/),
  ]);

  // Log the next planned meal from the home.
  await next.getByRole("button", { name: /^Log / }).click();
  await expect(
    home.getByRole("status").filter({ hasText: "logged." }),
  ).toBeVisible();
  const s = await state(context, opening);
  expect(
    s.writes.filter((write) => /\/entries\/[^/]+\/log$/.test(write.path)),
  ).toHaveLength(1);

  expect(await mainButton(page)).toMatchObject({
    text: "Log a meal",
    visible: true,
  });
  await pressMainButton(page);
  await page.waitForURL(/\/tg\/log$/);
  await expect(page.getByRole("heading", { name: "Log a meal" })).toBeVisible();
  // The page renders at once now that the session is settled; the home hides the button as it goes.
  await expect.poll(async () => (await mainButton(page)).visible).toBe(false);

  // Telegram's back arrow leads home, and is gone there.
  expect(
    await page.evaluate(() =>
      (
        window as unknown as { __telegram: { pressBackButton(): boolean } }
      ).__telegram.pressBackButton(),
    ),
  ).toBe(true);
  await page.waitForURL(/\/tg$/);
  await expect(page.getByTestId("tg-home")).toBeVisible();
  await expect
    .poll(() =>
      page.evaluate(
        () =>
          (
            window as unknown as {
              __telegram: { backButton: { visible: boolean } };
            }
          ).__telegram.backButton.visible,
      ),
    )
    .toBe(false);
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test("a /tg link that leads nowhere says so and goes back home", async ({
  page,
  context,
}) => {
  const opening = await openTelegram(page, context, "signed_in");
  const response = await page.goto("/tg/no-such-page");
  expect(response?.status()).toBe(404);
  const missing = page.getByTestId("tg-not-found");
  await expect(missing).toContainText("This page is not in the Mini App.");
  await missing.getByRole("link", { name: "Back to today" }).click();
  await page.waitForURL(/\/tg$/);
  await expect(page.getByTestId("tg-home")).toBeVisible();
  expect((await state(context, opening)).unhandled).toEqual([]);
});

test.describe("on a phone", () => {
  test.use({ viewport: { width: 390, height: 844 } });

  test("today's plan fits the screen without the shell", async ({
    page,
    context,
  }) => {
    const opening = await openTelegram(page, context, "signed_in");
    await page.goto("/tg/plan");
    await expect(
      page.getByRole("heading", { name: "Steady week" }),
    ).toBeVisible();
    await expect(page.getByRole("tab", { name: /, today$/ })).toHaveAttribute(
      "aria-selected",
      "true",
    );
    // The first entry's Log button is on the first screen.
    await expect(
      page.getByRole("tabpanel").getByRole("button", { name: /^Log / }).first(),
    ).toBeInViewport();
    await noOverflow(page);
    await page.screenshot({
      path: "test-results/ui/tg-plan-mobile.png",
      fullPage: true,
    });
    expect((await state(context, opening)).unhandled).toEqual([]);
  });
});
