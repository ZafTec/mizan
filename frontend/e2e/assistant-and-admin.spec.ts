import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

type Options = {
  empty?: boolean;
  role?: "admin" | "user";
  pro?: boolean;
  estimatesUsed?: number;
  aiPlanning?: { consented?: boolean };
  failures?: string[];
};
type State = {
  writes: { path: string; body: Record<string, unknown> }[];
  unhandled: string[];
  impersonating: boolean;
};

async function signIn(context: BrowserContext, options: Options = {}) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: options,
  });
  expect(result.ok()).toBeTruthy();
}
async function state(context: BrowserContext) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json() as Promise<State>;
}
async function noOverflow(page: Page) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
}
const writesTo = (s: State, path: string) =>
  s.writes.filter((w) => w.path === path);

async function openMealLog(page: Page) {
  await page.goto("/today");
  await page.getByRole("button", { name: "Log an entry" }).first().click();
  await page.getByRole("button", { name: /^Meal/ }).click();
  await expect(page.getByRole("region", { name: "Add food" })).toBeVisible();
}
const addBox = (page: Page) => page.getByRole("combobox", { name: /Add food/ });

test.describe("logging a meal with the assistant", () => {
  test("a sentence becomes a meal to check, and only what is confirmed is saved", async ({
    context,
    page,
  }) => {
    await signIn(context, { pro: true });
    await openMealLog(page);

    await addBox(page).fill("two eggs and toast with butter");
    await page.keyboard.press("Enter");

    const meal = page.getByRole("region", { name: "Your meal" });
    await expect(meal.locator(`input[value="Scrambled eggs"]`)).toBeVisible();
    await expect(
      meal.locator(`input[value="Toast with butter"]`),
    ).toBeVisible();
    await expect(meal).toContainText("70% confidence");
    expect(writesTo(await state(context), "/api/Meals")).toHaveLength(0);

    // Eat half the eggs, drop the toast.
    await meal.getByLabel("Scrambled eggs amount in grams").fill("60");
    await meal
      .getByRole("button", { name: "Remove Toast with butter" })
      .click();
    await page.getByRole("button", { name: "Log meal" }).click();

    await expect(page.getByRole("dialog")).toBeHidden();
    const saved = writesTo(await state(context), "/api/Meals");
    expect(saved).toHaveLength(1);
    // The browser sends grams and the per-100 g figures; the API does the scaling.
    expect(saved[0].body).toMatchObject({
      name: "Scrambled eggs",
      amountGrams: 60,
      per100g: { calories: 150, proteinGrams: 10 },
      mealType: expect.any(String),
    });
    expect(saved[0].body).not.toHaveProperty("calories");
  });

  test("when the assistant is down the box searches the same words and says so", async ({
    context,
    page,
  }) => {
    await signIn(context, {
      pro: true,
      failures: ["/api/Nutrition/ai/analyze-text"],
    });
    await openMealLog(page);

    await addBox(page).fill("greek yogurt and honey");
    await page.keyboard.press("Enter");

    await expect(
      page.getByText(
        "The assistant is not answering right now. These are search results instead.",
      ),
    ).toBeVisible();
    await expect(addBox(page)).toHaveValue("greek yogurt and honey");
    // Paused, it offers only matches; a match still goes in the meal.
    await expect(
      page.getByRole("option", { name: /Ask the assistant/ }),
    ).toHaveCount(0);
    await addBox(page).fill("Greek");
    await page.getByRole("option", { name: /^Greek yogurt/ }).click();
    await expect(page.getByRole("region", { name: "Your meal" })).toContainText(
      "Greek yogurt",
    );
    await expect(page.getByRole("button", { name: "Log meal" })).toBeEnabled();
  });

  test("a free account that used today's estimates is told so, and can still search", async ({
    context,
    page,
  }) => {
    await signIn(context, { pro: false, estimatesUsed: 3 });
    await openMealLog(page);

    await addBox(page).fill("a bowl of oats");
    await page.keyboard.press("Enter");

    await expect(page.getByRole("note")).toContainText(
      "You have used today's free estimates",
    );
    expect(
      writesTo(await state(context), "/api/Nutrition/ai/analyze-text"),
    ).toHaveLength(0);
    await page.getByRole("button", { name: "Not now" }).click();

    await addBox(page).fill("Greek");
    await page.getByRole("option", { name: /^Greek yogurt/ }).click();
    await expect(page.getByRole("region", { name: "Your meal" })).toContainText(
      "Greek yogurt",
    );
  });

  test("recipes sit in their tab, most useful first, beside the same meal", async ({
    context,
    page,
  }) => {
    await signIn(context, { pro: true });
    await openMealLog(page);
    await addBox(page).fill("Greek");
    await page.getByRole("option", { name: /^Greek yogurt/ }).click();

    await page.getByRole("tab", { name: "Recipes" }).click();
    const view = page.getByRole("tabpanel");
    await expect(
      view.getByRole("group", { name: "Fits what is left" }),
    ).toContainText("Yogurt and oats");
    await expect(
      view.getByRole("group", { name: "All recipes" }),
    ).toContainText("Imported lentil stew");
    await view.getByRole("button", { name: "Add Yogurt and oats" }).click();

    const meal = page.getByRole("region", { name: "Your meal" });
    await expect(meal).toContainText("Greek yogurt");
    await expect(meal).toContainText("Yogurt and oats");
    await page.getByRole("button", { name: "Log meal" }).click();
    await expect(page.getByRole("dialog")).toBeHidden();
    expect(writesTo(await state(context), "/api/Nutrition/log")).toHaveLength(
      2,
    );
  });

  test("the sheet works on a narrow screen with the keyboard", async ({
    context,
    page,
  }) => {
    await page.setViewportSize({ width: 360, height: 640 });
    await signIn(context, { pro: true });
    await openMealLog(page);

    await noOverflow(page);
    await addBox(page).fill("oats and milk");
    await page.keyboard.press("Enter");
    await expect(page.getByRole("region", { name: "Your meal" })).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Log meal" }),
    ).toBeInViewport();
    // The tabs move with the arrow keys.
    await page.getByRole("tab", { name: "Quick" }).focus();
    await page.keyboard.press("ArrowRight");
    await expect(page.getByRole("tab", { name: "Recipes" })).toBeFocused();
    await noOverflow(page);
  });
});

