import { expect, test } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

const households = ["The Bekele family and friends", "Home"].map(
  (name, index) => ({
    id: `00000000-0000-4000-8000-00000000010${index}`,
    name,
    myRole: "admin",
    memberCount: 2,
    joinedAt: "2026-01-01T08:00:00Z",
    isActive: index === 0,
  }),
);

for (const width of [320, 390])
  for (const [who, mine] of [
    ["someone in two households", households],
    ["someone in none", []],
  ] as const)
    test(`the top bar of ${who} fits a screen ${width} pixels wide`, async ({
      page,
      context,
    }) => {
      const session = await context.request.post(
        `${apiURL}/__fixture/session`,
        {
          data: { role: "user", unread: 12 },
        },
      );
      expect(session.ok()).toBeTruthy();
      await page.route("**/api/Households/mine", async (route) => {
        const response = await route.fetch();
        await route.fulfill({
          response,
          json: {
            households: mine,
            activeHouseholdId: mine[0]?.id ?? null,
            pendingInvitations: [],
          },
        });
      });
      await page.setViewportSize({ width, height: 700 });
      await page.goto("/today");
      // The page below may have a header of its own.
      const bar = page.getByRole("banner").first();
      await expect(
        bar.getByRole("button", { name: "Ask Mizan" }),
      ).toBeVisible();
      if (mine.length)
        await expect(
          bar.getByRole("button", { name: mine[0].name }),
        ).toBeVisible();

      const boxes = await bar.locator("a, button").evaluateAll((controls) =>
        controls
          .map((control) => control.getBoundingClientRect())
          .filter((box) => box.width > 0)
          .map(({ left, right, height }) => ({ left, right, height })),
      );
      boxes.reduce((before, box) => {
        expect(box.left).toBeGreaterThanOrEqual(before.right);
        return box;
      });
      expect(boxes[0].left).toBeGreaterThanOrEqual(0);
      expect(boxes.at(-1)!.right).toBeLessThanOrEqual(width);
      for (const box of boxes) expect(box.height).toBeGreaterThanOrEqual(44);

      const state = await (
        await context.request.get(`${apiURL}/__fixture/state`)
      ).json();
      expect(state.unhandled).toEqual([]);
    });
