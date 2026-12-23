import { cn } from "@/lib/utils";

/**
 * How much of a budget is spent. Within it, the track is the budget. Over it,
 * the track is what is spent: a tick marks the budget and only what is past
 * the tick is red, so the size of the overrun shows. `share` is the API's.
 */
export default function BudgetMeter({
  share,
  over,
  labelledBy,
}: {
  share: number;
  over: boolean;
  labelledBy: string;
}) {
  const percent = Math.round(share * 100);
  const scale = over && share > 1 ? 1 / share : Math.min(1, share);
  return (
    <div
      role="meter"
      aria-labelledby={labelledBy}
      aria-valuemin={0}
      aria-valuemax={Math.max(100, percent)}
      aria-valuenow={percent}
      aria-valuetext={`${percent}% of the budget`}
      className="relative h-1.5"
    >
      <div
        className={cn(
          "h-full overflow-hidden rounded-[1px] transition-colors duration-slow ease-out",
          over ? "bg-destructive" : "bg-muted",
        )}
      >
        <div
          className="h-full origin-left bg-chart-1 transition-transform duration-slow ease-out"
          style={{ transform: `scaleX(${scale})` }}
        />
      </div>
      {over && (
        <span
          aria-hidden="true"
          data-testid="budget-tick"
          className="absolute -inset-y-1 w-0.5 -translate-x-1/2 bg-foreground"
          style={{ left: `${scale * 100}%` }}
        />
      )}
    </div>
  );
}