test.describe("the assistant conversation", () => {
  const consented = { aiPlanning: { consented: true } };
  const panel = (page: Page) =>
    page.getByRole("complementary", { name: "Mizan assistant" });

  async function openPast(page: Page, title: string) {
    await page.getByRole("button", { name: "Past conversations" }).click();
    await page
      .getByRole("region", { name: "Conversations" })
      .getByRole("button", { name: title, exact: true })
      .click();
  }

  test.afterEach(async ({ context }) => {
    expect((await state(context)).unhandled).toEqual([]);
  });

  test("a past photo opens full size and closes with Escape, leaving the panel open", async ({
    context,
    page,
  }) => {
    await signIn(context, consented);
    await page.goto("/ai");

    await openPast(page, "Protein ideas");
    await expect(page.getByText("You averaged")).toBeVisible();
    await page.getByRole("button", { name: "Open photo" }).click();

    const dialog = page.getByRole("dialog");
    await expect(
      dialog.getByRole("img", { name: "Photo you sent" }),
    ).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(dialog).toBeHidden();
    await expect(panel(page)).toBeVisible();
  });

  test("a message gets an answer, and a refused one gives the words back", async ({
    context,
    page,
  }) => {
    await signIn(context, consented);
    await page.goto("/ai");
    const box = page.getByLabel("Message the assistant");

    await box.fill("how was my week");
    await box.press("Enter");
    await expect(page.getByText("You asked: how was my week")).toBeVisible();

    await box.fill("fail please");
    await box.press("Enter");
    await expect(page.locator("p[role=alert]")).toContainText("allowance");
    await expect(box).toHaveValue("fail please");
  });

  test("a photo is previewed before it is sent, then sent", async ({
    context,
    page,
  }) => {
    await signIn(context, consented);
    await page.goto("/ai");

    await page.getByLabel("Choose a photo").setInputFiles({
      name: "lunch.png",
      mimeType: "image/png",
      buffer: Buffer.from(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==",
        "base64",
      ),
    });
    await expect(page.getByText("lunch.png")).toBeVisible();
    await page.getByRole("button", { name: "Send", exact: true }).click();

    await expect(page.getByText("rice and chicken")).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Open photo" }),
    ).toBeVisible();
  });

  // #369: the first words are not a name four conversations can share.
  test("a new conversation gets a short name after its first answer", async ({
    context,
    page,
  }) => {
    await signIn(context, consented);
    await page.goto("/ai");
    await panel(page).getByRole("button", { name: "New conversation" }).click();
    const box = page.getByLabel("Message the assistant");
    await box.fill("Can you help me with my breakfast?");
    await box.press("Enter");
    const header = panel(page).locator("header");
    await expect(header).toContainText("Can you help me with my breakfast?");

    await expect(header).toContainText("About breakfast", { timeout: 10_000 });
    await page.getByRole("button", { name: "Past conversations" }).click();
    await expect(
      page.getByRole("button", { name: "About breakfast", exact: true }),
    ).toBeVisible();
  });

  test("a conversation takes the name the person gives it", async ({
    context,
    page,
  }) => {
    await signIn(context, consented);
    await page.goto("/ai");
    await page.getByRole("button", { name: "Past conversations" }).click();

    const rename = page.getByRole("button", { name: "Rename Protein ideas" });
    await rename.click();
    const name = page.getByLabel("Conversation name");
    await expect(name).toBeFocused();
    await name.press("Escape");
    // Escape leaves the name and the panel as they were, with focus back on the button.
    await expect(rename).toBeFocused();
    await expect(panel(page)).toBeVisible();

    await rename.click();
    await name.fill("Dinners for the gym");
    await name.press("Enter");
    await expect(
      page.getByRole("button", { name: "Dinners for the gym", exact: true }),
    ).toBeVisible();
    expect(
      writesTo(await state(context), "/api/Ai/threads/thread-1").map(
        (write) => write.body,
      ),
    ).toEqual([{ title: "Dinners for the gym" }]);
  });

  test("deleting a conversation asks first", async ({ context, page }) => {
    await signIn(context, consented);
    await page.goto("/ai");
    await page.getByRole("button", { name: "Past conversations" }).click();

    await page.getByRole("button", { name: "Delete Protein ideas" }).click();
    await page
      .getByRole("alertdialog")
      .getByRole("button", { name: "Cancel" })
      .click();
    expect(
      writesTo(await state(context), "/api/Ai/threads/thread-1"),
    ).toHaveLength(0);
    await expect(panel(page)).toBeVisible();

    await page.getByRole("button", { name: "Delete Protein ideas" }).click();
    await page
      .getByRole("alertdialog")
      .getByRole("button", { name: "Delete" })
      .click();
    await expect(
      page.getByRole("button", { name: "Delete Protein ideas" }),
    ).toHaveCount(0);
  });
});

