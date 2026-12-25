"use client";

import { useEffect, useState } from "react";
import {
  addMinute,
  EMPTY_SESSION,
  readSession,
  saveSession,
  secondsLeft,
  type CookSession,
} from "@/lib/recipes/cook-session";
import { prepareAlarm, ringAlarm } from "./alarm";

/** How often a timer that ended rings again, until the person stops it. */
const RING_AGAIN = 3000;

/**
 * The step on screen and the timers that run, kept for this tab. `now` moves
 * only while a timer runs, so a step with none stays still.
 */
export function useCookSession(recipeId: string, steps: number) {
  const [session, setSession] = useState<CookSession | null>(null);
  const [now, setNow] = useState(0);
  const { step, timers } = session ?? EMPTY_SESSION;

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- The saved place is in this browser, so it is read after the first paint.
    setSession(readSession(recipeId, steps));
    setNow(Date.now());
  }, [recipeId, steps]);

  useEffect(() => {
    if (session) saveSession(recipeId, session);
  }, [recipeId, session]);

  const running = timers.length > 0;
  useEffect(() => {
    if (!running) return;
    const tick = window.setInterval(() => setNow(Date.now()), 250);
    return () => window.clearInterval(tick);
  }, [running]);

  const ended = timers.some((timer) => secondsLeft(timer, now) === 0);
  useEffect(() => {
    if (!ended) return;
    ringAlarm();
    const again = window.setInterval(ringAlarm, RING_AGAIN);
    return () => window.clearInterval(again);
  }, [ended]);

  const change = (update: (current: CookSession) => CookSession) =>
    setSession((current) => update(current ?? EMPTY_SESSION));

  return {
    step,
    timers,
    now,
    goTo: (next: number) => change((s) => ({ ...s, step: next })),
    startTimer: (timer: { step: number; label: string; seconds: number }) => {
      prepareAlarm();
      const start = Date.now();
      setNow(start);
      change((s) => ({
        ...s,
        timers: [
          ...s.timers,
          {
            ...timer,
            id: `${timer.step}-${timer.label}-${start}`,
            endsAt: start + timer.seconds * 1000,
          },
        ],
      }));
    },
    addMinute: (id: string) => {
      prepareAlarm();
      const at = Date.now();
      setNow(at);
      change((s) => ({
        ...s,
        timers: s.timers.map((t) => (t.id === id ? addMinute(t, at) : t)),
      }));
    },
    stopTimer: (id: string) =>
      change((s) => ({ ...s, timers: s.timers.filter((t) => t.id !== id) })),
  };
}
