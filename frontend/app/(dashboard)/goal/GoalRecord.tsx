"use client";

import { useCallback, useEffect, useState } from "react";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import type { components } from "@/types/api.generated";

export type Goal = components["schemas"]["UserGoalDto"];
type CheckIn = components["schemas"]["GoalProgressEntryDto"];
type History = components["schemas"]["GoalProgressHistoryDto"];

type Pending =
  { kind: "goal"; id: string } | { kind: "check-in"; id: string; date: string };

export const dateLabel = (iso: string) =>
  new Date(`${iso}T00:00:00`).toLocaleDateString(undefined, {
    weekday: "short",
    day: "numeric",
    month: "short",
  });

/**
 * The active goal and its recent check-ins, read again whenever `refreshKey`
 * changes (each save). The page's summary strip, its form and the record
 * below share it. The two reads are independent: a failed check-in history
 * still leaves the goal. `loaded` turns true once the goal read has answered.
 */
export function useGoalRecord(refreshKey: unknown) {
  const [goal, setGoal] = useState<Goal | null>(null);
  const [checkIns, setCheckIns] = useState<CheckIn[]>([]);
  const [loaded, setLoaded] = useState(false);

  const load = useCallback(
    () =>
      Promise.all([
        clientApi<Goal | null>("/api/Goals").then(
          (current) => setGoal(current ?? null),
          () => setGoal(null),
        ),
        clientApi<History>("/api/Goals/progress?days=90").then(
          (history) =>
            setCheckIns([...(history?.progressEntries ?? [])].reverse()),
          () => setCheckIns([]),
        ),
      ]).then(() => setLoaded(true)),
    [],
  );

  useEffect(() => {
    void load();
  }, [load, refreshKey]);

  return { goal, checkIns, loaded, load };
}

/**
 * The active goal and its check-ins, each with a delete behind a
 * confirmation. The check-in values are shown as the API stored them.
 */
export default function GoalRecord({
  goal,
  checkIns,
  reload,
  onGoalDeleted,
}: {
  goal: Goal | null;
  checkIns: CheckIn[];
  reload: () => Promise<void>;
  onGoalDeleted: () => void;
}) {
  const [pending, setPending] = useState<Pending | null>(null);

  const confirm = async () => {
    if (!pending) return;
    if (pending.kind === "goal") {
      await clientApi(`/api/Goals/${pending.id}`, { method: "DELETE" });
      appToast.success("Goal deleted");
      onGoalDeleted();
    } else {
      await clientApi(`/api/Goals/progress/${pending.id}`, {
        method: "DELETE",
      });
      appToast.success("Check-in deleted");
    }
    await reload();
  };

  if (!goal) return null;

  return (
    <section aria-labelledby="goal-record-title" className="space-y-1">
      <header className="log-section-header">
        <div>
          <h2 id="goal-record-title">Current goal and check-ins</h2>
          <p className="text-[13px] text-muted-foreground">
            Set {dateLabel(goal.createdAt.slice(0, 10))}
          </p>
        </div>
        <button
          type="button"
          className="btn-ghost-destructive btn-sm min-h-11"
          onClick={() => setPending({ kind: "goal", id: goal.id })}
        >
          Delete goal
        </button>
      </header>

      {checkIns.length === 0 ? (
        <p className="log-empty text-sm text-muted-foreground">
          No check-ins yet.
        </p>
      ) : (
        <ul>
          {checkIns.map((entry) => (
            <li key={entry.id} className="ledger-row justify-between">
              <div className="min-w-0 text-sm">
                <p className="font-medium">{dateLabel(entry.date)}</p>
                <p className="truncate tabular-nums text-muted-foreground">
                  {entry.actualCalories} kcal
                  {entry.actualWeight != null && ` · ${entry.actualWeight} kg`}
                  {entry.notes && ` · ${entry.notes}`}
                </p>
              </div>
              <button
                type="button"
                className="btn-ghost-destructive btn-sm min-h-11 shrink-0"
                aria-label={`Delete check-in for ${dateLabel(entry.date)}`}
                onClick={() =>
                  setPending({
                    kind: "check-in",
                    id: entry.id,
                    date: entry.date,
                  })
                }
              >
                Delete
              </button>
            </li>
          ))}
        </ul>
      )}

      <ConfirmDialog
        open={pending !== null}
        onClose={() => setPending(null)}
        onConfirm={confirm}
        title={
          pending?.kind === "goal"
            ? "Delete this goal?"
            : "Delete this check-in?"
        }
        description={
          pending?.kind === "goal"
            ? "The goal and all its check-ins are removed. You will have no daily targets until you set a new goal."
            : `The check-in for ${pending ? dateLabel(pending.date) : ""} is removed. Your diary is not changed.`
        }
        confirmLabel="Delete"
        pendingLabel="Deleting…"
        errorFallback="Could not delete it. Try again."
      />
    </section>
  );
}
