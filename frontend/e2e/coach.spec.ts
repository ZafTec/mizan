import { expect, test } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

test("a coach opens a client and reads the day the client shares", async ({
  context,
  page,
}) => {
  await context.request.post(`${apiURL}/__fixture/session`, {
    data: { role: "trainer" },
  });
  await page.goto("/trainer");
  await expect(page.getByText("Dawit Alemu")).toBeVisible();
  await page.getByRole("link", { name: /Sam Rivera/ }).click();
  // The address names the client by slug, never by id.
  await expect(page).toHaveURL(/\/trainer\/clients\/sam-rivera$/);
  await expect(
    page.getByRole("heading", { name: "Sam Rivera", level: 1 }),
  ).toBeVisible();
  await expect(page.getByText("Shares nutrition with you.")).toBeVisible();
  await expect(page.getByText("Shiro with injera")).toBeVisible();
  await expect(page.getByText("806 kcal")).toBeVisible();

  await page.getByRole("button", { name: "Previous day" }).click();
  await expect(page.getByText("Nothing logged on this day.")).toBeVisible();
  await page.getByRole("button", { name: "Next day" }).click();
  await expect(page.getByText("Shiro with injera")).toBeVisible();

  const state = await (
    await context.request.get(`${apiURL}/__fixture/state`)
  ).json();
  expect(state.unhandled).toEqual([]);
});
