import { chromium, expect } from "@playwright/test";
import { mkdir, stat } from "node:fs/promises";
import { resolve } from "node:path";

const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? "http://localhost:3100";
const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const matrix = process.argv.includes("--matrix");
type Capture = {
  route: string;
  name?: string;
  mobile?: boolean;
  dark?: boolean;
  empty?: boolean;
  dialog?: "meal" | "measurement";
  workout?: boolean;
  admin?: boolean;
  /** A 1900 by 930 window, like a laptop browser with its bookmarks bar. */
  wide?: boolean;
  /** Opens the search panel (Ctrl K) before the picture. */
  palette?: boolean;
};
const captures: Capture[] = matrix
  ? [
      { route: "/today", name: "today-desktop" },
      { route: "/today", name: "today-mobile", mobile: true },
      {
        route: "/today",
        name: "today-mobile-empty",
        mobile: true,
        empty: true,
      },
      { route: "/today", name: "today-desktop-dark", dark: true },
      { route: "/history", name: "history-desktop" },
      { route: "/history", name: "history-mobile", mobile: true },
      { route: "/progress", name: "progress-desktop" },
      { route: "/progress", name: "progress-mobile", mobile: true },
      { route: "/more", name: "more-desktop" },
      { route: "/more", name: "more-mobile", mobile: true },
      { route: "/recipes", name: "recipes-desktop" },
      { route: "/recipes", name: "recipes-mobile", mobile: true },
      {
        route: "/recipes/33333333-3333-4333-8333-333333333333",
        name: "recipe-desktop",
      },
      {
        route: "/recipes/33333333-3333-4333-8333-333333333333",
        name: "recipe-mobile",
        mobile: true,
      },
      { route: "/body-measurements", name: "body-mobile", mobile: true },
      { route: "/meal-plan", name: "meal-plans-mobile", mobile: true },
      { route: "/exercises", name: "exercises-mobile", mobile: true },
      { route: "/achievements", name: "achievements-mobile", mobile: true },
      { route: "/profile", name: "profile-mobile", mobile: true },
      // v4 screens (#311)
      { route: "/", name: "landing-mobile", mobile: true },
      { route: "/login", name: "login-desktop" },
      { route: "/login", name: "login-mobile-dark", mobile: true, dark: true },
      { route: "/goal", name: "goal-desktop" },
      { route: "/goal", name: "goal-mobile", mobile: true },
      { route: "/body-measurements", name: "body-desktop" },
      { route: "/meal-plan", name: "meal-plans-desktop" },
      { route: "/shopping-lists", name: "shopping-lists-mobile", mobile: true },
      { route: "/profile/settings", name: "settings-mobile", mobile: true },
      { route: "/profile/settings", name: "settings-desktop-dark", dark: true },
      { route: "/trainers", name: "coaching-mobile", mobile: true },
      { route: "/billing", name: "billing-desktop" },
      { route: "/achievements", name: "achievements-desktop-dark", dark: true },
      {
        route: "/history",
        name: "history-mobile-empty",
        mobile: true,
        empty: true,
      },
      {
        route: "/progress",
        name: "progress-mobile-dark",
        mobile: true,
        dark: true,
      },
      { route: "/today", name: "meal-desktop", dialog: "meal" },
      { route: "/today", name: "meal-mobile", mobile: true, dialog: "meal" },
      {
        route: "/today",
        name: "measurement-mobile",
        mobile: true,
        dialog: "measurement",
      },
      { route: "/today", name: "measurement-desktop", dialog: "measurement" },
      { route: "/workout/active", name: "workout-desktop", workout: true },
      {
        route: "/workout/active",
        name: "workout-mobile",
        mobile: true,
        workout: true,
      },
      // Wide desktop in dark, as on a laptop (#326, #327).
      {
        route: "/profile",
        name: "palette-wide-dark",
        wide: true,
        dark: true,
        palette: true,
      },
      { route: "/today", name: "palette-mobile", mobile: true, palette: true },
      { route: "/profile", name: "profile-wide-dark", wide: true, dark: true },
      { route: "/more", name: "more-wide-dark", wide: true, dark: true },
      { route: "/today", name: "today-wide-dark", wide: true, dark: true },
      {
        route: "/meal-plan",
        name: "meal-plans-wide-dark",
        wide: true,
        dark: true,
      },
      {
        route: "/shopping-lists",
        name: "shopping-lists-wide-dark",
        wide: true,
        dark: true,
      },
      { route: "/recipes", name: "recipes-wide-dark", wide: true, dark: true },
    ]
  : [
      {
        route: process.argv[2] ?? "/today",
        mobile: process.argv.includes("--mobile"),
        dark: process.argv.includes("--dark"),
        empty: process.argv.includes("--empty"),
        admin: process.argv.includes("--admin"),
        wide: process.argv.includes("--wide"),
        palette: process.argv.includes("--palette"),
      },
    ];
// CAPTURE_ONLY=wide takes only the captures whose name holds that text.
const only = process.env.CAPTURE_ONLY;
const selected = only
  ? captures.filter((capture) => capture.name?.includes(only))
  : captures;
