"use client";

import dynamic from "next/dynamic";
import { useEffect } from "react";

/**
 * What the shell opens over any page: the logging sheet, a logged row's form and the assistant. None is on
 * screen when a page arrives, so none is in its first download. They are fetched once the page is idle, so the
 * first press still opens at once.
 */
const loadLogSheet = () => import("./LogSheet");
const loadEditLogEntry = () => import("@/components/log/EditLogEntry");
const loadEditDrink = () => import("@/components/hydration/EditDrink");
const loadAiChat = () => import("@/components/ai/AiChat");

export const LogSheet = dynamic(loadLogSheet, { ssr: false });
export const EditLogEntry = dynamic(loadEditLogEntry, { ssr: false });
export const EditDrink = dynamic(loadEditDrink, { ssr: false });
export const AiChat = dynamic(loadAiChat, { ssr: false });

export function useFetchWhenIdle() {
  useEffect(() => {
    const fetchAll = () => {
      // A failed fetch here is tried again when the person opens the thing itself.
      for (const load of [loadLogSheet, loadEditLogEntry, loadAiChat])
        load().catch(() => {});
    };
    if (typeof window.requestIdleCallback !== "function") {
      const timer = window.setTimeout(fetchAll, 2000);
      return () => window.clearTimeout(timer);
    }
    const idle = window.requestIdleCallback(fetchAll, { timeout: 5000 });
    return () => window.cancelIdleCallback(idle);
  }, []);
}
