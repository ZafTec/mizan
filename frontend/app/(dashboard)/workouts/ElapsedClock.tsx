"use client";

import { useState, useEffect } from "react";
import { formatSeconds } from "@/lib/workouts/draft";

/** Time since the session started, to the second. */
export function ElapsedClock({ startedAt }: { startedAt: string }) {
  const [now, setNow] = useState<number | null>(null);
  useEffect(() => {
    const tick = () => setNow(Date.now());
    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, []);
  const elapsed =
    now === null
      ? 0
      : Math.max(0, Math.floor((now - Date.parse(startedAt)) / 1000));
  // A draft resumed days later says nothing useful about this session.
  if (elapsed > 24 * 3600) return <span />;
  return (
    <span className="tabular-nums text-muted-foreground" aria-live="off">
      {formatSeconds(elapsed)} since you started
    </span>
  );
}
