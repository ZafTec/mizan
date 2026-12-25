"use client";

const QUICK_PROMPTS = [
  {
    id: "fit-remaining",
    label: "Ideas for my remaining macros today",
    prompt:
      "What are 3 quick meal ideas that fit my remaining macros for today?",
  },
  {
    id: "weekly-review",
    label: "Review my last 7 days",
    prompt:
      "Summarise my nutrition and training over the past 7 days and flag any trends.",
  },
  {
    id: "protein-gap",
    label: "High-protein snack ideas",
    prompt:
      "Give me 5 high-protein snacks under 250 calories I can keep on hand.",
  },
  {
    id: "workout-plan",
    label: "What to focus on in my next workout",
    prompt:
      "Based on my recent workouts, what should I focus on in my next session?",
  },
];

export function EmptyState({
  onPick,
  disabled,
}: {
  onPick: (prompt: string) => void;
  disabled: boolean;
}) {
  return (
    <div className="flex flex-col gap-4 py-2">
      <div className="space-y-2">
        <h3 className="text-xl font-semibold tracking-tight">
          What would you like to know?
        </h3>
        <p className="max-w-prose text-sm leading-relaxed text-muted-foreground">
          Ask about your day, your week, or your training. You can also send a
          photo of a meal.
        </p>
      </div>
      <div>
        <p className="border-b border-foreground pb-2 text-[10px] font-semibold uppercase tracking-[0.14em] text-muted-foreground">
          Try asking
        </p>
        <ul className="divide-y divide-border">
          {QUICK_PROMPTS.map((quick, index) => (
            <li key={quick.id}>
              <button
                type="button"
                disabled={disabled}
                onClick={() => onPick(quick.prompt)}
                className="flex min-h-14 w-full items-baseline gap-4 py-3 text-left text-sm transition-colors hover:bg-muted disabled:opacity-60"
              >
                <span
                  aria-hidden="true"
                  className="tabular-nums w-6 shrink-0 text-xs text-muted-foreground"
                >
                  {String(index + 1).padStart(2, "0")}
                </span>
                <span className="flex-1">{quick.label}</span>
              </button>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