const browser = await chromium.launch();
const output = resolve(
  process.env.CAPTURE_OUTPUT ??
    (matrix ? "../.impeccable/review" : "test-results/ui"),
);
if (!(await stat(output).catch(() => null))?.isDirectory()) {
  await mkdir(output, { recursive: true });
}
const failures: string[] = [];
for (const capture of selected) {
  const viewport = capture.mobile
    ? { width: 390, height: 844 }
    : capture.wide
      ? { width: 1900, height: 930 }
      : { width: 1440, height: 1000 };
  const context = await browser.newContext({
    baseURL,
    viewport,
    colorScheme: capture.dark ? "dark" : "light",
    timezoneId: "UTC",
  });
  await context.request.post(`${apiURL}/__fixture/session`, {
    data: {
      empty: capture.empty,
      role: capture.admin ? "admin" : undefined,
    },
  });
  const page = await context.newPage();
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await page.goto(capture.route, {
    waitUntil: "networkidle",
    timeout: 120_000,
  });
  await expect(
    page.getByRole("heading", { name: "Something went wrong" }),
  ).toHaveCount(0);
  await page.evaluate(() => document.fonts.ready);
  if (capture.dark)
    await page.evaluate(() => {
      document.documentElement.classList.add("dark");
      document.documentElement.style.colorScheme = "dark";
    });
  if (capture.dialog) {
    await page
      .getByRole("button", {
        name: capture.dialog === "meal" ? "Add meal" : "Add measurement",
        exact: true,
      })
      .click();
    await expect(page.getByRole("dialog")).toBeVisible();
    if (capture.dialog === "meal") {
      await page.getByRole("combobox", { name: /Add food/ }).fill("Greek");
      await page.getByRole("option", { name: /^Greek yogurt/ }).click();
      await page.getByLabel("Greek yogurt amount in grams").fill("150");
      await expect(
        page.getByRole("button", { name: "Log meal", exact: true }),
      ).toBeInViewport({ ratio: 1 });
    } else await page.getByLabel("Weight (kg)").fill("74.2");
  }
  let offScreen: string | undefined;
  if (capture.palette) {
    await page.keyboard.press("Control+k");
    const panel = page.getByRole("dialog");
    await expect(panel).toBeVisible();
    await page.waitForTimeout(300);
    // The whole panel stays on screen, its search box included (#326).
    const box = await panel.boundingBox();
    if (
      !box ||
      box.y < 0 ||
      box.y + box.height > viewport.height ||
      box.x < 0 ||
      box.x + box.width > viewport.width
    )
      offScreen = `the search panel leaves the screen: ${JSON.stringify(box)}`;
  }
  if (capture.workout) {
    await page.getByRole("button", { name: /Repeat last/ }).click();
    await expect(page.getByLabel("Workout name")).toBeVisible();
    if (capture.mobile) {
      const firstSet = page.getByLabel("Weight (kg) for set 1", {
        exact: true,
      });
      await expect(firstSet).toBeInViewport({ ratio: 1 });
      const bounds = await firstSet.boundingBox();
      const navigation = await page
        .getByRole("navigation", { name: "Primary mobile" })
        .boundingBox();
      if (!bounds || !navigation || bounds.y + bounds.height > navigation.y) {
        throw new Error(
          "The first set must be fully visible above mobile navigation.",
        );
      }
    }
  }
  await page.addStyleTag({
    content: "nextjs-portal { display: none !important; }",
  });
  const name =
    capture.name ??
    `${capture.route.replace(/[^a-z0-9]/gi, "-").replace(/^-/, "")}-${capture.mobile ? "mobile" : "desktop"}${capture.dark ? "-dark" : ""}${capture.empty ? "-empty" : ""}`;
  const file = `${output}/${name}.png`;
  await page.screenshot({
    path: file,
    fullPage: !capture.palette,
    animations: "disabled",
  });
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth > innerWidth,
  );
  if (
    !capture.dialog &&
    !capture.palette &&
    (await page.locator("#app-content").count()) > 0
  ) {
    const extra = await page
      .locator("#app-content")
      .evaluate((element) =>
        Math.max(0, element.scrollHeight - element.clientHeight),
      );
    if (extra > 2) {
      await page.setViewportSize({
        ...viewport,
        height: Math.ceil(viewport.height + extra),
      });
      await page.screenshot({
        path: `${output}/${name}-full.png`,
        fullPage: true,
        animations: "disabled",
      });
    }
  }
  const state = await context.request.get(`${apiURL}/__fixture/state`);
  const unhandled = (await state.json()).unhandled;
  console.log(
    JSON.stringify({
      file,
      url: page.url(),
      overflow,
      headings: await page.locator("h1, h2").allTextContents(),
      errors,
      unhandled,
    }),
  );
  // The matrix is a gate: a screen that scrolls sideways, throws, or calls the
  // API for something the fixture does not know fails the run.
  if (overflow || errors.length || unhandled?.length || offScreen)
    failures.push(
      `${name}: ${JSON.stringify({ overflow, errors, unhandled, offScreen })}`,
    );
  await context.close();
}
await browser.close();
if (failures.length) {
  console.error(`The capture matrix found problems:\n${failures.join("\n")}`);
  process.exit(1);
}
