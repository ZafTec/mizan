"use client";

import Image from "next/image";
import { useState } from "react";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { formatDistance, formatSeconds } from "@/lib/workouts/draft";

export function ResumePrompt({
  onResume,
  onDiscard,
}: {
  onResume: () => void;
  onDiscard: () => unknown;
}) {
  const [confirming, setConfirming] = useState(false);
  return (
    <>
      <div className="card flex flex-col items-center gap-4 p-5 sm:flex-row">
        <Image
          src="/illustrations/resume-workout.svg"
          alt=""
          width={128}
          height={104}
          className="h-auto w-32"
        />
        <div className="flex-1">
          <h2 className="text-lg font-semibold">Resume workout?</h2>
          <p className="text-sm text-charcoal-blue-500">
            Your most recent in-progress sets were saved.
          </p>
        </div>
        <div className="flex gap-2">
          <button className="btn-primary" onClick={onResume}>
            Resume
          </button>
          <button
            type="button"
            className="btn-ghost-destructive"
            onClick={() => setConfirming(true)}
          >
            Discard
          </button>
        </div>
      </div>
      <ConfirmDialog
        open={confirming}
        onClose={() => setConfirming(false)}
        title="Discard this workout?"
        description="The sets you recorded in the unfinished session are deleted. Workouts you already finished are not affected."
        confirmLabel="Discard"
        pendingLabel="Discarding…"
        cancelLabel="Keep it"
        errorFallback="Could not discard the workout"
        onConfirm={onDiscard}
      />
    </>
  );
}

export type PersonalRecord = {
  exerciseId: string;
  exerciseName: string;
  /** What the record measures: Weight, Reps, Distance or Time. */
  measure: string;
  value: number;
  previousBest?: number | null;
};

/** A record's value in the unit of what it measures. */
export function formatRecord(measure: string, value: number) {
  switch (measure) {
    case "Weight":
      return `${value} kg`;
    case "Reps":
      return `${value} reps`;
    case "Distance":
      return formatDistance(value);
    case "Time":
      return formatSeconds(value);
    default:
      return String(value);
  }
}

export function PostWorkout({
  summary,
  defaultPublish,
  onClose,
  onSaveAsTemplate,
}: {
  summary: {
    id: string;
    exercises: number;
    sets: number;
    personalRecords: PersonalRecord[];
  };
  defaultPublish: boolean;
  onClose: () => void;
  onSaveAsTemplate?: () => void;
}) {
  const [publish, setPublish] = useState(defaultPublish);
  const [caption, setCaption] = useState("");
  const [saving, setSaving] = useState(false);

  async function finish() {
    if (!publish) {
      onClose();
      return;
    }

    setSaving(true);
    try {
      await clientApi("/api/Social/feed", {
        method: "POST",
        body: {
          type: "WorkoutCompleted",
          workoutId: summary.id,
          templateId: null,
          achievementId: null,
          caption: caption.trim() || null,
        },
      });
      appToast.success("Workout shared");
      onClose();
    } catch (error) {
      appToast.error(error, "Create a social profile before sharing");
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="mx-auto max-w-2xl card p-6 sm:p-8">
      <p className="eyebrow">Workout complete</p>
      <h1 className="mt-3 text-3xl font-semibold">Strong work</h1>
      <p className="mt-2 text-charcoal-blue-500">
        {summary.exercises} exercises · {summary.sets} sets recorded
      </p>

      {summary.personalRecords.length > 0 && (
        <section className="mt-6" aria-label="New personal records">
          <h2 className="log-section-header">
            New personal{" "}
            {summary.personalRecords.length === 1 ? "record" : "records"}
          </h2>
          <ul>
            {summary.personalRecords.map((record) => (
              <li
                key={`${record.exerciseId}-${record.measure}`}
                className="ledger-row"
              >
                <span className="min-w-0 flex-1 truncate font-medium">
                  {record.exerciseName}
                </span>
                <span className="tabular-nums">
                  {formatRecord(record.measure, record.value)}
                  <span className="ml-2 text-sm text-muted-foreground">
                    {record.previousBest
                      ? `was ${formatRecord(record.measure, record.previousBest)}`
                      : "first record"}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}

      <section className="mt-6 space-y-3 border-t border-border pt-5">
        <label className="flex items-center justify-between gap-4">
          <span>
            <strong className="block">Share to your training circle</strong>
            <small className="text-charcoal-blue-500">
              Only approved followers can see it.
            </small>
          </span>
          <input
            className="toggle"
            type="checkbox"
            checked={publish}
            onChange={(event) => setPublish(event.target.checked)}
          />
        </label>
        {publish && (
          <label className="block">
            <span className="label">Caption</span>
            <textarea
              className="input min-h-24"
              value={caption}
              onChange={(event) => setCaption(event.target.value)}
              placeholder="How did the session feel?"
              maxLength={280}
            />
          </label>
        )}
      </section>

      <div className="mt-7 flex flex-wrap gap-3">
        <button className="btn-primary" disabled={saving} onClick={finish}>
          {saving ? "Saving…" : publish ? "Share and continue" : "Continue"}
        </button>
        {publish && (
          <button className="btn-secondary" disabled={saving} onClick={onClose}>
            Skip sharing
          </button>
        )}
        {onSaveAsTemplate && (
          <button
            className="btn-secondary"
            disabled={saving}
            onClick={onSaveAsTemplate}
          >
            Save as template
          </button>
        )}
      </div>
    </div>
  );
}
