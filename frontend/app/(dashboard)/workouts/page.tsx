import Link from "next/link";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { RemindMeButton } from "@/components/reminders/RemindMeButton";
import { serverApi } from "@/lib/api.server";
import type { WorkoutStatsDto } from "@/types/workout";
import { PAGE_SIZE } from "./pageSize";
import { WorkoutHistory, type WorkoutPage } from "./WorkoutHistory";
import { WorkoutStats } from "./WorkoutStats";

export const dynamic = "force-dynamic";

const TABS = [
  { value: "history", label: "History" },
  { value: "stats", label: "Stats" },
];

export default async function WorkoutsPage({
  searchParams,
}: {
  searchParams: Promise<{ tab?: string }>;
}) {
  const tab = (await searchParams).tab === "stats" ? "stats" : "history";

  return (
    <div className="space-y-6 lg:space-y-8" data-testid="workouts-page">
      <header className="flex flex-col gap-5 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-3xl font-semibold tracking-tight">Workouts</h1>
          <p className="mt-2 max-w-lg text-sm text-muted-foreground">
            What you have done. To train with a timer, templates and your next
            weights, use the Mizan app.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <LogEntryButton kind="workout" className="btn-primary">
            Log a past workout
          </LogEntryButton>
          <RemindMeButton
            heading="Remind me to train"
            base={{ kind: "workout" }}
            className="btn-ghost"
          />
        </div>
      </header>
      <nav className="period-tabs !mb-0" aria-label="Workouts">
        {TABS.map(({ value, label }) => (
          <Link
            key={value}
            href={`/workouts?tab=${value}`}
            replace
            scroll={false}
            aria-current={tab === value ? "page" : undefined}
          >
            {label}
          </Link>
        ))}
      </nav>
      {tab === "stats" ? (
        <WorkoutStats
          stats={await serverApi<WorkoutStatsDto>("/api/Workouts/stats")}
        />
      ) : (
        <WorkoutHistory
          first={await serverApi<WorkoutPage>(
            `/api/Workouts?page=1&pageSize=${PAGE_SIZE}&sortBy=date&sortOrder=desc`,
          )}
        />
      )}
    </div>
  );
}
