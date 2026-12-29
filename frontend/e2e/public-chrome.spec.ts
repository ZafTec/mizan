import { expect, test } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

// #290: public pages share one header and footer; the app, the admin console
// and the Telegram Mini App draw their own frames and never show it.
test.describe("public chrome", () => {
  test("signed-out recipes sit in the public frame", async ({ page }) => {
    await page.goto("/recipes");
    const header = page.getByRole("banner");
    await expect(header.getByRole("link", { name: "Mizan" })).toBeVisible();
    await expect(
      page.getByRole("navigation", { name: "Site" }).first(),
    ).toContainText("Connected apps");
    await expect(
      page.getByRole("link", { name: "MCP", exact: true }),
    ).toHaveCount(0);
    await expect(
      page.getByRole("navigation", { name: "Footer" }).getByRole("link", {
        name: "Contact",
      }),
    ).toBeVisible();
  });

  test("a signed-out person finds out how to delete their account", async ({
    page,
  }) => {
    await page.goto("/contact");
    await page
      .getByRole("navigation", { name: "Footer" })
      .getByRole("link", { name: "Delete account" })
      .click();
    await expect(page.getByRole("heading", { level: 1 })).toHaveText(
      "Delete your Mizan account",
    );
    await expect(
      page.getByRole("link", { name: "Write to us" }),
    ).toHaveAttribute("href", "/contact");

    await page.getByRole("link", { name: "Open settings" }).click();
    await expect(page).toHaveURL(/\/login\?callbackUrl=%2Fprofile%2Fsettings/);
  });

  test("the phone menu opens, and closes on Escape and on navigation", async ({
    page,
  }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto("/login");
    const toggle = page.getByTestId("nav-mobile-toggle");
    const box = await toggle.boundingBox();
    expect(box?.width).toBeGreaterThanOrEqual(44);
    expect(box?.height).toBeGreaterThanOrEqual(44);

    await toggle.click();
    const menu = page.getByTestId("nav-mobile-menu");
    await expect(menu).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(menu).toBeHidden();

    await toggle.click();
    await menu.getByRole("link", { name: "Recipes" }).click();
    await expect(page).toHaveURL(/\/recipes/);
    await expect(menu).toBeHidden();
  });

  test("the app shell shows no public header", async ({ context, page }) => {
    const session = await context.request.post(`${apiURL}/__fixture/session`, {
      data: {},
    });
    expect(session.ok()).toBeTruthy();
    await page.goto("/today");
    await expect(page.getByRole("navigation", { name: "Footer" })).toHaveCount(
      0,
    );
  });

  test("an unknown address gets the public frame", async ({ page }) => {
    await page.goto("/no-such-page");
    await expect(
      page.getByRole("heading", { name: "Page not found" }),
    ).toBeVisible();
    await expect(page.getByRole("banner")).toBeVisible();
  });
});

// #295: the sign-in screens.
test.describe("auth screens", () => {
  test("sign in has visible labels, a show-password control and loose email input", async ({
    page,
  }) => {
    await page.goto("/login");
    await expect(page.getByRole("heading", { level: 1 })).toHaveText("Sign in");
    const email = page.getByLabel("Email address");
    await email.fill(" pat@example.com ");
    await expect(email).toHaveValue("pat@example.com");

    const password = page.getByLabel("Password", { exact: true });
    await password.fill("correct horse");
    await expect(password).toHaveAttribute("type", "password");
    const toggle = page.getByRole("button", { name: "Show password" });
    const box = await toggle.boundingBox();
    expect(box?.width).toBeGreaterThanOrEqual(44);
    await toggle.click();
    await expect(password).toHaveAttribute("type", "text");
    await expect(
      page.getByRole("button", { name: "Hide password" }),
    ).toBeVisible();

    await expect(page.getByTestId("oauth-google")).toContainText(
      "Continue with Google",
    );
    await expect(page.getByTestId("oauth-github")).toContainText(
      "Continue with GitHub",
    );
  });

  test("sign in says why when a page sent the person there", async ({
    page,
  }) => {
    await page.goto("/login?callbackUrl=%2Fadmin");
    await expect(page.getByTestId("auth-context")).toHaveText(
      "The admin console needs an administrator account.",
    );
  });

  test("register names the plan picked on the pricing table", async ({
    page,
  }) => {
    await page.goto("/register?plan=pro");
    await expect(page.getByTestId("auth-context")).toContainText(
      "You picked Pro, monthly.",
    );
    await expect(page.getByLabel("Confirm password")).toBeVisible();
  });

  test("a reset page without its link offers a new one", async ({ page }) => {
    await page.goto("/reset-password");
    await expect(
      page.getByRole("heading", { name: "This link doesn't work" }),
    ).toBeVisible();
    await expect(
      page.getByRole("link", { name: "Send a new reset link" }),
    ).toHaveAttribute("href", "/forgot-password");
  });
});
