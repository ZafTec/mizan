import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { ApiError } from "@/lib/api";
import { clientApi } from "@/lib/api.client";
import MeasurementLogForm from "./MeasurementLogForm";
import WorkoutLogForm from "./WorkoutLogForm";
import { SaveMealAsRecipe } from "./SaveMealAsRecipe";

const { refresh } = vi.hoisted(() => ({ refresh: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
vi.mock("@/lib/toast", () => ({
  appToast: { success: vi.fn() },
  getErrorMessage: (error: unknown, fallback: string) =>
    error instanceof Error ? error.message : fallback,
}));

function searchResponse(_path: string) {
  return { id: "saved" };
}

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(clientApi).mockImplementation(
    async (path) => searchResponse(path) as never,
  );
});
afterEach(cleanup);

describe("in-place logging", () => {
  it("rejects an empty measurement and saves an entered weight without replacing the date", async () => {
    const onSaved = vi.fn();
    render(
      <MeasurementLogForm
        initialDate="2026-09-05"
        onSaved={onSaved}
        onBusyChange={vi.fn()}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Log measurement" }));
    expect(screen.getByRole("alert").textContent).toContain(
      "at least one body measurement",
    );
    expect(clientApi).not.toHaveBeenCalled();
    fireEvent.change(screen.getByLabelText("Weight (kg)"), {
      target: { value: "74.3" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Log measurement" }));
    await waitFor(() =>
      expect(onSaved).toHaveBeenCalledWith("Measurement logged"),
    );
    expect(clientApi).toHaveBeenCalledWith("/api/BodyMeasurements", {
      method: "POST",
      body: expect.objectContaining({
        date: "2026-09-05",
        weightKg: 74.3,
        bodyFatPercentage: null,
        notes: null,
      }),
    });
  });

  it("logs a past workout once when the first try fails", async () => {
    const sent: { key: string; body: unknown }[] = [];
    vi.mocked(clientApi).mockImplementation(async (path, options) => {
      if (path.startsWith("/api/Exercises"))
        return {
          items: [
            {
              id: "run",
              name: "Running",
              category: "Cardio",
              tracking: "Distance",
            },
          ],
        } as never;
      if (path !== "/api/Workouts") return { items: [] } as never;
      sent.push({
        key: options!.headers!["Idempotency-Key"],
        body: options!.body,
      });
      if (sent.length === 1) throw new Error("No connection");
      return { personalRecords: [] } as never;
    });
    const onSaved = vi.fn();
    render(
      <WorkoutLogForm
        initialDate="2026-09-05"
        onSaved={onSaved}
        onBusyChange={vi.fn()}
      />,
    );
    fireEvent.change(screen.getByPlaceholderText("Search exercises"), {
      target: { value: "run" },
    });
    fireEvent.click(await screen.findByRole("button", { name: /^Running/ }));
    fireEvent.change(screen.getByLabelText("Running, set 1, distance in km"), {
      target: { value: "5.2" },
    });
    fireEvent.change(screen.getByLabelText("Running, set 1, minutes"), {
      target: { value: "27.5" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Log workout" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "No connection",
    );
    fireEvent.click(screen.getByRole("button", { name: "Log workout" }));
    await waitFor(() => expect(onSaved).toHaveBeenCalledWith("Workout logged"));

    expect(sent[1]).toEqual(sent[0]);
    expect(sent[0].body).toMatchObject({
      workoutDate: "2026-09-05",
      exercises: [
        {
          exerciseId: "run",
          sets: [
            { distanceMeters: 5200, durationSeconds: 1650, completed: true },
          ],
        },
      ],
    });
  });

  it("asks for missing promotion weights and retries the same named meal with explicit grams", async () => {
    let promotionAttempts = 0;
    vi.mocked(clientApi).mockImplementation(async (path) => {
      if (path === "/api/Recipes/promote" && promotionAttempts++ === 0) {
        throw new ApiError(400, "Bad Request", {
          errorCode: "promotion_weights_required",
          items: [
            { id: "recipe-1", name: "Homemade sauce", kind: "recipe" },
            { id: "entry-1", name: "Bread", kind: "entry" },
          ],
        });
      }
      return { recipeId: "new-recipe" } as never;
    });
    render(
      <SaveMealAsRecipe date="2026-09-05" mealType="LUNCH" itemCount={2} />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Save as recipe" }));
    fireEvent.change(screen.getByLabelText("Recipe name"), {
      target: { value: "Lunch sandwich" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));
    fireEvent.change(await screen.findByLabelText("Homemade sauce (g)"), {
      target: { value: "300" },
    });
    fireEvent.change(screen.getByLabelText("Bread (g)"), {
      target: { value: "80" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(clientApi).toHaveBeenLastCalledWith("/api/Recipes/promote", {
      method: "POST",
      body: {
        entryDate: "2026-09-05",
        mealType: "LUNCH",
        title: "Lunch sandwich",
        recipeYields: { "recipe-1": 300 },
        entryWeightsGrams: { "entry-1": 80 },
      },
    });
  });
});
