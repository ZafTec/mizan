import {
  expect,
  test,
  type BrowserContext,
  type Locator,
  type Page,
} from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";
const PHONE = { width: 390, height: 844 };
const WITH_KEYBOARD = { width: 390, height: 500 };

async function signIn(context: BrowserContext, data: object) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data,
  });
  expect(result.ok()).toBeTruthy();
}

const state = async (context: BrowserContext) =>
  (await context.request.get(`${apiURL}/__fixture/state`)).json();

/** Whether [target] is whole on the screen and above the bottom bar. */
async function inReach(page: Page, target: Locator) {
  await expect
    .poll(async () => {
      const box = await target.boundingBox();
      const bar = await page
        .locator('[aria-label="Primary mobile"]')
        .boundingBox();
      const end = bar?.y ?? page.viewportSize()!.height;
      return box !== null && box.y >= 0 && box.y + box.height <= end;
    })
    .toBe(true);
}

const thread = (page: Page, name: string) =>
  page.getByRole("region", { name: `Conversation with ${name}` });

test.afterEach(async ({ context }) => {
  expect((await state(context)).unhandled).toEqual([]);
});

test("a person with one coach writes without scrolling", async ({
  context,
  page,
}) => {
  await page.setViewportSize(PHONE);
  await signIn(context, { coached: true });
  await page.goto("/messaging");

  await expect(thread(page, "Hana")).toContainText("How was the long run?");
  await expect(
    page.getByRole("navigation", { name: "Conversations" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("link", { name: "All conversations" }),
  ).toHaveCount(0);
  await inReach(page, page.getByLabel("Message", { exact: true }));
});

test("a coach goes from the list to a client and back on a phone", async ({
  context,
  page,
}) => {
  await page.setViewportSize(PHONE);
  await signIn(context, { role: "trainer", clientChats: true });
  await page.goto("/messaging");
  const list = page.getByRole("navigation", { name: "Conversations" });
  await expect(list.getByRole("link")).toHaveCount(2);
  await expect(thread(page, "Sam Rivera")).toBeHidden();

  await list.getByRole("link", { name: "Ruth Bekele" }).click();
  await expect(page).toHaveURL(/\/messaging\?with=ruth-bekele$/);
  await expect(list).toBeHidden();
  const field = page.getByLabel("Message", { exact: true });
  await inReach(page, field);
  await inReach(page, page.getByText("note 40", { exact: true }));

  // The keyboard makes the page shorter.
  await page.setViewportSize(WITH_KEYBOARD);
  await inReach(page, field);
  await inReach(page, page.getByText("note 40", { exact: true }));

  await page.getByRole("link", { name: "All conversations" }).click();
  await expect(list).toBeVisible();

  // Only the conversation that was on the screen counts as looked at.
  const looks = (await state(context)).writes
    .map((write: { path: string }) => write.path)
    .filter((path: string) => path.endsWith("/look"));
  expect(new Set(looks)).toEqual(
    new Set(["/api/Chat/re000000-0000-4000-8000-000000000003/look"]),
  );
});

test("a wide screen keeps the list beside the conversation", async ({
  context,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await signIn(context, { role: "trainer", clientChats: true });
  await page.goto("/messaging");
  await expect(
    page.getByRole("navigation", { name: "Conversations" }),
  ).toBeVisible();
  await expect(thread(page, "Sam Rivera")).toBeVisible();
  await inReach(page, page.getByLabel("Message", { exact: true }));
});
