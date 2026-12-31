import { expect, test } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

for (const { role, path, width } of [
  { role: "admin", path: "/admin/prices?view=match", width: 1280 },
  { role: "user", path: "/today", width: 390 },
])
  test(`on a short screen, ${path} scrolls inside the app and the app stays in place`, async ({
    page,
    context,
  }) => {
    const session = await context.request.post(`${apiURL}/__fixture/session`, {
      data: { role },
    });
    expect(session.ok()).toBeTruthy();
    await page.setViewportSize({ width, height: 480 });
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    expect(
      await page.evaluate(() => {
        window.scrollTo({ top: 1000, behavior: "instant" });
        return window.scrollY;
      }),
    ).toBe(0);
    const state = await (
      await context.request.get(`${apiURL}/__fixture/state`)
    ).json();
    expect(state.unhandled).toEqual([]);
  });
