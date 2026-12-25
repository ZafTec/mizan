import { formatLogDate } from "@/lib/log-date";

/** What every chart shares: quiet axes, one hairline grid, a flat tooltip. */
export const AXIS = {
  tick: { fill: "var(--muted-foreground)", fontSize: 11 },
  tickLine: false,
  axisLine: false,
} as const;
export const GRID = { vertical: false, stroke: "var(--border)" } as const;
export const TOOLTIP_STYLE = {
  background: "var(--popover)",
  color: "var(--popover-foreground)",
  border: "1px solid var(--border)",
  borderRadius: 3,
  fontSize: 12,
};
export const TARGET_LINE = {
  stroke: "var(--teal)",
  strokeDasharray: "4 4",
} as const;

export const dateTick = (date: string) =>
  formatLogDate(date, { month: "short", day: "numeric" });
export const dateLabel = (label: unknown) => dateTick(String(label));