test.describe("administrators", () => {
  test("an exercise gets a picture and a 3D figure from the edit form", async ({
    context,
    page,
  }) => {
    await signIn(context, { role: "admin" });
    await page.goto("/admin/exercises");

    await page.getByRole("button", { name: "Edit Barbell row" }).click();
    const form = page.getByRole("form", { name: "Edit Barbell row" });
    await form.getByLabel("Name").fill("Barbell row (strict)");

    await form.getByLabel("3D figure file").setInputFiles({
      name: "notes.txt",
      mimeType: "text/plain",
      buffer: Buffer.from("no"),
    });
    await expect(form.getByRole("alert")).toContainText(".glb");

    await form.getByLabel("3D figure file").setInputFiles({
      name: "row.glb",
      mimeType: "model/gltf-binary",
      buffer: Buffer.from([0x67, 0x6c, 0x54, 0x46, 2, 0, 0, 0, 12, 0, 0, 0]),
    });
    await expect(form.getByTestId("model-state")).toHaveText("row.glb");
    // The actions sit in the dialog's footer, outside the scrolling form.
    await page
      .getByRole("dialog", { name: "Edit exercise" })
      .getByRole("button", { name: "Save" })
      .click();

    await expect(form).toBeHidden();
    const s = await state(context);
    expect(writesTo(s, "/api/Uploads/model")).toHaveLength(1);
    expect(writesTo(s, "/api/Exercises/exercise-row")[0].body).toMatchObject({
      name: "Barbell row (strict)",
    });
    expect(writesTo(s, "/api/Exercises/exercise-row/model")[0].body).toEqual({
      modelUrl: expect.stringContaining("models/figure.glb"),
    });
    await expect(
      page.getByRole("row", { name: /Barbell row \(strict\)/ }),
    ).toContainText("3D");
  });

  test("a new system exercise is created and promoted in one step", async ({
    context,
    page,
  }) => {
    await signIn(context, { role: "admin" });
    await page.goto("/admin/exercises");

    await page.getByRole("button", { name: "New exercise" }).click();
    const form = page.getByRole("form", { name: "New exercise" });
    const create = page
      .getByRole("dialog", { name: "New exercise" })
      .getByRole("button", { name: "Create exercise" });
    await expect(create).toBeDisabled();
    await form.getByLabel("Name").fill("Goblet squat");
    await form.getByLabel("Muscle group").fill("Legs");
    await create.click();

    await expect(form).toBeHidden();
    const s = await state(context);
    expect(writesTo(s, "/api/Exercises")[0].body).toMatchObject({
      name: "Goblet squat",
      muscleGroup: "Legs",
      category: "Strength",
    });
    expect(
      s.writes.some((w) => /\/api\/Exercises\/[^/]+\/promote$/.test(w.path)),
    ).toBe(true);
    await expect(page.getByRole("row", { name: /Goblet squat/ })).toBeVisible();
  });

  test("viewing as a user shows a banner on every screen, with one way back", async ({
    context,
    page,
  }) => {
    await signIn(context, { role: "admin" });
    await page.goto("/admin/users/cccccccc-cccc-4ccc-8ccc-cccccccccccc");

    await page.getByRole("button", { name: "View as this person" }).click();

    await page.waitForURL("**/today");
    const banner = page.getByRole("status").filter({ hasText: "Viewing as" });
    await expect(banner).toContainText("recorded under your name");
    await expect(banner).toContainText("min left");
    await page.goto("/history");
    await expect(banner).toBeVisible();
    expect((await state(context)).impersonating).toBe(true);

    await page.getByRole("button", { name: "Back to admin" }).click();
    await page.waitForURL("**/admin/users");
    expect((await state(context)).impersonating).toBe(false);
  });
});
