"use client";

import { useEffect, useMemo, useReducer, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { clientApi } from "@/lib/api.client";
import { ApiError } from "@/lib/api";
import { useSession } from "@/lib/auth-client";
import { appToast } from "@/lib/toast";
import { GamificationToaster } from "@/components/gamification/GamificationToaster";
import type { GamificationFeedback } from "@/types/gamification";
import type {
  NextSessionDto,
  WorkoutStatsDto,
  WorkoutSummaryDto,
  WorkoutTemplateDto,
} from "@/types/workout";
import {
  createEmptyDraft,
  draftFromTemplate,
  draftFromWorkout,
  newerStoredDraft,
  parseStoredDraft,
  serializeStoredDraft,
  toLogWorkoutPayload,
  workoutDraftReducer,
  type WorkoutDraft,
} from "@/lib/workouts/draft";
import ActiveWorkout, { type FinishMode } from "./ActiveWorkout";
import type { RecentExercise } from "./ExercisePicker";
import StartWorkoutPanel from "./StartWorkoutPanel";
import TemplateEditor, {
  seedFromTemplate,
  seedFromWorkout,
  type TemplateSeed,
} from "./TemplateEditor";
import { TemplateList, WorkoutHistory, WorkoutStats } from "./WorkoutOverview";
import {
  PostWorkout,
  ResumePrompt,
  type PersonalRecord,
} from "./WorkoutPrompts";

type Tab = "history" | "log" | "templates" | "stats";

type History = { items: WorkoutSummaryDto[]; totalCount: number };

const PAGE_SIZE = 20;

export default function WorkoutDashboard({
  initialTab,
  initialHistory,
  initialTemplates,
  initialStats,
  defaultPublishWorkouts,
  sessionOnly = false,
  initialDate,
}: {
  initialTab: Tab;
  initialHistory: History;
  initialTemplates: WorkoutTemplateDto[];
  initialStats?: WorkoutStatsDto;
  defaultPublishWorkouts: boolean;
  sessionOnly?: boolean;
  initialDate?: string;
}) {
  const router = useRouter();
  const { data: session } = useSession();
  const draftKey = session?.user.id
    ? `mizan-workout-draft:${session.user.id}`
    : null;
  const [tab, setTab] = useState<Tab>(initialTab);
  const [draft, dispatch] = useReducer(workoutDraftReducer, undefined, () =>
    createEmptyDraft(),
  );
  const [history, setHistory] = useState<History>(initialHistory);
  const [loadingMore, setLoadingMore] = useState(false);
  const [templates, setTemplates] = useState(initialTemplates);
  const [templateSeed, setTemplateSeed] = useState<TemplateSeed | null>(null);
  const [resume, setResume] = useState<WorkoutDraft | null>(null);
  const [feedback, setFeedback] = useState<GamificationFeedback>({});
  const [summary, setSummary] = useState<{
    id: string;
    exercises: number;
    sets: number;
    personalRecords: PersonalRecord[];
    draft: WorkoutDraft;
  } | null>(null);
  const [clock, setClock] = useState(0);
  const [sessionStarted, setSessionStarted] = useState(false);
  const [saveState, setSaveState] = useState<
    "saving" | "saved" | "local" | "unsaved" | null
  >(null);
  const [finishing, setFinishing] = useState(false);
  const finishingRef = useRef(false);
  const saveRequest = useRef<Promise<unknown> | null>(null);
  const editing = Boolean(draft.workoutId);

  useEffect(() => {
    if (!draftKey) return;
    let current = true;
    let localValue: string | null = null;
    try {
      localValue = localStorage.getItem(draftKey);
    } catch {
      /* Server draft still works without browser storage. */
    }
    const local = localValue ? parseStoredDraft(localValue) : null;
    if (localValue && !local) {
      try {
        localStorage.removeItem(draftKey);
      } catch {
        /* Ignore inaccessible local storage. */
      }
    }

    clientApi<{ payload: string; updatedAt: string }>("/api/Workouts/draft")
      .then((value) => {
        if (!current) return;
        const server = parseStoredDraft(value.payload, value.updatedAt);
        setResume(newerStoredDraft(local, server)?.draft ?? null);
      })
      .catch(() => {
        if (current) setResume(local?.draft ?? null);
      });
    return () => {
      current = false;
    };
  }, [draftKey]);

  useEffect(() => {
    // A change to a logged workout is saved by its own button, not kept as the session to resume.
    if (
      !draftKey ||
      draft.workoutId ||
      (!sessionStarted && draft.exercises.length === 0)
    )
      return;
    let localSaved = true;
    try {
      localStorage.setItem(draftKey, serializeStoredDraft(draft));
    } catch {
      localSaved = false;
    }
    let current = true;
    const timer = window.setTimeout(() => {
      if (finishingRef.current) return;
      setSaveState("saving");
      // Serialize writes: an older slow request must never overwrite a newer draft.
      saveRequest.current = (saveRequest.current ?? Promise.resolve())
        .then(async () => {
          if (!current || finishingRef.current) return;
          await clientApi("/api/Workouts/draft", {
            method: "PUT",
            body: { payload: JSON.stringify(draft) },
          });
        })
        .then(() => {
          if (current) setSaveState("saved");
        })
        .catch(() => {
          if (current) setSaveState(localSaved ? "local" : "unsaved");
        });
    }, 600);
    return () => {
      current = false;
      window.clearTimeout(timer);
    };
  }, [draft, sessionStarted, draftKey]);

  useEffect(() => {
    if (!draft.restTimer) return;
    const updateClock = () => setClock(Date.now());
    const timer = window.setInterval(updateClock, 1000);
    return () => window.clearInterval(timer);
  }, [draft.restTimer]);

  const restRemaining = useMemo(() => {
    if (!draft.restTimer) return null;
    const startedAt = new Date(draft.restTimer.startedAt).getTime();
    return Math.max(
      0,
      draft.restTimer.seconds -
        Math.floor((Math.max(clock, startedAt) - startedAt) / 1000),
    );
  }, [clock, draft.restTimer]);

  const recent = useMemo<RecentExercise[]>(() => {
    const seen = new Map<string, RecentExercise>();
    for (const workout of history.items)
      for (const exercise of workout.exercises)
        if (!seen.has(exercise.exerciseId) && seen.size < 8)
          seen.set(exercise.exerciseId, {
            id: exercise.exerciseId,
            name: exercise.exerciseName,
            category: exercise.category,
            muscleGroup: exercise.muscleGroup,
            tracking: exercise.tracking,
          });
    return [...seen.values()];
  }, [history.items]);

  function selectTab(value: Tab) {
    setTab(value);
    if (sessionOnly && value === "log") return;
    router.replace(`/workouts?tab=${value}`, { scroll: false });
  }

  function begin(next: WorkoutDraft) {
    if (initialDate && !next.workoutId) next.workoutDate = initialDate;
    dispatch({ type: "replace", draft: next });
    setSessionStarted(true);
    selectTab("log");
  }

  function empty() {
    begin(createEmptyDraft());
  }

  async function template(id: string) {
    try {
      const session = await clientApi<NextSessionDto>(
        `/api/WorkoutTemplates/${id}/next-session`,
      );
      begin(draftFromTemplate(session));
      if (session.weightNote) appToast.info(session.weightNote);
    } catch (error) {
      appToast.error(error, "Could not start template");
    }
  }

  /** The rest times of the template a workout came from, by exercise. */
  function restsFor(workout: WorkoutSummaryDto) {
    const source = templates.find((item) => item.id === workout.templateId);
    return new Map(
      (source?.exercises ?? []).map((exercise) => [
        exercise.exerciseId,
        { min: exercise.restSecondsMin, max: exercise.restSecondsMax },
      ]),
    );
  }

  function repeat(workout: WorkoutSummaryDto) {
    begin(draftFromWorkout(workout, "repeat", restsFor(workout)));
  }

  function edit(workout: WorkoutSummaryDto) {
    begin(draftFromWorkout(workout, "edit", restsFor(workout)));
  }

  async function reloadHistory() {
    try {
      const page = await clientApi<History>(
        `/api/Workouts?page=1&pageSize=${PAGE_SIZE}&sortBy=date&sortOrder=desc`,
      );
      setHistory(page);
    } catch {
      /* The page refresh below still brings the newest list. */
    }
  }

  async function loadMore() {
    setLoadingMore(true);
    try {
      const page = await clientApi<History>(
        `/api/Workouts?page=${Math.floor(history.items.length / PAGE_SIZE) + 1}&pageSize=${PAGE_SIZE}&sortBy=date&sortOrder=desc`,
      );
      setHistory((current) => {
        const known = new Set(current.items.map((item) => item.id));
        return {
          items: [
            ...current.items,
            ...page.items.filter((item) => !known.has(item.id)),
          ],
          totalCount: page.totalCount,
        };
      });
    } catch (error) {
      appToast.error(error, "Could not load older workouts");
    } finally {
      setLoadingMore(false);
    }
  }

  async function reloadTemplates() {
    const list = await clientApi<WorkoutTemplateDto[]>("/api/WorkoutTemplates");
    setTemplates(list);
    return list;
  }

  function resetSession() {
    setSessionStarted(false);
    setSaveState(null);
    dispatch({ type: "replace", draft: createEmptyDraft() });
  }

  async function finish(mode: FinishMode) {
    if (finishingRef.current) return;
    const final =
      mode === "all-done"
        ? workoutDraftReducer(draft, {
            type: "mark-all-done",
            now: new Date().toISOString(),
          })
        : draft;
    const body = toLogWorkoutPayload(final, {
      onlyDone: mode === "only-done",
    });
    if (body.exercises.length === 0) {
      appToast.error(null, "Tick at least one set before you finish");
      return;
    }
    finishingRef.current = true;
    setFinishing(true);
    try {
      if (final.workoutId) {
        await clientApi(`/api/Workouts/${final.workoutId}`, {
          method: "PUT",
          body,
        });
        resetSession();
        appToast.success("Workout updated");
        selectTab("history");
        await reloadHistory();
        router.refresh();
        return;
      }
      // A pending autosave must settle before the completed session's draft is removed.
      await saveRequest.current;
      const result = await clientApi<
        {
          id: string;
          totalExercises: number;
          totalSets: number;
          personalRecords: PersonalRecord[];
        } & GamificationFeedback
      >("/api/Workouts", {
        method: "POST",
        // The review that follows asks about sharing, with a caption.
        body: { ...body, publish: false },
      });
      setFeedback(result);
      setSummary({
        id: result.id,
        exercises: result.totalExercises,
        sets: result.totalSets,
        personalRecords: result.personalRecords,
        draft: final,
      });
      if (draftKey) {
        try {
          localStorage.removeItem(draftKey);
        } catch {
          /* Finishing must not fail after the workout was saved. */
        }
      }
      await clientApi("/api/Workouts/draft", { method: "DELETE" }).catch(
        () => {},
      );
      resetSession();
      appToast.success("Workout finished");
      await reloadHistory();
      router.refresh();
    } catch (error) {
      appToast.error(error, "Could not finish workout");
    } finally {
      finishingRef.current = false;
      setFinishing(false);
    }
  }

  function openEditor(seed: TemplateSeed) {
    setTemplateSeed(seed);
    setSummary(null);
    selectTab("templates");
  }

  if (summary)
    return (
      <PostWorkout
        summary={summary}
        defaultPublish={defaultPublishWorkouts}
        onSaveAsTemplate={() =>
          openEditor(
            seedFromWorkout({
              name: summary.draft.name,
              exercises: summary.draft.exercises.map((exercise) => ({
                exerciseId: exercise.exerciseId,
                exerciseName: exercise.name,
                muscleGroup: exercise.muscleGroup,
                tracking: exercise.tracking,
                supersetWithNext: exercise.supersetWithNext,
                sets: exercise.sets.map((set) => ({
                  reps: set.repsCompleted ?? set.targetReps,
                  weightKg: set.weightKg,
                  durationSeconds: set.durationSeconds ?? set.targetSeconds,
                  distanceMeters:
                    set.distanceMeters ?? set.targetDistanceMeters,
                })),
              })),
            }),
          )
        }
        onClose={() => {
          setSummary(null);
          selectTab("history");
        }}
      />
    );

  const inSession = sessionStarted || draft.exercises.length > 0;

  return (
    <div className="space-y-6 lg:space-y-8" data-testid="workouts-page">
      <GamificationToaster
        streak={feedback.streak}
        unlockedAchievements={feedback.unlockedAchievements}
      />
      {resume && (
        <ResumePrompt
          onResume={() => {
            dispatch({ type: "replace", draft: resume });
            setSessionStarted(true);
            setResume(null);
            selectTab("log");
          }}
          onDiscard={async () => {
            // A draft kept only on this device has nothing on the server.
            await clientApi("/api/Workouts/draft", { method: "DELETE" }).catch(
              (error: unknown) => {
                if (!(error instanceof ApiError && error.status === 404))
                  throw error;
              },
            );
            if (draftKey) {
              try {
                localStorage.removeItem(draftKey);
              } catch {
                /* The server draft is already gone. */
              }
            }
            setResume(null);
          }}
        />
      )}
      <header className="flex flex-col gap-5 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-3xl font-semibold tracking-tight">
            {sessionOnly ? "Workout" : "Workouts"}
          </h1>
          <p className="mt-2 text-sm text-muted-foreground" role="status">
            {editing
              ? "Change the sets, then save."
              : saveState === "saving"
                ? "Saving session…"
                : saveState === "saved"
                  ? "Session saved"
                  : saveState === "local"
                    ? "Saved on this device. Could not sync; keep this tab open and retry when connected."
                    : saveState === "unsaved"
                      ? "Could not save this session. Keep this tab open and try again."
                      : inSession
                        ? "Record your sets as you go."
                        : "Choose a starting point, then record your sets as you go."}
          </p>
          {!editing && (saveState === "local" || saveState === "unsaved") && (
            <button
              className="text-link"
              onClick={() => dispatch({ type: "replace", draft: { ...draft } })}
            >
              Retry save
            </button>
          )}
        </div>
        {!sessionOnly && tab !== "log" && (
          <button className="btn-primary" onClick={() => selectTab("log")}>
            {inSession ? "Back to your workout" : "Start workout"}
          </button>
        )}
      </header>
      {!sessionOnly && (
        <nav className="period-tabs !mb-0" aria-label="Workouts">
          {(["history", "log", "templates", "stats"] as Tab[]).map((value) => (
            <a
              key={value}
              href={`/workouts?tab=${value}`}
              aria-current={tab === value ? "page" : undefined}
              className="capitalize"
              onClick={(event) => {
                event.preventDefault();
                selectTab(value);
              }}
            >
              {value === "log" ? "Log" : value}
            </a>
          ))}
        </nav>
      )}
      {tab === "history" && (
        <WorkoutHistory
          workouts={history.items}
          totalCount={history.totalCount}
          loadingMore={loadingMore}
          onRepeat={repeat}
          onEdit={edit}
          onSaveAsTemplate={(workout) => openEditor(seedFromWorkout(workout))}
          onLoadMore={loadMore}
        />
      )}
      {tab === "templates" &&
        (templateSeed ? (
          <TemplateEditor
            key={templateSeed.id ?? "new"}
            seed={templateSeed}
            onCancel={() => setTemplateSeed(null)}
            onSaved={async () => {
              setTemplateSeed(null);
              await reloadTemplates().catch(() => router.refresh());
            }}
          />
        ) : (
          <TemplateList
            templates={templates}
            onStart={template}
            onNew={() => setTemplateSeed({ name: "", exercises: [] })}
            onEdit={(item) => setTemplateSeed(seedFromTemplate(item))}
            onCopy={async (item) => {
              try {
                const copy = await clientApi<{ id: string }>(
                  `/api/WorkoutTemplates/${item.id}/duplicate`,
                  { method: "POST" },
                );
                const list = await reloadTemplates();
                const created = list.find((entry) => entry.id === copy.id);
                if (created) setTemplateSeed(seedFromTemplate(created));
                appToast.success("Copied. Change it, then save.");
              } catch (error) {
                appToast.error(error, "Could not copy the template");
              }
            }}
            onDelete={async (item) => {
              await clientApi(`/api/WorkoutTemplates/${item.id}`, {
                method: "DELETE",
              });
              await reloadTemplates();
            }}
          />
        ))}
      {tab === "stats" && initialStats && <WorkoutStats stats={initialStats} />}
      {tab === "log" &&
        (!inSession ? (
          <StartWorkoutPanel
            templates={templates}
            lastWorkout={history.items[0]}
            onTemplate={template}
            onRepeat={repeat}
            onEmpty={empty}
          />
        ) : (
          <ActiveWorkout
            draft={draft}
            dispatch={dispatch}
            restRemaining={restRemaining}
            onFinish={finish}
            onCancelEdit={editing ? resetSession : undefined}
            finishing={finishing}
            recent={recent}
          />
        ))}
    </div>
  );
}
