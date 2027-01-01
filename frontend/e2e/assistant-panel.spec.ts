import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

type State = {
  writes: { path: string; body: Record<string, unknown> }[];
  unhandled: string[];
};

async function signIn(
  context: BrowserContext,
  consented: boolean,
  options: { longChat?: boolean } = {},
) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: { aiPlanning: { consented }, ...options },
  });
  expect(result.ok()).toBeTruthy();
}
async function state(context: BrowserContext) {
  return (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json() as Promise<State>;
}
const consentWrites = (s: State) =>
  s.writes.filter((w) => w.path === "/api/Ai/consent");
const launcher = (page: Page) =>
  page.getByRole("button", { name: "Ask Mizan" });

test.afterEach(async ({ context }) => {
  expect((await state(context)).unhandled).toEqual([]);
});

// #119: someone who never chose anything is asked in the panel, allows, and gets an answer.
test("a person who has not allowed the assistant is asked first, allows, and the first message is answered", async ({
  context,
  page,
}) => {
  await signIn(context, false);
  await page.goto("/today");
  await launcher(page).click();

  const panel = page.getByRole("complementary", { name: "Mizan assistant" });
  await expect(
    panel.getByRole("heading", { name: "What can the assistant use?" }),
  ).toBeVisible();
  await expect(
    panel.getByRole("switch", { name: /Meals and meal plans/ }),
  ).toHaveAttribute("aria-checked", "true");
  await expect(
    panel.getByRole("switch", { name: /Body measurements/ }),
  ).toHaveAttribute("aria-checked", "false");
  await expect(panel.getByLabel("Message the assistant")).toHaveCount(0);

  await panel.getByRole("button", { name: "Allow and start" }).click();
  const box = panel.getByLabel("Message the assistant");
  await expect(box).toBeFocused();
  expect(consentWrites(await state(context))).toHaveLength(1);
  expect(consentWrites(await state(context))[0].body).toMatchObject({
    enabled: true,
    shareNutrition: true,
    shareTraining: true,
    shareBody: false,
    allowWrites: true,
  });

  await box.fill("log two eggs");
  await box.press("Enter");
  await expect(panel.getByText("Logged: two eggs")).toBeVisible();
  await expect(
    panel.getByRole("group", { name: "Permission needed" }),
  ).toHaveCount(0);
});

test("Not now keeps the chat usable and says the log is out of reach", async ({
  context,
  page,
}) => {
  await signIn(context, false);
  await page.goto("/today");
  await launcher(page).click();

  await page.getByRole("button", { name: "Not now" }).click();
  await expect(
    page.getByText(
      "I can't see your log yet. Allow access to get answers about your data.",
      { exact: true },
    ),
  ).toBeVisible();
  const box = page.getByLabel("Message the assistant");
  await box.fill("is oatmeal a good breakfast");
  await box.press("Enter");
  await expect(
    page.getByText("You asked: is oatmeal a good breakfast"),
  ).toBeVisible();
  expect(consentWrites(await state(context))).toHaveLength(0);
});

test("a refused write offers to allow just that, then sends the question again", async ({
  context,
  page,
}) => {
  await signIn(context, false);
  await page.goto("/today");
  await launcher(page).click();
  await page.getByRole("button", { name: "Not now" }).click();

  const box = page.getByLabel("Message the assistant");
  await box.fill("log two eggs");
  await box.press("Enter");

  const needed = page.getByRole("group", { name: "Permission needed" });
  await expect(needed).toContainText("Logging meals and plans is switched off");
  await needed
    .getByRole("button", { name: "Allow logging meals and plans" })
    .click();
  await needed.getByRole("button", { name: "Send again" }).click();
  await expect(page.getByText("Logged: two eggs")).toBeVisible();

  const [grant] = consentWrites(await state(context));
  expect(grant.body).toMatchObject({
    allowWrites: true,
    writeNutrition: true,
    writeTraining: false,
    writeBody: false,
    enabled: false,
  });
});

test("while the assistant works, the words beside its mark change and a screen reader hears one sentence", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route("**/api/Ai/chat", async (route) => {
    if (route.request().method() === "POST") await held;
    await route.continue();
  });
  await page.goto("/today");
  await launcher(page).click();
  const box = page.getByLabel("Message the assistant");
  await box.fill("is oatmeal a good breakfast");
  await box.press("Enter");

  const thinking = page.getByTestId("thinking");
  await expect(thinking.getByText("Thinking…")).toBeVisible();
  await expect(thinking.getByText("Weighing it up…")).toBeVisible();
  await expect(thinking.getByRole("status")).toHaveText(
    "The assistant is writing…",
  );

  answer();
  await expect(
    page.getByText("You asked: is oatmeal a good breakfast"),
  ).toBeVisible();
  await expect(thinking).toHaveCount(0);
});

