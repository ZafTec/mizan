import Link from "next/link";
import { Suspense, ViewTransition } from "react";
import { rowMotion } from "@/components/motion/list";
import { Plus, ChevronRight } from "lucide-react";
import { getUserServer } from "@/helper/session";
import {
  getDayDiary,
  getLogGoal,
  getQuickItems,
  getLogMeasurements,
  getLogWorkouts,
  type DayDiary,
  type LogMeal,
} from "@/data/log";
import { dateInTimeZone, formatLogDate, isLogDate } from "@/lib/log-date";
import {
  defaultMealTypeForHour,
  formatMealType,
  MEAL_TYPES,
} from "@/lib/utils/mealType";
import QuickRow from "@/components/log/QuickRow";
import DraftBar from "@/components/log/DraftBar";
import FocusMeal from "@/components/log/FocusMeal";
import DateNavigator from "@/components/log/DateNavigator";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import EditLogEntry from "@/components/log/EditLogEntry";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import SaveMealAsRecipe from "@/components/logging/SaveMealAsRecipe";
import ResumeWorkoutBanner from "@/components/context/ResumeWorkoutBanner";
import TrainerStrip from "@/components/context/TrainerStrip";
import TodayPlan from "@/components/planning/TodayPlan";

export const metadata = { title: "Today · Mizan" };

function MealRow({
  entry,
  date,
  today,
}: {
  entry: LogMeal;
  date: string;
  today: string;
}) {
  return (
    <div className="grid min-h-[78px] grid-cols-[minmax(0,1fr)_auto_36px_36px] items-center gap-3 border-b border-border py-2.5 pr-0 pl-3 text-[14px] max-sm:gap-1 max-sm:pl-1 [&_.icon-button]:w-9 [&_.icon-button-destructive]:w-9">
      <div className="min-w-0">
        <p className="font-medium break-words">{entry.name}</p>
        <p className="text-muted-foreground text-xs mt-1">
          {entry.amountGrams != null
            ? `${Math.round(entry.amountGrams * 10) / 10} g`
            : `${entry.servings} ${entry.servings === 1 ? "serving" : "servings"}`}{" "}
          · {Math.round(entry.proteinGrams ?? 0)} g protein
        </p>
      </div>
      <p className="tabular-nums text-sm whitespace-nowrap">
        {Math.round(entry.calories ?? 0).toLocaleString()}{" "}
        <span className="text-muted-foreground text-xs">kcal</span>
      </p>
      <EditLogEntry
        id={entry.id}
        name={entry.name}
        amountGrams={entry.amountGrams}
        servings={entry.servings}
        mealType={entry.mealType}
        date={date}
        today={today}
      />
      <DeleteLogEntry id={entry.id} name={entry.name} />
    </div>
  );
}

/** The rows of one meal. A logged recipe folds its ingredient rows under the total the API sent for it. */
function MealEntries({
  entries,
  groups,
  date,
  today,
}: {
  entries: LogMeal[];
  groups: DayDiary["groups"];
  date: string;
  today: string;
}) {
  const seen = new Set<string>();
  return entries.map((entry) => {
    if (!entry.groupId)
      return (
        <ViewTransition key={entry.id} {...rowMotion}>
          <MealRow entry={entry} date={date} today={today} />
        </ViewTransition>
      );
    if (seen.has(entry.groupId)) return null;
    seen.add(entry.groupId);
    const group = entries.filter((item) => item.groupId === entry.groupId);
    return (
      <ViewTransition key={entry.groupId} {...rowMotion}>
        <details className="border-b border-border">
          <summary className="flex cursor-pointer items-center justify-between gap-4 px-3 py-4 text-[14px]">
            <span className="min-w-0 break-words font-medium">
              {entry.groupName || "Recipe"}
              <span className="block text-xs font-normal text-muted-foreground mt-1">
                {group.length} ingredients · Show details
              </span>
            </span>
            <span
              className="tabular-nums text-sm whitespace-nowrap"
              data-testid="recipe-group-calories"
            >
              {Math.round(
                groups.find((g) => g.groupId === entry.groupId)?.totals
                  .calories ?? 0,
              )}{" "}
              <span className="text-xs text-muted-foreground">kcal</span>
            </span>
          </summary>
          <div className="pl-4">
            {group.map((item) => (
              <MealRow key={item.id} entry={item} date={date} today={today} />
            ))}
            <div className="flex justify-end py-2">
              <DeleteLogEntry
                kind="MealGroup"
                id={entry.groupId}
                name={entry.groupName || "This recipe"}
              />
            </div>
          </div>
        </details>
      </ViewTransition>
    );
  });
}

