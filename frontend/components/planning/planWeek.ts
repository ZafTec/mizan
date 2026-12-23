import type { PlanDay } from "@/lib/api/mealPlans";

/**
 * The seven plan days the week strip shows: the whole plan when it is a week
 * or shorter, else the week of the plan that holds `todayIndex`. The plan's
 * own weeks, not a window that slides with today, so a day keeps its column.
 */
export function planWeek(days: PlanDay[], todayIndex: number): PlanDay[] {
  const sorted = [...days].sort((a, b) => a.dayIndex - b.dayIndex);
  if (sorted.length <= 7) return sorted;
  const position = Math.max(
    0,
    sorted.findIndex((day) => day.dayIndex === todayIndex),
  );
  const start = Math.min(Math.floor(position / 7) * 7, sorted.length - 7);
  return sorted.slice(start, start + 7);
}

/** "Mon" and "22" for a plan day's YYYY-MM-DD date, read as a calendar day. */
export function dayLabel(date: string): {
  weekday: string;
  day: string;
  full: string;
} {
  const at = new Date(`${date}T00:00:00Z`);
  const format = (options: Intl.DateTimeFormatOptions) =>
    new Intl.DateTimeFormat("en-US", { ...options, timeZone: "UTC" }).format(
      at,
    );
  return {
    weekday: format({ weekday: "short" }),
    day: format({ day: "numeric" }),
    full: format({ weekday: "long", month: "short", day: "numeric" }),
  };
}
