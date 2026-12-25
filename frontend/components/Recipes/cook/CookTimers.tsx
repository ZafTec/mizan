"use client";

import { clock, secondsLeft, type CookTimer } from "@/lib/recipes/cook-session";

/**
 * The timers that run, above the Back and Next buttons on every step. One that
 * ended says so in words, and rings until it is stopped.
 */
export default function CookTimers({
  timers,
  now,
  onOpenStep,
  onAddMinute,
  onStop,
}: {
  timers: CookTimer[];
  now: number;
  onOpenStep: (step: number) => void;
  onAddMinute: (id: string) => void;
  onStop: (id: string) => void;
}) {
  if (timers.length === 0) return null;
  return (
    <ul
      aria-label="Timers"
      className="max-h-[40dvh] shrink-0 overflow-y-auto border-t border-border"
    >
      {timers.map((timer) => {
        const left = secondsLeft(timer, now);
        const ended = left === 0;
        return (
          <li
            key={timer.id}
            className={`border-b border-border transition-opacity duration-medium ease-out last:border-b-0 starting:opacity-0 ${ended ? "bg-teal-soft" : ""}`}
          >
            <div className="mx-auto flex max-w-3xl items-center gap-2 py-1.5 pr-3 pl-6">
              <button
                type="button"
                className="flex min-h-12 min-w-0 flex-1 flex-wrap content-center items-baseline gap-x-3 text-left"
                onClick={() => onOpenStep(timer.step - 1)}
              >
                <span
                  role={ended ? "alert" : undefined}
                  className="text-2xl font-semibold tabular-nums"
                >
                  {ended ? "Time is up" : clock(left)}
                </span>
                <span className="text-sm text-muted-foreground">
                  Step {timer.step}
                </span>
              </button>
              <button
                type="button"
                className="btn-ghost min-h-11 px-3!"
                aria-label={`Add a minute to the step ${timer.step} timer`}
                onClick={() => onAddMinute(timer.id)}
              >
                +1 min
              </button>
              <button
                type="button"
                className={`${ended ? "btn-primary" : "btn-ghost"} min-h-11 px-3!`}
                aria-label={`Stop the step ${timer.step} timer`}
                onClick={() => onStop(timer.id)}
              >
                Stop
              </button>
            </div>
            <div aria-hidden="true" className="h-[3px] bg-border">
              <span
                className="block h-full origin-left bg-chart-1"
                style={{
                  transform: `scaleX(${Math.min(1, left / timer.seconds)})`,
                }}
              />
            </div>
          </li>
        );
      })}
    </ul>
  );
}
