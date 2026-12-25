import Link from "next/link";
import { getPlanDayServer } from "@/lib/api/mealPlans.server";
import { entryQuantity, entryTitle, slotLabel } from "@/lib/planning/rules";
import LogPlanEntryButton from "./LogPlanEntryButton";
import LogSlotButton from "./LogSlotButton";

/**
 * The plan entries for a day on /today by meal, with Log on each and Log all
 * on a meal with two or more entries left (#235). Absent when no
 * active plan covers the date: the API answers 404 `no_active_plan` and the
 * page shows nothing for it.
 */
export default async function TodayPlan({ date }: { date: string }) {
  const view = await getPlanDayServer(date);
  if (!view || view.day.entryCount === 0) return null;
  return (
    <section aria-labelledby="plan-title" className="mb-10">
      <header className="log-section-header">
        <h2 id="plan-title">Today&apos;s plan</h2>
        <Link
          href={`/meal-plan/${view.planSlug || view.planId}`}
          className="text-link text-sm"
        >
          {view.planName || "Open plan"}
        </Link>
      </header>
      {view.day.slots
        .filter((slot) => slot.entries.length > 0)
        .map((slot) => {
          const toLog = slot.entries
            .filter(
              (entry) =>
                !entry.logged &&
                (entry.kind === "Recipe" || entry.kind === "Food"),
            )
            .map((entry) => entry.id);
          return (
            <div key={slot.slot} className="mt-4">
              <div className="meal-group-header">
                <h3>{slotLabel(slot.slot)}</h3>
                {toLog.length >= 2 && (
                  <LogSlotButton
                    planId={view.planId}
                    entryIds={toLog}
                    label={slotLabel(slot.slot)}
                  />
                )}
              </div>
              <ul>
                {slot.entries.map((entry) => (
                  <li key={entry.id} className="ledger-row">
                    <span className="min-w-0 flex-1">
                      <span className="block font-medium break-words">
                        {entryTitle(entry)}
                      </span>
                      {entryQuantity(entry) && (
                        <span className="mt-0.5 block text-xs text-muted-foreground">
                          {entryQuantity(entry)}
                        </span>
                      )}
                    </span>
                    {entry.nutrition && (
                      <span className="tabular-nums whitespace-nowrap text-sm">
                        {Math.round(entry.nutrition.calories).toLocaleString()}{" "}
                        <span className="text-xs text-muted-foreground">
                          kcal
                        </span>
                      </span>
                    )}
                    <LogPlanEntryButton planId={view.planId} entry={entry} />
                  </li>
                ))}
              </ul>
            </div>
          );
        })}
      <p className="tabular-nums mt-2 text-xs text-muted-foreground">
        {view.day.loggedCount} of {view.day.entryCount} logged
        {view.rules.eatingWindowEnd
          ? ` · eating window closes at ${view.rules.eatingWindowEnd.slice(0, 5)}`
          : ""}
      </p>
    </section>
  );
}
