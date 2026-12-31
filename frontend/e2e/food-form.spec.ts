import { expect, test } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

for (const [form, address, save] of [
  ["the food's page", "/ingredients/soy-milk/edit", "Update Ingredient"],
  ["the console", "/admin/ingredients/soy-milk/edit", "Save food"],
] as const) {
  test(`changing a food's sugar from ${form} keeps every other value`, async ({
    context,
    page,
  }) => {
    await context.request.post(`${apiURL}/__fixture/session`, {
      data: { role: "admin" },
    });
    await page.goto(address);
    await expect(page.getByLabel("Sodium (mg)")).toHaveValue("38");
    await page.getByLabel("Sugar (g)").fill("0.5");
    await page.getByRole("button", { name: save }).click();
    await page.waitForURL((url) => !url.pathname.endsWith("/edit"));

    const state = await (
      await context.request.get(`${apiURL}/__fixture/state`)
    ).json();
    expect(state.unhandled).toEqual([]);
    const [write] = state.writes.filter((w: { path: string }) =>
      w.path.startsWith("/api/Foods/"),
    );
    expect(write.body).toEqual({
      id: "33333333-3333-4333-8333-333333333334",
      name: "Soy milk",
      brand: "Alem",
      barcode: "6291000000017",
      servingSize: 200,
      servingUnit: "ml",
      caloriesPer100g: 42.5,
      proteinPer100g: 3.25,
      carbsPer100g: 1.75,
      fatPer100g: 1.8,
      fiberPer100g: 0,
      sugarPer100g: 0.5,
      sodiumPer100g: 38,
      isVerified: true,
    });
  });
}
