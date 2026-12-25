import { test, expect } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

// #213: a person writes out a recipe on the web and sees the nutrition Mizan
// summed from its ingredients.
test("a person writes out a recipe from More and sees its nutrition", async ({
  page,
}) => {
  await page.request.post(`${apiURL}/__fixture/session`, { data: {} });
  await page.goto("/more");
  await page
    .getByRole("searchbox", { name: "Search features" })
    .fill("New Recipe");
  await page.getByRole("link", { name: /New Recipe/ }).click();
  await expect(page).toHaveURL(/\/recipes\/add$/);

  await page.getByLabel("Title").fill("Yogurt oat bowl");
  await page.getByLabel("Servings").fill("2");
  await page
    .getByLabel("Step 1", { exact: true })
    .fill("Stir together.\nChill overnight.");
  await expect(page.getByLabel("Step 2", { exact: true })).toHaveValue(
    "Chill overnight.",
  );

  const search = page.getByLabel("Add a food");
  await search.fill("yog");
  await page.getByRole("button", { name: /Greek yogurt/ }).click();
  await page.getByLabel("Grams of Greek yogurt").fill("300");
  await search.fill("oat");
  await page.getByRole("button", { name: /Rolled oats/ }).click();
  await page.getByLabel("Grams of Rolled oats").fill("100");
  await page.getByLabel("A line without a food").fill("honey to taste");
  await page.getByRole("button", { name: "Add line" }).click();
  await expect(page.getByText("honey to taste")).toBeVisible();

  await page.getByRole("button", { name: "Add a link" }).click();
  await page.getByLabel("Link", { exact: true }).fill("https://youtu.be/abc");

  await page.getByRole("button", { name: "Save recipe" }).click();

  await expect(
    page.getByRole("link", { name: /Watch on YouTube/ }),
  ).toHaveAttribute("href", "https://youtu.be/abc");
  await expect(
    page.getByRole("heading", { name: "Yogurt oat bowl" }),
  ).toBeVisible();
  const strip = page.locator(".nutrition-strip");
  await expect(strip).toContainText("340");
  await expect(strip).toContainText("22");
  await expect(strip).toContainText("39");
  await expect(strip).toContainText("11");
  await expect(page.getByText("2 servings")).toBeVisible();
  await expect(
    page
      .getByRole("list", { name: "Steps", exact: true })
      .getByRole("listitem"),
  ).toHaveText([/Stir together\./, /Chill overnight\./]);
});

test("a recipe without ingredients is not sent", async ({ page }) => {
  await page.request.post(`${apiURL}/__fixture/session`, { data: {} });
  await page.goto("/recipes/add");
  await page.getByLabel("Title").fill("Empty");
  await page.getByRole("button", { name: "Save recipe" }).click();
  await expect(page.getByText("Add at least one ingredient.")).toBeVisible();
  await expect(page).toHaveURL(/\/recipes\/add$/);
});
