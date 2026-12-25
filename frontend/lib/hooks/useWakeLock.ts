"use client";

import { useEffect, useState } from "react";

/**
 * Keeps the screen on while the component is mounted, where the browser can.
 * The browser drops the lock when the page is hidden, so it is asked for again
 * each time the page comes back. True while the screen is held on.
 */
export function useWakeLock(): boolean {
  const [held, setHeld] = useState(false);
  useEffect(() => {
    if (!("wakeLock" in navigator)) return;
    let lock: WakeLockSentinel | null = null;
    let mounted = true;
    async function hold() {
      if (document.visibilityState !== "visible" || (lock && !lock.released))
        return;
      try {
        const next = await navigator.wakeLock.request("screen");
        if (!mounted) {
          void next.release();
          return;
        }
        lock = next;
        lock.addEventListener("release", () => setHeld(false));
        setHeld(true);
      } catch {
        // Refused, for example to save battery: the phone's own setting decides.
      }
    }
    void hold();
    document.addEventListener("visibilitychange", hold);
    return () => {
      mounted = false;
      document.removeEventListener("visibilitychange", hold);
      void lock?.release();
    };
  }, []);
  return held;
}
