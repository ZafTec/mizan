import Link from "next/link";
import { Icon } from "@/components/ui/icon";
import { getUserServer } from "@/helper/session";
import { getStreak } from "@/data/achievement";
import { getDailyTotals, getTodayMeal } from "@/data/meal";
import { getCurrentGoal } from "@/data/goal";
import { getHydrationDay } from "@/data/log";
import { dateInTimeZone } from "@/lib/log-date";
import WaterLog from "@/components/hydration/WaterLog";

export const dynamic = "force-dynamic";

interface HabitRow {
  id: string;
  label: string;
  description: string;
  done: boolean;
  icon: Parameters<typeof Icon>[0]["name"];
  href?: string;
}

export default async function HabitsPage() {
  const user = await getUserServer();
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  const [goal, meals, totals, streak, water] = await Promise.all([
    getCurrentGoal(),
    getTodayMeal(),
    getDailyTotals(),
    getStreak(),
    getHydrationDay(today),
  ]);

  const mealsByType = new Set(
    meals.map((m) => m.mealType?.toLowerCase()).filter(Boolean),
  );
  const hitCalories =
    goal?.targetCalories && totals?.calories
      ? totals.calories >= goal.targetCalories * 0.8
      : false;
  const hitProtein =
    goal?.targetProteinGrams && totals?.protein
      ? totals.protein >= goal.targetProteinGrams * 0.8
      : false;

  const habits: HabitRow[] = [
    {
      id: "breakfast",
      label: "Log breakfast",
      description: "Start the day within 90 min of waking.",
      done: mealsByType.has("breakfast"),
      icon: "flame",
      href: "/meals/add",
    },
    {
      id: "lunch",
      label: "Log lunch",
      description: "Mid-day refuel. Aim for protein + fibre.",
      done: mealsByType.has("lunch"),
      icon: "cookingPot",
      href: "/meals/add",
    },
    {
      id: "dinner",
      label: "Log dinner",
      description: "Close the calorie ring comfortably.",
      done: mealsByType.has("dinner"),
      icon: "flame",
      href: "/meals/add",
    },
    {
      id: "calories",
      label: "Hit calorie target",
      description: "Within ±20% of your daily goal.",
      done: hitCalories,
      icon: "trendingUp",
      href: "/dashboard",
    },
    {
      id: "protein",
      label: "Hit protein target",
      description: "Protein is the anchor macro. Nail it first.",
      done: hitProtein,
      icon: "sparkles",
      href: "/goal",
    },
  ];

  const doneCount = habits.filter((h) => h.done).length;

  return (
    <div className="space-y-6 lg:space-y-8">
      <header className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div className="space-y-2">
          <p className="eyebrow">Daily cadence</p>
          <h1 className="text-3xl font-semibold tracking-tight text-foreground sm:text-4xl">
            Habits & hydration
          </h1>
          <p className="max-w-2xl text-sm text-muted-foreground">
            Daily check-ins to keep your streak alive.
          </p>
        </div>
        <div className="flex items-center gap-2">
          {streak && streak.currentStreak > 0 && (
            <div className="bg-transparent text-destructive inline-flex items-center gap-2 rounded-md px-4 py-2 text-sm font-semibold">
              <span>{streak.currentStreak}-day streak</span>
            </div>
          )}
        </div>
      </header>

      <div className="grid gap-6 lg:grid-cols-[1.5fr_1fr]">
        <section className="card overflow-visible p-6 sm:p-8">
          <header className="mb-4 flex items-center justify-between">
            <div>
              <h2 className="text-lg font-semibold text-foreground">
                Today's check-in
              </h2>
              <p className="text-xs text-muted-foreground">
                {doneCount} of {habits.length} complete
              </p>
            </div>
            <div
              className="relative h-12 w-12"
              style={{ transform: "rotate(-90deg)" }}
              aria-hidden="true"
            >
              <svg width="48" height="48" viewBox="0 0 48 48">
                <circle
                  cx="24"
                  cy="24"
                  r="20"
                  fill="transparent"
                  className="stroke-border"
                  strokeWidth="5"
                />
                <circle
                  cx="24"
                  cy="24"
                  r="20"
                  fill="transparent"
                  stroke="var(--teal)"
                  strokeWidth="5"
                  strokeLinecap="round"
                  strokeDasharray={2 * Math.PI * 20}
                  strokeDashoffset={
                    2 * Math.PI * 20 * (1 - doneCount / habits.length)
                  }
                  style={{
                    transition:
                      "stroke-dashoffset 900ms cubic-bezier(0.16, 1, 0.3, 1)",
                  }}
                />
              </svg>
            </div>
          </header>
          <ul className="space-y-2">
            {habits.map((habit) => {
              const body = (
                <div
                  className={`flex items-center gap-3 rounded-md border p-4 transition-[background-color,border-color,color] duration-fast ${
                    habit.done
                      ? "border-teal/40 bg-teal-soft"
                      : "border-border bg-background"
                  }`}
                >
                  <span
                    className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-md ${
                      habit.done
                        ? "bg-teal text-background"
                        : "border border-border text-muted-foreground"
                    }`}
                  >
                    <Icon
                      name={habit.done ? "circleCheck" : habit.icon}
                      size={16}
                    />
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="text-sm font-semibold text-foreground">
                      {habit.label}
                    </p>
                    <p className="text-[11px] text-muted-foreground">
                      {habit.description}
                    </p>
                  </div>
                  {habit.done ? (
                    <span className="text-xs font-semibold text-teal">
                      Done
                    </span>
                  ) : null}
                </div>
              );
              return (
                <li key={habit.id}>
                  {habit.href && !habit.done ? (
                    <Link href={habit.href} className="block">
                      {body}
                    </Link>
                  ) : (
                    body
                  )}
                </li>
              );
            })}
          </ul>
        </section>

        <WaterLog
          day={water}
          today={today}
          moveGlasses={!user.impersonation}
          className="card self-start overflow-visible p-6 sm:p-8"
        />
      </div>
    </div>
  );
}