export default async function TodayPage({
  searchParams,
}: {
  searchParams: Promise<{ date?: string }>;
}) {
  const [user, params] = await Promise.all([getUserServer(), searchParams]);
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  const date =
    isLogDate(params.date) && params.date <= today ? params.date : today;
  // The slot the person is in now, for Today's quick row.
  const slot = defaultMealTypeForHour(
    Number(
      new Intl.DateTimeFormat("en-GB", {
        timeZone: user.timeZoneId || "UTC",
        hour: "numeric",
        hourCycle: "h23",
      }).format(new Date()),
    ),
  );
  const [diary, goal, workouts, measurements, quick] = await Promise.all([
    getDayDiary(date),
    getLogGoal(),
    getLogWorkouts(date, date),
    getLogMeasurements(date, date),
    date === today ? getQuickItems(slot, today) : Promise.resolve([]),
  ]);
  const currentHour = Number(
    new Intl.DateTimeFormat("en-GB", {
      timeZone: user.timeZoneId || "UTC",
      hour: "numeric",
      hourCycle: "h23",
    }).format(new Date()),
  );
  const pacePercent = Math.min(
    95,
    Math.max(8, Math.round((currentHour / 22) * 100)),
  );
  const caloriesTarget = goal?.targetCalories ?? 0;
  const caloriesDiff =
    caloriesTarget > 0
      ? Math.round(caloriesTarget - diary.totals.calories)
      : null;
  const isCompletelyEmpty =
    diary.entries.length === 0 &&
    workouts.length === 0 &&
    measurements.length === 0 &&
    !goal;
  const nutrients = [
    {
      name: "Protein",
      value: diary.totals.protein,
      target: goal?.targetProteinGrams,
      unit: "g",
      color: "var(--protein)",
    },
    {
      name: "Carbs",
      value: diary.totals.carbs,
      target: goal?.targetCarbsGrams,
      unit: "g",
      color: "var(--carbs)",
    },
    {
      name: "Fat",
      value: diary.totals.fat,
      target: goal?.targetFatGrams,
      unit: "g",
      color: "var(--fat)",
    },
  ];
  const types = [
    ...MEAL_TYPES,
    ...diary.entries
      .map((entry) => entry.mealType.toUpperCase())
      .filter((type) => !(MEAL_TYPES as readonly string[]).includes(type)),
  ];
  return (
    <div className="log-page">
      <header className="log-page-header">
        <div>
          <h1>
            {date === today
              ? "Today"
              : formatLogDate(date, { weekday: "long" })}
          </h1>
          <p className="text-muted-foreground mt-1.5">
            {formatLogDate(date, {
              weekday: date === today ? "long" : undefined,
              month: "long",
              day: "numeric",
              year: "numeric",
            })}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <DateNavigator date={date} today={today} />
        </div>
      </header>
      {date === today && (
        <Suspense fallback={null}>
          <ResumeWorkoutBanner />
          <TrainerStrip />
        </Suspense>
      )}
      {isCompletelyEmpty ? (
        <section
          aria-label="Get started"
          className="mb-8 border-t-[1.5px] border-b border-t-foreground border-b-border py-6 sm:py-8"
        >
          <p className="eyebrow">Ready when you are</p>
          <h2 className="mt-2 text-xl font-semibold tracking-tight sm:text-2xl">
            Log your first entry in 10 seconds
          </h2>
          <p className="mt-2 max-w-lg text-sm leading-relaxed text-muted-foreground">
            Start with one meal — search, type a sentence, or snap a photo. No
            zero-filled dashboard until you have something to track.
          </p>
          <div className="mt-5 flex flex-col gap-2.5 sm:flex-row">
            <LogEntryButton
              kind="meal"
              date={date}
              className="btn-primary min-h-11 justify-center"
            >
              Log your first meal
            </LogEntryButton>
            <Link
              href="/goal"
              className="btn-secondary min-h-11 justify-center"
            >
              Set daily targets
            </Link>
          </div>
          <div className="mt-6 border-t border-border">
            <LogEntryButton
              kind="measurement"
              date={date}
              className="flex min-h-13 w-full items-center justify-between gap-3 border-b border-border py-2 text-left text-sm hover:bg-muted px-1"
            >
              <span>
                <span className="block font-medium">Log a weigh-in</span>
                <span className="block text-xs text-muted-foreground">
                  Starts your weight trend
                </span>
              </span>
              <ChevronRight
                size={16}
                className="shrink-0 text-muted-foreground"
                aria-hidden="true"
              />
            </LogEntryButton>
            <LogEntryButton
              kind="workout"
              date={date}
              className="flex min-h-13 w-full items-center justify-between gap-3 border-b border-border py-2 text-left text-sm hover:bg-muted px-1"
            >
              <span>
                <span className="block font-medium">Start a workout</span>
                <span className="block text-xs text-muted-foreground">
                  Pick a template or add exercises as you lift
                </span>
              </span>
              <ChevronRight
                size={16}
                className="shrink-0 text-muted-foreground"
                aria-hidden="true"
              />
            </LogEntryButton>
            <Link
              href="/profile/settings/telegram"
              className="flex min-h-13 w-full items-center justify-between gap-3 border-b border-border py-2 text-left text-sm hover:bg-muted px-1"
            >
              <span>
                <span className="block font-medium">Connect Telegram</span>
                <span className="block text-xs text-muted-foreground">
                  Send a meal photo and confirm in one tap
                </span>
              </span>
              <ChevronRight
                size={16}
                className="shrink-0 text-muted-foreground"
                aria-hidden="true"
              />
            </Link>
          </div>
        </section>
      ) : (
        <section
          aria-label="Daily nutrition"
          className="mb-8 grid grid-cols-1 items-center gap-6 border-t-[1.5px] border-b border-t-foreground border-b-border pt-5 pb-6 lg:grid-cols-[1.15fr_1.85fr] lg:gap-10"
        >
          <div>
            <p className="eyebrow">
              {caloriesTarget > 0
                ? caloriesDiff !== null && caloriesDiff < 0
                  ? "Calories over"
                  : "Calories remaining"
                : "Calories"}
            </p>
            <p className="tabular-nums mt-1.5 text-[38px] leading-none font-semibold tracking-[-0.03em] sm:text-[44px]">
              {caloriesTarget > 0
                ? Math.abs(caloriesDiff ?? 0).toLocaleString()
                : Math.round(diary.totals.calories).toLocaleString()}
              <span className="ml-1.5 text-sm font-normal tracking-normal text-muted-foreground">
                {caloriesTarget > 0
                  ? caloriesDiff !== null && caloriesDiff < 0
                    ? "kcal over"
                    : "kcal left"
                  : "kcal"}
              </span>
            </p>
            {caloriesTarget > 0 ? (
              <>
                <div
                  className="relative mt-3 h-1.5 overflow-visible rounded-[1px] bg-muted"
                  role="meter"
                  aria-label="Calories"
                  aria-valuenow={Math.round(diary.totals.calories)}
                  aria-valuemin={0}
                  aria-valuemax={Math.max(
                    caloriesTarget,
                    Math.round(diary.totals.calories),
                  )}
                  aria-valuetext={`${Math.round(diary.totals.calories)} of ${caloriesTarget} kcal`}
                >
                  <span
                    className="block h-full rounded-[1px]"
                    style={{
                      width: `${Math.min(100, (diary.totals.calories / caloriesTarget) * 100)}%`,
                      background:
                        diary.totals.calories > caloriesTarget
                          ? "var(--destructive)"
                          : "var(--foreground)",
                    }}
                  />
                  {date === today && (
                    <span
                      aria-hidden="true"
                      className="absolute -top-1 -bottom-1 w-[2px] bg-chart-1"
                      style={{ left: `${pacePercent}%` }}
                    />
                  )}
                </div>
                <p className="tabular-nums mt-2 text-xs text-muted-foreground">
                  {Math.round(diary.totals.calories).toLocaleString()} /{" "}
                  {caloriesTarget.toLocaleString()} kcal eaten
                </p>
              </>
            ) : (
              <p className="mt-2 text-xs text-muted-foreground">
                <Link href="/goal" className="text-link">
                  Set your targets
                </Link>{" "}
                for remaining calories and pacing.
              </p>
            )}
          </div>
          <div className="grid grid-cols-3 gap-4 sm:gap-6">
            {nutrients.map((nutrient) => {
              const left =
                nutrient.target && nutrient.target > 0
                  ? Math.round(nutrient.target - nutrient.value)
                  : null;
              return (
                <div key={nutrient.name} className="min-w-0">
                  <div className="flex items-baseline justify-between gap-2 text-xs">
                    <span className="font-semibold text-foreground">
                      {nutrient.name}
                    </span>
                    {left !== null && (
                      <span className="tabular-nums text-muted-foreground max-sm:hidden">
                        {left >= 0
                          ? `${left} g left`
                          : `${Math.abs(left)} g over`}
                      </span>
                    )}
                  </div>
                  <p className="tabular-nums mt-1 mb-2 text-[20px] leading-tight font-semibold tracking-[-0.02em] sm:text-[22px]">
                    {Math.round(nutrient.value).toLocaleString()}
                    <span className="ml-1 text-xs font-normal text-muted-foreground">
                      {nutrient.target
                        ? `/ ${nutrient.target.toLocaleString()} ${nutrient.unit}`
                        : nutrient.unit}
                    </span>
                  </p>
                  {nutrient.target && nutrient.target > 0 ? (
                    <div
                      className="h-1 overflow-hidden rounded-[1px] bg-muted"
                      role="meter"
                      aria-label={nutrient.name}
                      aria-valuenow={Math.round(nutrient.value)}
                      aria-valuemin={0}
                      aria-valuemax={Math.max(
                        nutrient.target,
                        Math.round(nutrient.value),
                      )}
                      aria-valuetext={`${Math.round(nutrient.value)} of ${nutrient.target} ${nutrient.unit}`}
                    >
                      <span
                        className="block h-full"
                        style={{
                          width: `${Math.min(100, (nutrient.value / nutrient.target) * 100)}%`,
                          background: nutrient.color,
                        }}
                      />
                    </div>
                  ) : null}
                </div>
              );
            })}
          </div>
        </section>
      )}
      {date === today && (
        <QuickRow date={today} mealType={slot} items={quick} />
      )}
      <Suspense fallback={null}>
        <TodayPlan date={date} />
      </Suspense>
      <div className="grid grid-cols-[minmax(0,1.8fr)_minmax(240px,1fr)] gap-12 max-xl:gap-7 max-sm:grid-cols-1 max-sm:gap-9">
        <section aria-labelledby="meals-title">
          <header className="log-section-header">
            <h2 id="meals-title">Meals</h2>
            <LogEntryButton kind="meal" date={date} className="text-link">
              Add meal
            </LogEntryButton>
          </header>
          {diary.entries.length === 0 ? (
            <div className="log-empty">
              <p>Your meals go here.</p>
              <p className="text-muted-foreground text-sm mt-2">
                Say what you ate, add a photo, or search. You check it before it
                is saved.
              </p>
              <LogEntryButton
                kind="meal"
                date={date}
                className="btn-secondary mt-5"
              >
                Log your first meal
              </LogEntryButton>
            </div>
          ) : (
            types
              .filter((type, index) => types.indexOf(type) === index)
              .map((type) => {
                const entries = diary.entries.filter(
                  (entry) => entry.mealType.toUpperCase() === type,
                );
                if (!entries.length) return null;
                return (
                  <div
                    role="group"
                    aria-label={formatMealType(type)}
                    id={`meal-${type}`}
                    tabIndex={-1}
                    className="mt-6 scroll-mt-6 outline-none"
                    key={type}
                  >
                    <div className="meal-group-header">
                      <h3>{formatMealType(type)}</h3>
                      {(() => {
                        const mealTotals = diary.meals.find(
                          (meal) => meal.mealType === type,
                        )?.totals;
                        return (
                          <span className="tabular-nums flex items-center gap-1.5 text-xs text-muted-foreground">
                            <span
                              className="font-semibold text-foreground"
                              data-testid="meal-calories"
                            >
                              {Math.round(
                                mealTotals?.calories ?? 0,
                              ).toLocaleString()}{" "}
                              kcal
                            </span>
                            {mealTotals && (
                              <span className="max-sm:hidden">
                                · {Math.round(mealTotals.protein)}g P ·{" "}
                                {Math.round(mealTotals.carbs)}g C ·{" "}
                                {Math.round(mealTotals.fat)}g F
                              </span>
                            )}
                          </span>
                        );
                      })()}
                      <div className="ml-auto flex items-center gap-3">
                        {entries.length >= 2 && (
                          <SaveMealAsRecipe
                            date={date}
                            mealType={type}
                            itemCount={entries.length}
                          />
                        )}
                        <LogEntryButton
                          kind="meal"
                          date={date}
                          mealType={type}
                          className="text-link text-xs"
                          aria-label={`Add to ${formatMealType(type)}`}
                        >
                          Add
                        </LogEntryButton>
                      </div>
                    </div>
                    <MealEntries
                      entries={entries}
                      groups={diary.groups}
                      date={date}
                      today={today}
                    />
                  </div>
                );
              })
          )}
        </section>
        <div className="grid content-start gap-8 max-sm:gap-7">
          <section aria-labelledby="training-title">
            <header className="log-section-header">
              <h2 id="training-title">Training</h2>
            </header>
            {workouts.length ? (
              workouts.map((workout) => (
                <ViewTransition key={workout.id} {...rowMotion}>
                  <div className="py-4 border-b">
                    <div className="flex justify-between gap-3">
                      <h3 className="font-medium">
                        {workout.name || "Workout"}
                      </h3>
                      <DeleteLogEntry
                        kind="Workouts"
                        id={workout.id}
                        name={workout.name || "workout"}
                      />
                    </div>
                    <p className="text-muted-foreground text-sm mt-1">
                      {workout.exercises.length} exercise
                      {workout.exercises.length === 1 ? "" : "s"}
                      {workout.durationMinutes
                        ? ` · ${workout.durationMinutes} min`
                        : ""}
                    </p>
                    <details className="mt-3 text-sm">
                      <summary className="text-link">View sets</summary>
                      <ul className="mt-2 space-y-2">
                        {workout.exercises.map((exercise) => (
                          <li key={exercise.id}>
                            <span className="font-medium">
                              {exercise.exerciseName}
                            </span>
                            <p className="text-muted-foreground text-xs mt-1">
                              {exercise.sets
                                .filter((set) => set.completed)
                                .map(
                                  (set) =>
                                    `${set.reps ?? "–"} reps${set.weightKg != null ? ` × ${set.weightKg} kg` : ""}`,
                                )
                                .join(" · ") || "No completed sets"}
                            </p>
                          </li>
                        ))}
                      </ul>
                    </details>
                  </div>
                </ViewTransition>
              ))
            ) : (
              <div className="py-5">
                <p className="text-muted-foreground text-sm">
                  No workout logged for this day.
                </p>
                <LogEntryButton
                  kind="workout"
                  date={date}
                  className="text-link mt-3"
                >
                  Start a workout
                </LogEntryButton>
              </div>
            )}
          </section>
          <section aria-labelledby="measurements-title">
            <header className="log-section-header">
              <h2 id="measurements-title">Measurements</h2>
            </header>
            {measurements.length ? (
              measurements.map((measurement) => (
                <ViewTransition key={measurement.id} {...rowMotion}>
                  <div className="py-4 border-b">
                    <div className="flex justify-between gap-2">
                      <div>
                        {measurement.weightKg != null && (
                          <p className="tabular-nums text-2xl font-medium">
                            {measurement.weightKg}{" "}
                            <span className="text-sm font-normal text-muted-foreground">
                              kg
                            </span>
                          </p>
                        )}
                        {measurement.bodyFatPercentage != null && (
                          <p className="text-sm mt-1">
                            {measurement.bodyFatPercentage}% body fat
                          </p>
                        )}
                        {measurement.waistCm != null && (
                          <p className="text-sm mt-1">
                            {measurement.waistCm} cm waist
                          </p>
                        )}
                        {measurement.weightKg == null &&
                          measurement.bodyFatPercentage == null &&
                          measurement.waistCm == null && (
                            <p className="text-sm">
                              Body measurements recorded
                            </p>
                          )}
                      </div>
                      <DeleteLogEntry
                        kind="BodyMeasurements"
                        id={measurement.id}
                        name="measurement"
                      />
                    </div>
                    {measurement.notes && (
                      <p className="text-sm text-muted-foreground mt-2 break-words">
                        {measurement.notes}
                      </p>
                    )}
                  </div>
                </ViewTransition>
              ))
            ) : (
              <p className="text-muted-foreground text-sm py-5">
                No measurements logged for this day.
              </p>
            )}
            <LogEntryButton
              kind="measurement"
              date={date}
              className="text-link mt-3"
            >
              Add measurement
            </LogEntryButton>
          </section>
        </div>
      </div>
      <DraftBar userId={user.id} today={today} />
      <Suspense fallback={null}>
        <FocusMeal />
      </Suspense>
    </div>
  );
}
