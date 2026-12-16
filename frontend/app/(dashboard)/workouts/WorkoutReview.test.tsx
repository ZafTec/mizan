import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createEmptyDraft, type WorkoutDraft } from "@/lib/workouts/draft";
import { clientApi } from "@/lib/api.client";
import ActiveWorkout from "./ActiveWorkout";
import { PostWorkout } from "./WorkoutPrompts";

vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
vi.mock("@/lib/toast", () => ({
  appToast: { success: vi.fn(), error: vi.fn() },
}));

const draft: WorkoutDraft = {
  ...createEmptyDraft(new Date("2026-07-18T12:00:00Z")),
  name: "Strength day",
  exercises: [
    {
      uid: "exercise",
      exerciseId: "exercise-id",
      name: "Bench Press",
      category: "Strength",
      tracking: "WeightReps",
      supersetWithNext: false,
      sets: [
        { uid: "set-a", targetReps: 5, weightKg: 80 },
        { uid: "set-b", targetReps: 5, weightKg: 80 },
      ],
    },
  ],
};

afterEach(cleanup);

describe("reviewed workout UI", () => {
  it("dispatches the selected weight scope", () => {
    const dispatch = vi.fn();
    render(
      <ActiveWorkout
        draft={draft}
        dispatch={dispatch}
        restRemaining={null}
        onFinish={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByLabelText("Apply weight to"));
    fireEvent.click(screen.getByRole("option", { name: "All sets" }));
    fireEvent.change(screen.getByLabelText("Weight (kg) for set 1"), {
      target: { value: "90" },
    });

    expect(dispatch).toHaveBeenCalledWith(
      expect.objectContaining({
        type: "apply-weight",
        weightKg: 90,
        scope: "all",
      }),
    );
  });

  it("uses the profile default and submits a caption", async () => {
    vi.mocked(clientApi).mockResolvedValueOnce({});
    const onClose = vi.fn();
    render(
      <PostWorkout
        defaultPublish
        summary={{
          id: "workout-id",
          exercises: 1,
          sets: 2,
          personalRecords: [],
        }}
        onClose={onClose}
      />,
    );

    expect((screen.getByRole("checkbox") as HTMLInputElement).checked).toBe(
      true,
    );
    fireEvent.change(screen.getByLabelText("Caption"), {
      target: { value: "New top set" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Share and continue" }));

    await waitFor(() =>
      expect(clientApi).toHaveBeenCalledWith(
        "/api/Social/feed",
        expect.objectContaining({
          method: "POST",
          body: expect.objectContaining({
            workoutId: "workout-id",
            caption: "New top set",
          }),
        }),
      ),
    );
    expect(onClose).toHaveBeenCalledOnce();
  });
  it("asks what to log when sets are not ticked", async () => {
    const onFinish = vi.fn().mockResolvedValue(undefined);
    render(
      <ActiveWorkout
        draft={draft}
        dispatch={vi.fn()}
        restRemaining={null}
        onFinish={onFinish}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Finish workout" }));
    expect(await screen.findByText("No set is ticked yet")).toBeTruthy();
    expect(onFinish).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Mark all done" }));
    expect(onFinish).toHaveBeenCalledWith("all-done");
  });

  it("shows a record in the unit it measures", () => {
    render(
      <PostWorkout
        defaultPublish={false}
        summary={{
          id: "workout-id",
          exercises: 2,
          sets: 4,
          personalRecords: [
            {
              exerciseId: "plank",
              exerciseName: "Plank",
              measure: "Time",
              value: 90,
              previousBest: 60,
            },
            {
              exerciseId: "situp",
              exerciseName: "Sit-Up",
              measure: "Reps",
              value: 30,
            },
          ],
        }}
        onClose={vi.fn()}
      />,
    );

    expect(screen.getByText("1:30")).toBeTruthy();
    expect(screen.getByText("was 1:00")).toBeTruthy();
    expect(screen.getByText("30 reps")).toBeTruthy();
    expect(screen.getByText("first record")).toBeTruthy();
  });
});
