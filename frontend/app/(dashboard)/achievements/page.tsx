import Image from "next/image";
import { getAchievements, getStreak } from "@/data/achievement";
import { getUserServer } from "@/helper/session";
import type { AchievementDto } from "@/types/api-contracts";
import {
  EarnedAchievementRow,
  LockedAchievementRow,
  ProgressAchievementRow,
} from "./AchievementRow";
import { EmptyState } from "@/components/ui/states";

export const dynamic = "force-dynamic";

function criteriaLabel(
  criteriaType: string | null | undefined,
  threshold: number,
): string {
  switch (criteriaType) {
    case "meals_logged":
      return `Log ${threshold} meal${threshold === 1 ? "" : "s"}`;
    case "recipes_created":
      return `Create ${threshold} recipe${threshold === 1 ? "" : "s"}`;
    case "workouts_logged":
      return `Log ${threshold} workout${threshold === 1 ? "" : "s"}`;
    case "body_measurements_logged":
      return `Record ${threshold} body measurement${threshold === 1 ? "" : "s"}`;
    case "goal_progress_logged":
      return `Record ${threshold} goal progress entr${threshold === 1 ? "y" : "ies"}`;
    case "streak_nutrition":
      return `Hit a ${threshold}-day nutrition streak`;
    case "streak_workout":
      return `Hit a ${threshold}-day workout streak`;
    case "points_total":
      return `Earn ${threshold} achievement points`;
    default:
      return "Unlock criteria hidden";
  }
}

const NEXT_LEVEL: Record<string, string> = {
  Rookie: "Bronze",
  Bronze: "Silver",
  Silver: "Gold",
  Gold: "Platinum",
};

/**
 * Badges are small PNGs shown as they are: the defaults ship under /badges
 * (design/achievement-badges/README.md) and admin uploads come from the media host.
 * The API returns the defaults as absolute URLs on the app origin, so the
 * images stay out of the optimizer, which would otherwise need that host
 * allowlisted and would fetch the app through its own public address.
 * Rookie has no level mark and Platinum has not been rendered yet.
 */
const LEVEL_MARK: Record<string, string> = {
  Bronze: "/badges/128/level-bronze.png",
  Silver: "/badges/128/level-silver.png",
  Gold: "/badges/128/level-gold.png",
};

/**
 * Earned first, then what is under way (with how far), then what is not
 * started. Within a group the API's order holds.
 */
function group(achievements: AchievementDto[]) {
  return {
    earned: achievements.filter((a) => a.isEarned),
    inProgress: achievements.filter((a) => !a.isEarned && a.progress > 0),
    locked: achievements.filter((a) => !a.isEarned && a.progress <= 0),
  };
}

function requirement(achievement: AchievementDto) {
  return (
    achievement.description ||
    criteriaLabel(achievement.criteriaType, achievement.threshold)
  );
}

export default async function AchievementsPage({
  searchParams,
}: {
  searchParams: Promise<{ badge?: string | string[] }>;
}) {
  await getUserServer();
  // A notification links to one badge by its slug, which opens it.
  const { badge } = await searchParams;
  const [
    {
      achievements,
      totalCount,
      totalPoints,
      earnedCount,
      levelName,
      nextLevelAt,
    },
    streak,
  ] = await Promise.all([getAchievements(), getStreak()]);
  const { earned, inProgress, locked } = group(achievements);
  const total = Math.max(totalCount, achievements.length);
  const toNext =
    nextLevelAt != null
      ? `${nextLevelAt - totalPoints} to ${NEXT_LEVEL[levelName] ?? "the next level"}`
      : "Top level";

  return (
    <div className="log-page space-y-10" data-testid="achievements-page">
      <header className="log-page-header mb-0!">
        <div>
          <h1>Achievements</h1>
          <p className="mt-1.5 text-muted-foreground">
            Your streak and what it has earned. Every badge is folded paper, and
            earning one unlocks a short video that shows you how to fold it.
          </p>
        </div>
      </header>

      <section aria-label="Streak, earned and level" className="facts-strip">
        <div>
          <p className="text-sm text-muted-foreground">Streak</p>
          <p className="tabular-nums nutrition-value">
            {streak?.currentStreak || 0}
            <span className="text-sm font-normal text-muted-foreground">
              {" "}
              days
            </span>
          </p>
          <p className="tabular-nums mt-1 text-[13px] text-muted-foreground">
            Longest {streak?.longestStreak || 0} days
          </p>
        </div>
        <div>
          <p className="text-sm text-muted-foreground">Earned</p>
          <p className="tabular-nums nutrition-value">
            {earnedCount}
            <span className="text-sm font-normal text-muted-foreground">
              {" "}
              / {total}
            </span>
          </p>
          <p className="tabular-nums mt-1 text-[13px] text-muted-foreground">
            {totalPoints} points
          </p>
        </div>
        <div>
          <p className="text-sm text-muted-foreground">Level</p>
          <p className="nutrition-value facts-level flex items-center gap-1.5">
            {LEVEL_MARK[levelName] && (
              <Image
                src={LEVEL_MARK[levelName]}
                alt=""
                width={28}
                height={28}
                unoptimized
                className="size-5 shrink-0"
              />
            )}
            {levelName}
          </p>
          <p className="tabular-nums mt-1 text-[13px] text-muted-foreground">
            {toNext}
          </p>
        </div>
      </section>

      <section aria-labelledby="earned-title">
        <header className="log-section-header">
          <h2 id="earned-title">Earned</h2>
          <span className="tabular-nums text-sm text-muted-foreground">
            {earned.length}
          </span>
        </header>
        {earned.length === 0 ? (
          <EmptyState title="Nothing earned yet">
            The first one is a single logged meal. The rest are listed below so
            you know what counts.
          </EmptyState>
        ) : (
          <ul>
            {earned.map((achievement) => (
              <EarnedAchievementRow
                key={achievement.id}
                achievement={achievement}
                defaultOpen={achievement.slug === badge}
              />
            ))}
          </ul>
        )}
      </section>

      {inProgress.length > 0 && (
        <section aria-labelledby="progress-title">
          <header className="log-section-header">
            <h2 id="progress-title">In progress</h2>
            <span className="tabular-nums text-sm text-muted-foreground">
              {inProgress.length}
            </span>
          </header>
          <ul>
            {inProgress.map((achievement) => (
              <ProgressAchievementRow
                key={achievement.id}
                achievement={achievement}
                requirement={requirement(achievement)}
              />
            ))}
          </ul>
        </section>
      )}

      {locked.length > 0 && (
        <section aria-labelledby="locked-title">
          <header className="log-section-header">
            <h2 id="locked-title">Locked</h2>
            <span className="tabular-nums text-sm text-muted-foreground">
              {locked.length}
            </span>
          </header>
          <ul>
            {locked.map((achievement) => (
              <LockedAchievementRow
                key={achievement.id}
                achievement={achievement}
                requirement={requirement(achievement)}
              />
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}
