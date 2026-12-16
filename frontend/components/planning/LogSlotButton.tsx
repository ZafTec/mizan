"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { logPlanEntry } from "@/lib/api/mealPlans";
import { appToast } from "@/lib/toast";
import { changeList } from "@/components/motion/changeList";

/**
 * Logs every entry of one meal that is still to log, one call each, so a
 * planned breakfast of three items is one tap, not three (#235). An entry the
 * API refuses stays unlogged, and the toast says how many went in.
 */
export default function LogSlotButton({
  planId,
  entryIds,
  label,
}: {
  planId: string;
  entryIds: string[];
  label: string;
}) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  return (
    <button
      type="button"
      className="text-link text-xs"
      disabled={busy}
      aria-label={`Log all of ${label}`}
      onClick={async () => {
        setBusy(true);
        let logged = 0;
        for (const id of entryIds) {
          try {
            await logPlanEntry(planId, id);
            logged++;
          } catch (error) {
            appToast.error(error, "Could not log one of the entries");
          }
        }
        if (logged > 0)
          appToast.success(
            `${label}: ${logged} ${logged === 1 ? "entry" : "entries"} logged`,
          );
        changeList(() => router.refresh());
        setBusy(false);
      }}
    >
      {busy ? "Logging…" : "Log all"}
    </button>
  );
}
