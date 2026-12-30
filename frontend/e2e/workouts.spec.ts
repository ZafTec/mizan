import { expect, test, type BrowserContext } from "@playwright/test";

const apiURL = process.env.PLAYWRIGHT_API_URL ?? "http://localhost:5100";

async function signIn(context: BrowserContext, empty = false) {
  const result = await context.request.post(`${apiURL}/__fixture/session`, {
    data: { empty },
  });
  expect(result.ok()).toBeTruthy();
}
async function fixtureState(context: BrowserContext) {
  return (await context.request.get(`${apiURL}/__fixture/state`)).json();
}

test("a workout already done is logged for the day it was done", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/workouts");
  await page.getByRole("button", { name: "Log a past workout" }).click();
  const sheet = page.getByRole("dialog", { name: "Log a past workout" });
  const date = sheet.getByLabel("Date");
  const today = new Date(`${await date.inputValue()}T12:00:00Z`);
  today.setUTCDate(today.getUTCDate() - 3);
  const day = today.toISOString().slice(0, 10);
  await sheet.getByLabel("Name").fill("Push day");
  await date.fill(day);
  await sheet.getByLabel("Minutes").fill("45");
  await sheet.getByPlaceholder("Search exercises").fill("Bench");
  await sheet.getByRole("button", { name: /Bench press.*Add/ }).click();

  // A set left empty is asked for, not saved as nothing.
  await sheet.getByRole("button", { name: "Log workout" }).click();
  await expect(sheet.getByRole("alert")).toContainText(
    "Fill in set 1 of Bench press",
  );
  await sheet.getByLabel("Bench press, set 1, weight in kg").fill("62.5");
  await sheet.getByLabel("Bench press, set 1, reps").fill("8");
  // The next set starts as the last one was.
  await sheet.getByRole("button", { name: "Add a set to Bench press" }).click();
  await sheet.getByLabel("Bench press, set 2, reps").fill("6");
  await sheet.getByRole("button", { name: "Log workout" }).click();

  await expect(page.getByText("Workout logged", { exact: true })).toBeVisible();
  await expect(page.getByText("Push day")).toBeVisible();
  const state = await fixtureState(context);
  expect(state.workouts[0]).toMatchObject({
    name: "Push day",
    workoutDate: day,
    durationMinutes: 45,
    exercises: [
      {
        exerciseId: "exercise-bench",
        sets: [
          { weightKg: 62.5, reps: 8, completed: true },
          { weightKg: 62.5, reps: 6, completed: true },
        ],
      },
    ],
  });
  expect(state.unhandled).toEqual([]);
});

test("a logged workout can be changed and removed from history", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/workouts");
  await page.getByText("Upper body").first().click();
  await page.getByRole("button", { name: "Edit", exact: true }).first().click();
  const sheet = page.getByRole("dialog", { name: "Edit workout" });
  await sheet.getByLabel("Bench press, set 1, weight in kg").fill("70");
  await sheet.getByRole("button", { name: "Save changes" }).click();
  await expect(
    page.getByText("Workout updated", { exact: true }),
  ).toBeVisible();

  let state = await fixtureState(context);
  const write = state.writes.find((item: { path: string }) =>
    item.path.startsWith("/api/Workouts/workout-0"),
  );
  expect(write.body.exercises[0].sets[0]).toMatchObject({
    weightKg: 70,
    completed: true,
  });
  const before = state.workouts.length;

  await page.getByRole("button", { name: "Delete Upper body" }).first().click();
  await page.getByRole("button", { name: "Delete entry" }).click();
  await expect(page.getByRole("dialog")).toBeHidden();
  state = await fixtureState(context);
  expect(state.workouts).toHaveLength(before - 1);
  expect(state.unhandled).toEqual([]);
});

test("a link to the old live session opens the workouts page", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/workout/active");
  await expect(page).toHaveURL(/\/workouts$/);
  await expect(page.getByTestId("workouts-page")).toBeVisible();
});