test("the launcher opens a docked panel that leaves the page usable, and Escape closes it back to the launcher", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  await page.goto("/today");

  await launcher(page).click();
  await expect(launcher(page)).toHaveAttribute("aria-expanded", "true");
  const panel = page.getByRole("complementary", { name: "Mizan assistant" });
  await expect(panel.getByLabel("Message the assistant")).toBeFocused();

  // Not modal: the page beside it still takes clicks.
  await page.getByRole("link", { name: "History" }).first().click();
  await page.waitForURL(/\/history/);
  await expect(panel).toBeVisible();

  await panel.getByLabel("Message the assistant").focus();
  await page.keyboard.press("Escape");
  await expect(panel).toBeHidden();
  await expect(launcher(page)).toBeFocused();
  await expect(launcher(page)).toHaveAttribute("aria-expanded", "false");
});

test("a person reports an answer, says why, and reads that it was sent", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  await page.goto("/today");
  await launcher(page).click();
  const panel = page.getByRole("complementary", { name: "Mizan assistant" });
  const box = panel.getByLabel("Message the assistant");
  await box.fill("log two eggs");
  await box.press("Enter");
  const answer = panel
    .getByRole("article", { name: "The assistant replied" })
    .last();
  await answer.getByRole("button", { name: "Report" }).press("Enter");

  const dialog = page.getByRole("dialog", { name: "Report this answer" });
  await expect(
    dialog.getByText("The rest of the conversation is not sent."),
  ).toBeVisible();
  await dialog.getByLabel(/What is wrong with it/).fill("I asked for one egg");
  await dialog.getByRole("button", { name: "Send report" }).click();

  await expect(dialog).toBeHidden();
  await expect(answer.getByRole("status")).toHaveText("Reported");
  await expect(answer.getByRole("button", { name: "Report" })).toHaveCount(0);
  const reports = (await state(context)).writes.filter((w) =>
    w.path.endsWith("/report"),
  );
  expect(reports).toHaveLength(1);
  expect(reports[0].body).toEqual({ reason: "I asked for one egg" });
});

test("the conversation stays open across pages", async ({ context, page }) => {
  await signIn(context, true);
  await page.goto("/today");
  await launcher(page).click();
  const box = page.getByLabel("Message the assistant");
  await box.fill("how was my week");
  await box.press("Enter");
  await expect(page.getByText("You asked: how was my week")).toBeVisible();

  await page.getByRole("link", { name: "Progress" }).first().click();
  await page.waitForURL(/\/progress/);
  await expect(page.getByText("You asked: how was my week")).toBeVisible();
});

test("words typed and not sent come back when the tab is closed and opened again, in the conversation they were typed in", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  await page.goto("/today");
  await launcher(page).click();
  const box = page.getByLabel("Message the assistant");
  await box.fill("how was my week");
  await box.press("Enter");
  await expect(page.getByText("You asked: how was my week")).toBeVisible();
  await box.fill("and what should I eat tonight");
  await page.close();

  const again = await context.newPage();
  await again.goto("/today");
  const panel = again.getByRole("complementary", { name: "Mizan assistant" });
  await expect(panel.getByText("You asked: how was my week")).toBeVisible();
  const reopened = panel.getByLabel("Message the assistant");
  await expect(reopened).toHaveValue("and what should I eat tonight");

  // A new conversation starts with its own empty box, and words once sent are not kept.
  await panel.getByRole("button", { name: "New conversation" }).click();
  await expect(reopened).toHaveValue("");
  await reopened.fill("log two eggs");
  await reopened.press("Enter");
  await expect(panel.getByText("Logged: two eggs")).toBeVisible();
  await again.reload();
  await expect(again.getByLabel("Message the assistant")).toHaveValue("");
});

