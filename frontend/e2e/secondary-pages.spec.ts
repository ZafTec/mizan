import { test, expect, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

async function signIn(page: Page) {
  await page.request.post(`${apiURL}/__fixture/session`, { data: {} });
}

test.describe("the pages under More read like the daily log", () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test("Body shows the latest values to one decimal, with the change in words", async ({
    page,
  }) => {
    await page.goto("/body-measurements");
    const facts = page.getByRole("region", { name: "Latest measurements" });
    await expect(facts).toContainText("74.2");
    // The weight's change over the measurements shown, signed in words.
    await expect(facts).toContainText("Change");
    await expect(facts).toContainText("−1.4");
    await expect(facts).toContainText("Since");
    await expect(facts).toContainText("No change since last");
    await expect(page.getByTestId("body-measurements-page")).not.toContainText(
      "74.6000000000000",
    );
    await expect(page.getByRole("heading", { name: "History" })).toBeVisible();
    await page
      .getByRole("button", { name: "Add measurement", exact: true })
      .click();
    await expect(
      page.getByRole("dialog", { name: "Log a measurement" }),
    ).toBeVisible();
  });

  test("Body on a phone lists each measurement as a row, not the wide table", async ({
    page,
  }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await page.goto("/body-measurements");
    const history = page.getByRole("region", { name: "History" });
    await expect(history.getByRole("table")).toBeHidden();
    const rows = history.getByRole("listitem");
    await expect(rows).toHaveCount(8);
    await expect(rows.first()).toContainText("74.2 kg");
    await expect(rows.first()).toContainText("waist 80.5 cm");
    await rows
      .first()
      .getByRole("button", { name: /^Delete measurement from / })
      .click();
    const dialog = page.getByRole("alertdialog", {
      name: "Delete this measurement?",
    });
    await expect(dialog).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(rows).toHaveCount(8);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBeTruthy();
  });

  test("Exercises filter as you type, without a search button", async ({
    page,
  }) => {
    await page.goto("/exercises");
    await expect(
      page.getByRole("button", { name: "Search", exact: true }),
    ).toHaveCount(0);
    await expect(page.getByText("Strength · Chest · Barbell")).toBeVisible();
    await page.getByPlaceholder("Search exercises").fill("row");
    await expect(page).toHaveURL(/search=row/);
    await expect(page.getByText("Barbell row")).toBeVisible();
    await expect(page.getByText("Bench press")).toHaveCount(0);
  });

  test("Achievements lead with the streak and list what counts", async ({
    page,
  }) => {
    await page.goto("/achievements");
    const facts = page.getByRole("region", {
      name: "Streak, earned and level",
    });
    await expect(facts).toContainText("Streak");
    await expect(facts).toContainText("Longest");
    await expect(facts).toContainText("1 / 3");
    await expect(page.getByRole("heading", { name: "Earned" })).toBeVisible();
    await expect(facts).toContainText("Bronze");
    await expect(facts.locator("img")).toHaveAttribute(
      "src",
      /level-bronze\.png/,
    );
    const first = page.locator("li", { hasText: "First Meal" });
    await expect(first.locator("img")).toHaveAttribute(
      "src",
      /achievement-first-meal\.png/,
    );
    await expect(first.locator("img")).toHaveJSProperty("naturalWidth", 128);
    const started = page.getByRole("region", { name: "In progress" });
    await expect(
      started.locator("li", { hasText: "Getting Started" }),
    ).toContainText("3 / 10");
    // One an administrator added without a badge still has a mark.
    const locked = page.getByRole("region", { name: "Locked" });
    await expect(
      locked.locator("li", { hasText: "Two-Month Habit" }).locator("svg"),
    ).toBeVisible();
    // A badge not yet earned is its shape in muted ink, not faded colour.
    await expect(started.locator("img")).toHaveAttribute("data-locked", "");
    await expect(started.locator("img")).not.toHaveCSS("opacity", "0.5");
  });

  test("Profile is the account, not a second More", async ({ page }) => {
    await page.goto("/profile");
    await expect(page.getByTestId("profile-page")).toBeVisible();
    await expect(
      page.getByRole("link", { name: "Edit profile" }),
    ).toBeVisible();
    await expect(page.getByText("Streak", { exact: true })).toBeVisible();
    await expect(page.getByRole("link", { name: /^Settings/ })).toBeVisible();
    await expect(
      page.getByRole("link", { name: /Signed-in devices/ }),
    ).toBeVisible();
    await expect(
      page.getByRole("link", { name: /Connected apps/ }),
    ).toBeVisible();
    await expect(page.getByText("Current read")).toHaveCount(0);
    await expect(page.getByRole("link", { name: /Food diary/ })).toHaveCount(0);
  });

  test("Settings sections are one strip on a phone that follows the reader", async ({
    page,
  }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await page.goto("/profile/settings");
    const strip = page.getByRole("navigation", { name: "Settings sections" });
    const links = strip.getByRole("link");
    await expect(links.first()).toBeVisible();
    // One row: every link starts at the same height, and the strip scrolls.
    const tops = await links.evaluateAll((items) =>
      items.map((item) => Math.round(item.getBoundingClientRect().top)),
    );
    expect(new Set(tops).size).toBe(1);
    expect(
      await strip.evaluate((nav) => nav.scrollWidth > nav.clientWidth),
    ).toBe(true);
    const box = await links.first().boundingBox();
    expect(box?.height).toBeGreaterThanOrEqual(44);
    await strip.getByRole("link", { name: "Your data" }).click();
    await expect(
      strip.getByRole("link", { name: "Your data" }),
    ).toHaveAttribute("aria-current", "location");
  });

  test("Meal plans say what to do when there are none", async ({ page }) => {
    await page.request.post(`${apiURL}/__fixture/session`, {
      data: { planning: { none: true } },
    });
    await page.goto("/meal-plan");
    await expect(page.getByText("No plans yet.")).toBeVisible();
    await expect(page.getByRole("link", { name: "New plan" })).toBeVisible();
  });
});
