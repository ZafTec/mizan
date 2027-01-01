import { expect, test, type BrowserContext } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const recipe = "/recipes/espinacas-con-garbanzos";

async function signIn(context: BrowserContext) {
  await context.request.post(`${apiURL}/__fixture/session`, { data: {} });
}

async function writes(context: BrowserContext) {
  const state = (await (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json()) as {
    writes: { path: string; body: Record<string, unknown> }[];
    unhandled: unknown[];
  };
  expect(state.unhandled).toEqual([]);
  return state.writes;
}

// #355, #357: "To taste" is for the salt. Everything the recipe measures shows
// its weight, under the part it belongs to.
test("a copied recipe shows its amounts, grouped by part", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto(recipe);

  const main = page.getByRole("list", { name: "Main ingredients" });
  await expect(main.getByRole("listitem")).toHaveCount(3);
  await expect(main.getByRole("listitem").nth(0)).toContainText(
    /Chickpeas, cooked\s*500 g\s*820 kcal · 44.5 g protein/,
  );
  await expect(main.getByRole("listitem").nth(2)).toContainText("SaltTo taste");
  await expect(page.getByText("To taste", { exact: true })).toHaveCount(1);

  await expect(
    page
      .locator("#ingredients")
      .getByRole("heading", { name: "Sauce", exact: true }),
  ).toBeVisible();
  const sauce = page
    .locator("#ingredients")
    .getByRole("list", { name: "Sauce" });
  await expect(sauce.getByRole("listitem")).toHaveCount(3);
  await expect(sauce.getByRole("listitem").nth(1)).toContainText("3 cloves");
});

test("changing one amount rewrites that line's words and no other", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto(recipe);
  await page.getByRole("button", { name: "Adjust quantities" }).click();
  await page.getByLabel("Olive oil", { exact: true }).fill("30");
  await page.getByRole("button", { name: "Save quantities" }).click();
  await expect(page.getByText("Recipe quantities updated")).toBeVisible();

  const [{ body }] = await writes(context);
  expect(body.sources).toBeUndefined();
  expect(
    (body.ingredients as { ingredientText: string; amount: number }[]).map(
      (line) => [line.ingredientText, line.amount],
    ),
  ).toEqual([
    ["500 g chickpeas", 500],
    ["400 g fresh spinach", 400],
    ["Sauce: 30 g Olive oil", 30],
    ["Sauce: 3 cloves garlic", 12],
    ["Sauce: 3 g pimentón de la Vera (1 generous tsp)", 3],
    ["salt to taste", null],
  ]);
});

// #356: each source is one row that opens the page it names.
test("a recipe's sources are links with the name of the site", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto(recipe);
  const sources = page.getByRole("region", { name: "Sources" });
  const video = sources.getByRole("link", { name: /Cooking from Spain/ });
  await expect(video).toContainText("Watch on YouTube");
  await expect(video).toHaveAttribute(
    "href",
    "https://youtube.com/shorts/d-RPec0cA2g",
  );
  await expect(video).toHaveAttribute("target", "_blank");
  await expect(video).toHaveAttribute("rel", /noopener/);
  await expect(
    sources.getByRole("link", { name: /Read on spanishfood\.example/ }),
  ).toBeVisible();
  await expect(page.getByText(/https?:\/\//)).toHaveCount(0);
});

test("the owner changes a recipe's sources in place", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto(recipe);
  await page.getByRole("button", { name: "Edit sources" }).click();
  const form = page.getByRole("form", { name: "Sources" });
  await form.getByRole("button", { name: "Remove link 2" }).click();
  await form.getByLabel("Made by (optional)").fill("Cooking from Spain");
  await form.getByRole("button", { name: "Save sources" }).click();

  const sources = page.getByRole("region", { name: "Sources" });
  await expect(sources.getByRole("link")).toHaveCount(1);
  await expect(sources.getByRole("link")).toContainText("Cooking from Spain");
  const [{ body }] = await writes(context);
  expect(body.sources).toEqual([
    {
      url: "https://youtube.com/shorts/d-RPec0cA2g",
      label: "Cooking from Spain",
    },
  ]);
  expect(body.ingredients).toHaveLength(6);
});

test("a recipe with no source shows no links, and its owner can add one", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/recipes/44444444-4444-4444-8444-444444444444");
  const sources = page.getByRole("region", { name: "Sources" });
  await expect(sources.getByRole("link")).toHaveCount(0);
  await sources.getByRole("button", { name: "Add a source" }).click();
  await expect(page.getByRole("form", { name: "Sources" })).toBeVisible();

  // A reader who cannot add one sees nothing at all.
  await context.clearCookies();
  await page.goto("/recipes/33333333-3333-4333-8333-333333333333");
  await expect(
    page.getByRole("heading", { name: "Yogurt and oats" }),
  ).toBeVisible();
  await expect(sources).toHaveCount(0);
});

// #501: the picture's place is there from the start, and the title is under it.
test("the recipe's page stays still while its picture loads, and when it is gone", async ({
  context,
  page,
}) => {
  await context.request.post(`${apiURL}/__fixture/session`, {
    data: { recipe: { imageUrl: "/placeholder-recipe.jpg" } },
  });
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route("**/_next/image*", async (route) => {
    await held;
    await route.continue();
  });
  await page.goto(recipe, { waitUntil: "domcontentloaded" });
  const picture = page.getByTestId("recipe-picture");
  const title = page.getByRole("heading", { level: 1 });
  await expect(picture).toHaveAttribute("aria-busy", "true");
  const place = (await picture.boundingBox())!;
  const under = (await title.boundingBox())!;
  expect(under.y).toBeGreaterThanOrEqual(place.y + place.height);

  answer();
  await expect(picture).toHaveAttribute("aria-busy", "false");
  await expect(picture.getByRole("img")).toBeVisible();
  expect((await title.boundingBox())!.y).toBe(under.y);

  await page.unroute("**/_next/image*");
  await page.route("**/_next/image*", (route) =>
    route.fulfill({ status: 404 }),
  );
  await page.reload();
  await expect(picture).toHaveAttribute("aria-busy", "false");
  await expect(picture.getByRole("img")).toHaveCount(0);
  expect((await title.boundingBox())!.y).toBe(under.y);
});
