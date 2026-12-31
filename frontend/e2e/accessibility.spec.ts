import AxeBuilder from "@axe-core/playwright";
import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? "http://localhost:3100";

const PUBLIC = [
  "/",
  "/login",
  "/register",
  "/forgot-password",
  "/contact",
  "/delete-account",
];
const MEMBER = [
  "/today",
  "/history",
  "/progress",
  "/goal",
  "/habits",
  "/more",
  "/recipes",
  "/recipes/33333333-3333-4333-8333-333333333333",
  "/recipes/add",
  "/ingredients",
  "/ingredients/add",
  "/body-measurements",
  "/meal-plan",
  "/meal-plan/new",
  "/shopping-lists",
  "/workouts",
  "/exercises",
  "/achievements",
  "/billing",
  "/notifications",
  "/social",
  "/trainers",
  "/profile",
  "/profile/settings",
  "/profile/settings/telegram",
  "/profile/mcp",
  "/profile/household",
  "/profile/sessions",
];
const COACH = ["/trainer", "/trainer/clients/sam-rivera", "/messaging"];
const ADMIN = [
  "/admin",
  "/admin/users",
  "/admin/prices",
  "/admin/prices?view=match",
  "/admin/billing",
  "/admin/notifications",
  "/admin/settings",
  "/admin/usage-limits",
  "/admin/ingredients/add",
];

async function setTheme(context: BrowserContext, theme: "light" | "dark") {
  await context.addCookies([
    {
      name: "mizan-appearance",
      value: encodeURIComponent(
        JSON.stringify({ theme, compactMode: false, reduceAnimations: true }),
      ),
      url: baseURL,
    },
  ]);
}

/** Every WCAG A and AA rule axe can decide, contrast included, as one line each. */
async function problems(page: Page) {
  const { violations } = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"])
    .analyze();
  return violations.flatMap((rule) =>
    rule.nodes.map(
      (node) =>
        `${rule.id}: ${node.target.join(" ")} ${node.any[0]?.message ?? node.failureSummary ?? ""}`,
    ),
  );
}

/**
 * Controls a thumb would miss: under 44px high, or an icon under 44px wide (a
 * short word may be as narrow as 24px). A link inside a sentence keeps its line height (WCAG 2.5.8 exempts it), and a checkbox or
 * radio counts the label around it, which takes the tap.
 */
async function smallTargets(page: Page) {
  return page.evaluate(() => {
    const seen = new Set<string>();
    for (const el of document.querySelectorAll<HTMLElement>(
      "a[href], button, summary, select, textarea, input:not([type=hidden]), [role=button], [role=switch], [role=tab], [role=checkbox]",
    )) {
      const target =
        el.matches("input[type=checkbox], input[type=radio]") &&
        el.closest("label")
          ? el.closest("label")!
          : el;
      const box = target.getBoundingClientRect();
      const style = getComputedStyle(el);
      if (
        !el.checkVisibility({ opacityProperty: true }) ||
        box.width <= 1 ||
        el.closest("[inert], [aria-hidden=true]") ||
        (style.display === "inline" &&
          (el.parentElement?.textContent?.trim().length ?? 0) >
            (el.textContent?.trim().length ?? 0))
      )
        continue;
      const words = (el.innerText ?? "").trim().length > 0;
      if (box.height < 43.5 || box.width < (words ? 24 : 43.5))
        seen.add(
          `${el.tagName.toLowerCase()} "${(el.getAttribute("aria-label") ?? el.textContent ?? "").trim().slice(0, 40)}" ${Math.round(box.width)}x${Math.round(box.height)} .${el.className.toString().slice(0, 80)}`,
        );
    }
    return [...seen];
  });
}

for (const theme of ["light", "dark"] as const)
  for (const [who, routes] of [
    ["a visitor", PUBLIC],
    ["a member", MEMBER],
    ["a coach", COACH],
    ["an administrator", ADMIN],
  ] as const)
    for (const route of routes)
      test(`${route} meets WCAG AA for ${who} in ${theme}`, async ({
        page,
        context,
      }) => {
        await setTheme(context, theme);
        if (who !== "a visitor")
          await context.request.post(`${apiURL}/__fixture/session`, {
            data: {
              role: { "a coach": "trainer", "an administrator": "admin" }[
                who as string
              ],
            },
          });
        await page.setViewportSize({ width: 375, height: 812 });
        await page.goto(route);
        await expect(page.getByRole("heading").first()).toBeVisible();
        await page.waitForLoadState("networkidle");
        expect(await page.locator("html").getAttribute("class")).toMatch(
          theme === "dark" ? /\bdark\b/ : /^(?!.*\bdark\b)/,
        );
        expect.soft(await problems(page)).toEqual([]);
        if (theme === "light")
          expect.soft(await smallTargets(page)).toEqual([]);
      });
