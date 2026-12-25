import IntentLink from "@/components/motion/IntentLink";
import { NAV_FORWARD } from "@/components/motion/DirectionalTransition";
import type { MealPlanDetail } from "@/lib/api/mealPlans";
import { dayIndexFor } from "@/lib/planning/rules";
import { slugOf } from "@/lib/slug";
import { dayLabel, planWeek } from "./planWeek";

const kcal = (value: number) => Math.round(value).toLocaleString("en-US");

/**
 * The active plan's week at a glance: one column per day with the energy the
 * plan holds for it, the calorie target as one dashed line across the week,
 * and today in teal. A column opens the plan on that day. Every figure is the
 * API's; the bar heights only share one scale so the days compare.
 */
export default function WeekStrip({
  plan,
  today,
}: {
  plan: MealPlanDetail;
  today: string;
}) {
  const week = planWeek(plan.days, dayIndexFor(plan, today)).filter(
    (day): day is typeof day & { date: string } => !!day.date,
  );
  if (week.length === 0) return null;
  const target = plan.effectiveTargets.calories.value ?? null;
  // One axis for the whole week: the largest day, or the target if higher,
  // with a little headroom so the target line never sits on the top edge and
  // reads as a rule under the day names (#327).
  const top =
    Math.max(target ?? 0, ...week.map((day) => day.totals.calories)) * 1.15;
  const share = (value: number) => (top > 0 ? (value / top) * 100 : 0);
  return (
    <section
      aria-labelledby="week-title"
      aria-describedby="week-legend"
      data-testid="plan-week"
    >
      <header className="log-section-header">
        <h2 id="week-title">This week</h2>
        <span id="week-legend" className="text-sm text-muted-foreground">
          Planned kcal
          {target != null && (
            <>
              {" · "}
              <span
                aria-hidden="true"
                className="inline-block w-4 border-t border-dashed border-muted-foreground align-middle"
              />{" "}
              target {kcal(target)}
            </>
          )}
        </span>
      </header>
      <ol className="grid grid-cols-7 border-b border-border">
        {week.map((day) => {
          const label = dayLabel(day.date);
          const isToday = day.date === today;
          const planned = day.entryCount > 0;
          const spoken = planned
            ? `${kcal(day.totals.calories)}${target != null ? ` of ${kcal(target)}` : ""} kcal planned`
            : "nothing planned";
          return (
            <li key={day.dayIndex} className="min-w-0">
              <IntentLink
                href={`/meal-plan/${slugOf(plan)}?day=${day.date}`}
                transitionTypes={NAV_FORWARD}
                aria-current={isToday ? "date" : undefined}
                className="group flex min-h-11 flex-col items-center px-0.5 pt-2 pb-2.5 text-center transition-colors duration-instant hover:bg-muted"
              >
                <span className="sr-only">
                  {`${label.full}${isToday ? ", today" : ""}: ${spoken}`}
                </span>
                <span
                  aria-hidden="true"
                  className={`text-xs ${isToday ? "font-semibold text-teal" : "text-muted-foreground"}`}
                >
                  {label.weekday}
                </span>
                <span
                  aria-hidden="true"
                  className={`text-sm tabular-nums ${isToday ? "font-semibold text-teal" : ""}`}
                >
                  {label.day}
                </span>
                <span className="relative mt-3 flex h-24 w-full items-end justify-center border-b border-border md:h-28">
                  {target != null && top > 0 && (
                    <span
                      aria-hidden="true"
                      className="absolute inset-x-[20%] border-t border-dashed border-muted-foreground"
                      style={{ bottom: `${share(target)}%` }}
                    />
                  )}
                  {planned && (
                    <span
                      aria-hidden="true"
                      className={`w-3 max-w-[40%] rounded-t-[3px] md:w-6 ${isToday ? "bg-teal" : "bg-foreground/60"}`}
                      style={{ height: `${share(day.totals.calories)}%` }}
                    />
                  )}
                </span>
                <span
                  aria-hidden="true"
                  className="mt-1.5 text-xs tabular-nums text-muted-foreground"
                >
                  {planned ? kcal(day.totals.calories) : "—"}
                </span>
              </IntentLink>
            </li>
          );
        })}
      </ol>
    </section>
  );
}
