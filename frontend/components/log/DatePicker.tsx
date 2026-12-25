"use client";

import { ChevronLeft, ChevronRight } from "lucide-react";
import { shiftDate } from "@/lib/log-date";

/** One day, with the days beside it a press away. No day after `max`. */
export default function DatePicker({
  label = "Log date",
  date,
  max,
  onChange,
}: {
  label?: string;
  date: string;
  max: string;
  onChange: (date: string) => void;
}) {
  return (
    <div className="inline-flex items-center rounded-md border border-border bg-card">
      <button
        type="button"
        className="icon-button"
        aria-label="Previous day"
        onClick={() => onChange(shiftDate(date, -1))}
      >
        <ChevronLeft size={18} />
      </button>
      <input
        type="date"
        aria-label={label}
        value={date}
        max={max}
        className="min-h-11 w-[140px] min-w-0 bg-transparent px-2 text-[13px]"
        onChange={(event) => {
          const next = event.target.value;
          if (next && next <= max) onChange(next);
        }}
      />
      <button
        type="button"
        className="icon-button"
        aria-label="Next day"
        disabled={date >= max}
        onClick={() => onChange(shiftDate(date, 1))}
      >
        <ChevronRight size={18} />
      </button>
    </div>
  );
}
