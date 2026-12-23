"use client";

import { cn } from "@/lib/utils";

/**
 * A short set of choices (kg/lb, cm/ft, male/female) as pressed buttons. Each
 * keeps a 44px hit area even when it reads small.
 */
export function Segmented<T extends string>({
  label,
  value,
  options,
  onChange,
  className,
}: {
  label: string;
  value: T;
  options: readonly { value: T; label: string }[];
  onChange: (value: T) => void;
  className?: string;
}) {
  return (
    <div
      role="group"
      aria-label={label}
      className={cn(
        "inline-flex shrink-0 rounded-md border border-input",
        className,
      )}
    >
      {options.map((option) => {
        const on = option.value === value;
        return (
          <button
            key={option.value}
            type="button"
            aria-pressed={on}
            onClick={() => onChange(option.value)}
            className={cn(
              "min-h-11 min-w-11 flex-1 px-3 text-sm transition-colors duration-instant first:rounded-l-md last:rounded-r-md active:scale-[0.985]",
              on
                ? "bg-foreground font-semibold text-background"
                : "text-muted-foreground hover:text-foreground",
            )}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}