test("/ai opens the panel, and /ai?thread= opens that conversation", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  await page.goto("/ai");
  await page.waitForURL(/\/today$/);
  await expect(
    page.getByRole("complementary", { name: "Mizan assistant" }),
  ).toBeVisible();

  await page.goto("/ai?thread=thread-1");
  await page.waitForURL(/\/today$/);
  await expect(page.getByText("You averaged")).toBeVisible();
});

// #155: a long conversation opens on its newest page.
test("a long conversation shows earlier messages on request and keeps the reader's place", async ({
  context,
  page,
}) => {
  await signIn(context, true, { longChat: true });
  await page.goto("/ai?thread=thread-long");
  const log = page.getByRole("log", { name: "Conversation" });
  await expect(log.getByText("line 120", { exact: true })).toBeInViewport();
  await expect(log.getByText("line 70", { exact: true })).toHaveCount(0);

  const earlier = log.getByRole("button", { name: "Show earlier messages" });
  await earlier.click();
  await expect(log.getByText("line 21", { exact: true })).toHaveCount(1);
  await expect(log.getByText("line 71", { exact: true })).toBeInViewport();

  await earlier.click();
  await expect(log.getByText("line 1", { exact: true })).toHaveCount(1);
  await expect(earlier).toHaveCount(0);
  await expect(log.getByText(/^line \d+$/)).toHaveCount(120);
});

test("on a 360px phone the panel is a sheet that holds focus, and nothing overflows", async ({
  context,
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 720 });
  await signIn(context, true);
  await page.goto("/today");
  await launcher(page).click();

  await expect(
    page.getByRole("dialog", { name: "Mizan assistant" }),
  ).toHaveAttribute("aria-modal", "true");
  const sheet = page.getByRole("dialog", { name: "Mizan assistant" });
  const box = sheet.getByLabel("Message the assistant");
  await expect(box).toBeFocused();
  await expect(box).toBeInViewport();

  // Tab cycles inside the sheet rather than reaching the page behind it.
  for (let i = 0; i < 12; i++) {
    await page.keyboard.press("Tab");
    expect(
      await page.evaluate(() =>
        Boolean(document.activeElement?.closest("#assistant-panel")),
      ),
    ).toBe(true);
  }

  await sheet.getByRole("button", { name: "Past conversations" }).click();
  await sheet
    .getByRole("region", { name: "Conversations" })
    .getByRole("button", { name: "Protein ideas", exact: true })
    .click();
  await expect(sheet.getByText("You averaged")).toBeVisible();
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  await page.screenshot({ path: "test-results/assistant-phone.png" });
  await expect(sheet.getByLabel("Message the assistant")).toBeFocused();

  await page.keyboard.press("Escape");
  await expect(sheet).toBeHidden();
  await expect(launcher(page)).toBeFocused();
});

// #116: the composer shows focus once, on its border, not with a second ring around the box.
test("the message box shows one focus indicator, its border, in light and dark", async ({
  context,
  page,
}) => {
  await signIn(context, true);
  await page.goto("/today");
  await launcher(page).click();
  const panel = page.getByRole("complementary", { name: "Mizan assistant" });
  const box = panel.getByLabel("Message the assistant");
  const border = () =>
    box.evaluate((el) => getComputedStyle(el.parentElement!).borderColor);

  for (const colorScheme of ["light", "dark"] as const) {
    await page.evaluate(
      (dark) => document.documentElement.classList.toggle("dark", dark),
      colorScheme === "dark",
    );
    await box.blur();
    const resting = await border();

    await box.click();

    await expect(box).toBeFocused();
    expect(await box.evaluate((el) => getComputedStyle(el).outlineStyle)).toBe(
      "none",
    );
    await expect.poll(border).not.toBe(resting);
  }
});
