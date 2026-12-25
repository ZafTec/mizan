import { Suspense } from "react";
import { getUserServer } from "@/helper/session";
import { dateInTimeZone, isLogDate, formatLogDate } from "@/lib/log-date";
import {
  defaultMealTypeForHour,
  MEAL_TYPES,
  formatMealType,
} from "@/lib/utils/mealType";
import {
  getDayDiary,
  getHydrationDay,
  getLogGoal,
  getLogWorkouts,
  getLogMeasurements,
  getQuickItems,
} from "@/data/log";
import DateNavigator from "@/components/log/DateNavigator";
import ResumeWorkoutBanner from "@/components/context/ResumeWorkoutBanner";
import TrainerStrip from "@/components/context/TrainerStrip";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import QuickRow from "@/components/log/QuickRow";
import WaterLog from "@/components/hydration/WaterLog";
import TodayPlan from "@/components/planning/TodayPlan";
import { EmptyState } from "@/components/ui/states";
import { SaveMealAsRecipe } from "@/components/logging/SaveMealAsRecipe";
import DraftBar from "@/components/log/DraftBar";
import FocusMeal from "@/components/log/FocusMeal";
import { DailyNutrition } from "./DailyNutrition";
import { DayMeasurements } from "./DayMeasurements";
import { DayTraining } from "./DayTraining";
import { GetStarted } from "./GetStarted";
import { MealEntries } from "./MealEntries";

export const metadata = { title: "Today · Mizan" };

export default async function TodayPage({
  searchParams,
}: {
  searchParams: Promise<{ date?: string }>;
}) {
  const [user, params] = await Promise.all([getUserServer(), searchParams]);
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  const date =
    isLogDate(params.date) && params.date <= today ? params.date : today;
  const hour = Number(
    new Intl.DateTimeFormat("en-GB", {
      timeZone: user.timeZoneId || "UTC",
      hour: "numeric",
      hourCycle: "h23",
    }).format(new Date()),
  );
  // The slot the person is in now, for Today's quick row.
  const slot = defaultMealTypeForHour(hour);
  const [diary, goal, workouts, measurements, water, quick] = await Promise.all(
    [
      getDayDiary(date),
      getLogGoal(),
      getLogWorkouts(date, date),
      getLogMeasurements(date, date),
      getHydrationDay(date),
      date === today ? getQuickItems(slot, today) : Promise.resolve([]),
    ],
  );
  const isCompletelyEmpty =
    diary.entries.length === 0 &&
    workouts.length === 0 &&
    measurements.length === 0 &&
    !goal;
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
        <GetStarted date={date} />
      ) : (
        <DailyNutrition
          totals={diary.totals}
          goal={goal}
          hour={date === today ? hour : null}
        />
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
            <EmptyState
              title="Your meals go here"
              action={
                <LogEntryButton
                  kind="meal"
                  date={date}
                  className="btn-secondary"
                >
                  Log your first meal
                </LogEntryButton>
              }
            >
              Say what you ate, add a photo, or search. You check it before it
              is saved.
            </EmptyState>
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
          <WaterLog
            day={water}
            today={today}
            moveGlasses={!user.impersonation}
          />
          <DayTraining workouts={workouts} date={date} />
          <DayMeasurements measurements={measurements} date={date} />
        </div>
      </div>
      <DraftBar userId={user.id} today={today} />
      <Suspense fallback={null}>
        <FocusMeal />
      </Suspense>
    </div>
  );
}
