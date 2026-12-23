"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { getSession } from "@/lib/auth-client";
import { deleteLogged } from "@/lib/api/meals";
import { formatMealType } from "@/lib/utils/mealType";
import MealSheet, {
  type LoggedMeal,
} from "@/components/logging/sheet/MealSheet";
import {
  NAV_BACK,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import { useBackButton } from "@/lib/tg/useBackButton";

function loggedLine({ mealType, refs }: LoggedMeal) {
  const meal = formatMealType(mealType);
  return refs.length === 1
    ? `Logged ${refs[0].name} to ${meal.toLowerCase()}.`
    : `Logged ${meal}, ${refs.length} items.`;
}

/**
 * Logging in the Mini App is the same meal sheet as the web (#308): the
 * ledger, the add box, the tabs, the balance and the draft. Logging says what
 * it saved, with Undo, and leads back to /tg.
 */
export default function MiniAppLog() {
  useBackButton();
  const [user, setUser] = useState<{ id: string; timeZone: string } | null>(
    null,
  );
  const [failed, setFailed] = useState(false);
  const [logged, setLogged] = useState<LoggedMeal | null>(null);
  const [undo, setUndo] = useState<"idle" | "busy" | "done" | "failed">("idle");
  const [, setBusy] = useState(false);

  useEffect(() => {
    getSession()
      .then((me) => setUser({ id: me.id, timeZone: me.timeZoneId || "UTC" }))
      .catch(() => setFailed(true));
  }, []);

  async function undoLogged(meal: LoggedMeal) {
    setUndo("busy");
    const results = await Promise.allSettled(meal.refs.map(deleteLogged));
    setUndo(results.some((r) => r.status === "rejected") ? "failed" : "done");
  }

  return (
    <div className="flex flex-col gap-4" data-testid="tg-log">
      <header className="flex flex-col gap-1">
        <Link
          href="/tg"
          transitionTypes={NAV_BACK}
          className="text-link inline-flex min-h-11 items-center self-start"
        >
          Today
        </Link>
        <SharedTitle name="tg-log-title">
          <h1 className="text-2xl font-semibold">Log a meal</h1>
        </SharedTitle>
      </header>
      {logged ? (
        <section className="space-y-4">
          <p
            role="status"
            className="text-base transition-opacity duration-medium ease-out starting:opacity-0"
          >
            {undo === "done"
              ? "Undone. Nothing from that meal is logged."
              : undo === "failed"
                ? "Some items could not be undone. Remove them from today."
                : loggedLine(logged)}
          </p>
          <div className="flex flex-wrap gap-3">
            <Link
              href="/tg"
              transitionTypes={NAV_BACK}
              className="btn-primary min-h-11"
            >
              Back to today
            </Link>
            <button
              type="button"
              className="btn-secondary min-h-11"
              onClick={() => {
                setLogged(null);
                setUndo("idle");
              }}
            >
              Log another
            </button>
            {undo === "idle" || undo === "busy" ? (
              <button
                type="button"
                className="btn-ghost min-h-11"
                disabled={undo === "busy"}
                onClick={() => void undoLogged(logged)}
              >
                {undo === "busy" ? "Undoing…" : "Undo"}
              </button>
            ) : null}
          </div>
        </section>
      ) : user ? (
        <MealSheet
          standalone
          userId={user.id}
          timeZone={user.timeZone}
          onLogged={setLogged}
          onBusyChange={setBusy}
        />
      ) : (
        <p role={failed ? "alert" : "status"} className="text-muted-foreground">
          {failed ? "Open the Mini App again to sign in." : "Loading…"}
        </p>
      )}
    </div>
  );
}
