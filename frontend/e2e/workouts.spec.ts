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

test("finishing with sets not ticked asks what to log", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/workout/active");
  await page.getByRole("button", { name: /Repeat last workout/ }).click();
  await expect(page.getByText("0 of 3 sets done")).toBeVisible();
  await page
    .getByRole("button", { name: "Complete set 1", exact: true })
    .click();
  await page
    .getByRole("button", { name: "Finish workout", exact: true })
    .click();

  const dialog = page.getByRole("dialog");
  await expect(dialog.getByText("2 sets are not ticked")).toBeVisible();
  await dialog.getByRole("button", { name: "Log the 1 done" }).click();
  await expect(
    page.getByText("Workout finished", { exact: true }),
  ).toBeVisible();
  const state = await fixtureState(context);
  expect(state.workouts[0].exercises[0].sets).toHaveLength(1);
  expect(state.workouts[0].exercises[0].sets[0]).toMatchObject({
    reps: 8,
    completed: true,
  });
});

test("a template is made on the page and listed", async ({ context, page }) => {
  await signIn(context);
  await page.goto("/workouts?tab=templates");
  await page.getByRole("button", { name: "New template" }).click();
  const editor = page.getByTestId("template-editor");
  await editor.getByLabel("Name").fill("Push day");
  // A new template opens with the exercise search ready.
  await editor.getByPlaceholder("Search exercises").fill("Bench");
  await editor.getByRole("button", { name: /Bench press.*Add/ }).click();
  await expect(editor.getByText("Bench press")).toBeVisible();
  await editor.getByRole("button", { name: "Save template" }).click();

  await expect(page.getByTestId("template-editor")).toBeHidden();
  await expect(page.getByText("Push day")).toBeVisible();
  const state = await fixtureState(context);
  const saved = state.writes.find(
    (write: { path: string }) => write.path === "/api/WorkoutTemplates",
  );
  expect(saved.body).toMatchObject({
    name: "Push day",
    exercises: [
      { exerciseId: "exercise-bench", sets: 3, repsPerSet: 10, sortOrder: 0 },
    ],
  });
});

test("a logged workout can be changed from history", async ({
  context,
  page,
}) => {
  await signIn(context);
  await page.goto("/workouts?tab=history");
  await page.getByText("Upper body").first().click();
  await page.getByRole("button", { name: "Edit", exact: true }).first().click();
  await expect(page.getByText("Changing a logged workout")).toBeVisible();
  await page.getByLabel("Weight (kg) for set 1", { exact: true }).fill("70");
  await page.getByRole("button", { name: "Save changes" }).click();
  await expect(
    page.getByText("Workout updated", { exact: true }),
  ).toBeVisible();

  const state = await fixtureState(context);
  const write = state.writes.find((item: { path: string }) =>
    item.path.startsWith("/api/Workouts/workout-0"),
  );
  expect(write.body.exercises[0].sets[0]).toMatchObject({
    weightKg: 70,
    completed: true,
  });
  // A change to a logged workout is not kept as an unfinished session.
  expect(state.draft).toBeNull();
});
