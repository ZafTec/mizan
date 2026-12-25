import Link from "next/link";
import { ChevronLeft, ChevronRight } from "lucide-react";
import { getUserServer } from "@/helper/session";
import {
  getLogGoal,
  getLogNutrition,
  getLogWorkouts,
  getLogMeasurements,
} from "@/data/log";
import {
  dateInTimeZone,
  isLogDate,
  shiftDate,
  formatLogDate,
} from "@/lib/log-date";
import DateNavigator from "@/components/log/DateNavigator";

export const metadata = { title: "History · Mizan" };

export default async function HistoryPage({
  searchParams,
}: {
  searchParams: Promise<{ end?: string }>;
}) {
  const [user, params] = await Promise.all([getUserServer(), searchParams]);
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  const end = isLogDate(params.end) && params.end <= today ? params.end : today;
  const start = shiftDate(end, -13);
  const [nutrition, workouts, measurements, goal] = await Promise.all([
    getLogNutrition(14, end),
    getLogWorkouts(start, end),
    getLogMeasurements(start, end),
    getLogGoal(),
  ]);
  const days = Array.from({ length: 14 }, (_, index) => shiftDate(end, -index));
  const adherenceDays = [...days].reverse();
  const loggedDays = nutrition.filter((d) => d.calories > 0);
  const avgCalories = loggedDays.length
    ? Math.round(
        loggedDays.reduce((s, d) => s + d.calories, 0) / loggedDays.length,
      )
    : null;
  const avgProtein = loggedDays.length
    ? Math.round(
        loggedDays.reduce((s, d) => s + d.protein, 0) / loggedDays.length,
      )
    : null;
  const calTarget = goal?.targetCalories ?? null;

  return (
    <div className="log-page">
      <header className="log-page-header">
        <div>
          <h1>History</h1>
          <p className="text-muted-foreground mt-1.5">
            {formatLogDate(start, { month: "short", day: "numeric" })} –{" "}
            {formatLogDate(end, {
              month: "short",
              day: "numeric",
              year: "numeric",
            })}{" "}
            · Open any day to review or edit.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <DateNavigator date={end} today={today} />
          <div className="flex gap-1">
            <Link
              href={`/history?end=${shiftDate(start, -1)}`}
              className="icon-button border border-border"
              aria-label="Previous two weeks"
            >
              <ChevronLeft size={18} />
            </Link>
            {end < today ? (
              <Link
                href={`/history?end=${shiftDate(end, 14) > today ? today : shiftDate(end, 14)}`}
                className="icon-button border border-border"
                aria-label="Next two weeks"
              >
                <ChevronRight size={18} />
              </Link>
            ) : (
              <button
                disabled
                className="icon-button border border-border"
                aria-label="Next two weeks"
              >
                <ChevronRight size={18} />
              </button>
            )}
          </div>
        </div>
      </header>

      <section
        aria-label="14-day summary"
        className="mb-6 grid grid-cols-2 gap-5 border-t-[1.5px] border-b border-t-foreground border-b-border py-4 sm:grid-cols-4 sm:gap-6"
      >
        <div>
          <p className="eyebrow">Days logged</p>
          <p className="tabular-nums mt-1.5 text-[24px] leading-none font-semibold">
            {loggedDays.length}
            <span className="ml-1 text-xs font-normal text-muted-foreground">
              / 14
            </span>
          </p>
        </div>
        <div>
          <p className="eyebrow">Avg calories</p>
          <p className="tabular-nums mt-1.5 text-[24px] leading-none font-semibold">
            {avgCalories !== null ? avgCalories.toLocaleString() : "—"}
            {avgCalories !== null && (
              <span className="ml-1 text-xs font-normal text-muted-foreground">
                kcal
              </span>
            )}
          </p>
        </div>
        <div>
          <p className="eyebrow">Avg protein</p>
          <p className="tabular-nums mt-1.5 text-[24px] leading-none font-semibold">
            {avgProtein !== null ? avgProtein : "—"}
            {avgProtein !== null && (
              <span className="ml-1 text-xs font-normal text-muted-foreground">
                g
              </span>
            )}
          </p>
        </div>
        <div>
          <p className="eyebrow">Workouts</p>
          <p className="tabular-nums mt-1.5 text-[24px] leading-none font-semibold">
            {workouts.length}
          </p>
        </div>
      </section>

      <section
        aria-label="14-day adherence strip"
        className="mb-7 grid grid-cols-7 gap-1.5 sm:grid-cols-14"
      >
        {adherenceDays.map((date) => {
          const food = nutrition.find((d) => d.date.slice(0, 10) === date);
          const ratio =
            food && calTarget && calTarget > 0
              ? Math.min(100, Math.round((food.calories / calTarget) * 100))
              : food
                ? 100
                : 0;
          const over = Boolean(
            food && calTarget && food.calories > calTarget * 1.05,
          );
          const weekday = formatLogDate(date, { weekday: "narrow" });
          const dayNum = Number(date.slice(8, 10));
          return (
            <Link
              key={date}
              href={`/today?date=${date}`}
              className={`rounded-[2px] border bg-card px-1 py-2 text-center transition-colors hover:bg-muted ${
                date === today ? "border-foreground" : "border-border"
              }`}
            >
              <span className="sr-only">Jump to {formatLogDate(date)}</span>
              <span
                aria-hidden="true"
                className="block text-[10px] font-semibold text-muted-foreground"
              >
                {weekday}
              </span>
              <span
                aria-hidden="true"
                className="tabular-nums mt-0.5 block text-[13px] font-semibold"
              >
                {dayNum}
              </span>
              <span className="mx-1.5 mt-1.5 block h-1 overflow-hidden rounded-[1px] bg-muted">
                {ratio > 0 && (
                  <span
                    className="block h-full"
                    style={{
                      width: `${ratio}%`,
                      background:
                        date === today
                          ? "var(--foreground)"
                          : over
                            ? "var(--carbs)"
                            : "var(--teal)",
                    }}
                  />
                )}
              </span>
            </Link>
          );
        })}
      </section>

      <div className="border-t-[1.5px] border-t-foreground">
        {days.map((date) => {
          const food = nutrition.find((day) => day.date.slice(0, 10) === date);
          const training = workouts.filter(
            (workout) => workout.workoutDate.slice(0, 10) === date,
          );
          const body = measurements.filter(
            (measurement) => measurement.date.slice(0, 10) === date,
          );
          const isEmpty = !food && training.length === 0 && body.length === 0;
          const ratio =
            food && calTarget && calTarget > 0
              ? Math.min(100, (food.calories / calTarget) * 100)
              : null;
          const status = !food
            ? null
            : date === today
              ? "In progress"
              : calTarget
                ? food.calories <= calTarget * 1.08 &&
                  food.calories >= calTarget * 0.8
                  ? "On target"
                  : food.calories > calTarget * 1.08
                    ? "Over"
                    : "Under"
                : "Logged";
          return (
            <Link
              className={`grid grid-cols-[minmax(0,1.1fr)_minmax(0,1.4fr)_minmax(0,1fr)_auto_20px] items-center gap-4 border-b border-border transition-colors hover:bg-muted max-sm:grid-cols-[1fr_1fr_16px] max-sm:gap-x-3 max-sm:gap-y-1.5 max-sm:px-2 ${
                isEmpty
                  ? "bg-surface-inset/50 px-3 py-2.5 text-muted-foreground"
                  : "px-3 py-4"
              }`}
              href={`/today?date=${date}`}
              key={date}
            >
              <div>
                <p className={isEmpty ? "text-[13px]" : "font-semibold"}>
                  <span className="sr-only">View log for </span>
                  {date === today
                    ? "Today"
                    : formatLogDate(date, { weekday: "long" })}
                </p>
                <p className="text-xs text-muted-foreground mt-0.5">
                  {formatLogDate(date, { month: "short", day: "numeric" })}
                </p>
              </div>
              <div>
                {food ? (
                  <>
                    <p className="tabular-nums text-[13.5px]">
                      <span className="font-semibold">
                        {Math.round(food.calories).toLocaleString()} kcal
                      </span>{" "}
                      <span className="text-muted-foreground text-xs">
                        · {Math.round(food.protein)} g protein
                      </span>
                    </p>
                    {ratio !== null && (
                      <div className="mt-1.5 h-1 max-w-[240px] overflow-hidden rounded-[1px] bg-muted">
                        <span
                          className="block h-full"
                          style={{
                            width: `${ratio}%`,
                            background:
                              date === today
                                ? "var(--foreground)"
                                : "var(--teal)",
                          }}
                        />
                      </div>
                    )}
                  </>
                ) : (
                  <p className="text-xs text-muted-foreground">
                    No meals logged
                  </p>
                )}
              </div>
              <div className="flex flex-wrap gap-x-3 gap-y-1 text-[13px] max-sm:col-[2] max-sm:text-xs">
                {training.length > 0 && (
                  <span>
                    {training.length}{" "}
                    {training.length === 1 ? "workout" : "workouts"}
                  </span>
                )}
                {body.length > 0 && (
                  <span className="tabular-nums font-medium">
                    {body[0].weightKg != null
                      ? `${body[0].weightKg.toLocaleString(undefined, { maximumFractionDigits: 1 })} kg`
                      : "Measurements"}
                  </span>
                )}
                {!training.length && !body.length && (
                  <span className="text-muted-foreground">—</span>
                )}
              </div>
              <div className="max-sm:hidden">
                {status ? (
                  <span className="inline-flex items-center rounded-[2px] border border-teal/30 bg-teal-soft px-2 py-0.5 text-[11px] font-medium text-teal whitespace-nowrap">
                    {status}
                  </span>
                ) : (
                  <span className="text-xs font-medium text-teal">Add</span>
                )}
              </div>
              <ChevronRight
                size={16}
                aria-hidden="true"
                className="text-muted-foreground max-sm:col-[3] max-sm:row-[1/3]"
              />
            </Link>
          );
        })}
      </div>
      <p className="text-xs text-muted-foreground mt-4">
        Open any day to review or add to its log.
      </p>
    </div>
  );
}
