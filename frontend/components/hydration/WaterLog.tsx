"use client";

import { useEffect, useRef, useState, ViewTransition } from "react";
import dynamic from "next/dynamic";
import { useRouter } from "next/navigation";
import { Pencil } from "lucide-react";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { changeList } from "@/components/motion/changeList";
import { rowMotion } from "@/components/motion/list";
import { appToast } from "@/lib/toast";
import {
  BOTTLE_ML,
  GLASS_ML,
  deleteDrink,
  formatMl,
  logDrink,
  type Drink,
  type HydrationDay,
} from "@/lib/api/hydration";
import { moveLocalGlasses } from "./localGlasses";

// Neither form is on screen when the page arrives.
const EditDrink = dynamic(() => import("./EditDrink"), { ssr: false });
const WaterTarget = dynamic(() => import("./WaterTarget"), { ssr: false });

/**
 * A day's drinks against the person's target (#88): one tap adds a glass or a bottle, and each drink can be
 * corrected or removed. A drink that is also in a meal says so; its volume is counted here once.
 */
export default function WaterLog({
  day: loaded,
  today,
  moveGlasses = true,
  className,
}: {
  day: HydrationDay;
  today: string;
  /** Not while an administrator looks at someone's account: the glasses are this browser's own. */
  moveGlasses?: boolean;
  className?: string;
}) {
  const router = useRouter();
  // The page's day until a tap answers with a newer one; the page's again once it reloads.
  const [seen, setSeen] = useState(loaded);
  const [day, setDay] = useState(loaded);
  if (seen !== loaded) {
    setSeen(loaded);
    setDay(loaded);
  }
  const [adding, setAdding] = useState<number | null>(null);
  const [editing, setEditing] = useState<Drink | null>(null);
  const [changingTarget, setChangingTarget] = useState(false);
  const failed = useRef<{ volumeMl: number; key: string } | null>(null);
  const refresh = () => changeList(() => router.refresh());

  const moving = useRef(false);
  useEffect(() => {
    if (!moveGlasses || moving.current) return;
    moving.current = true;
    moveLocalGlasses(today)
      .then((moved) => {
        if (moved) router.refresh();
      })
      // What did not move stays in the browser and is tried on the next visit.
      .catch(() => {});
  }, [moveGlasses, today, router]);

  async function add(volumeMl: number) {
    // A second tap after a failure is the same drink again.
    const key =
      failed.current?.volumeMl === volumeMl
        ? failed.current.key
        : crypto.randomUUID();
    setAdding(volumeMl);
    try {
      const result = await logDrink({ volumeMl, date: day.date }, key);
      failed.current = null;
      changeList(() => setDay(result.day));
      appToast.undoable(`Added ${formatMl(volumeMl)} of water`, async () => {
        try {
          const left = await deleteDrink(result.drink.id);
          changeList(() => setDay(left));
        } catch (error) {
          appToast.error(error, "That could not be undone.");
        }
      });
    } catch (error) {
      failed.current = { volumeMl, key };
      appToast.error(error, "Your water could not be saved. Try again.");
    } finally {
      setAdding(null);
    }
  }

  return (
    <section
      id="water"
      aria-labelledby="water-title"
      tabIndex={-1}
      className={className}
    >
      <header className="log-section-header">
        <h2 id="water-title">Water</h2>
        <button
          type="button"
          className="text-link"
          onClick={() => setChangingTarget(true)}
        >
          Change target
        </button>
      </header>
      <div className="py-4">
        <p
          className="tabular-nums"
          aria-live="polite"
          data-testid="water-total"
        >
          <span className="text-2xl font-medium">
            {day.totalMl.toLocaleString()}
          </span>{" "}
          <span className="text-sm text-muted-foreground">
            of {formatMl(day.targetMl)}
            {day.remainingMl === 0 && " · Target reached"}
          </span>
        </p>
        <div
          role="progressbar"
          aria-label="Water against your target"
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={day.percent}
          className="mt-3 h-1.5 overflow-hidden rounded-full bg-muted"
        >
          <div
            className="h-full origin-left bg-teal transition-transform duration-slow ease-out"
            style={{ transform: `scaleX(${day.percent / 100})` }}
          />
        </div>
        <div className="mt-4 grid grid-cols-2 gap-2">
          {[GLASS_ML, BOTTLE_ML].map((volume) => (
            <button
              key={volume}
              type="button"
              className="btn-secondary min-h-11 tabular-nums"
              disabled={adding !== null}
              onClick={() => void add(volume)}
            >
              {adding === volume ? "Adding…" : `+ ${formatMl(volume)}`}
            </button>
          ))}
        </div>
      </div>
      {day.drinks.length > 0 && (
        <ul className="border-t border-border">
          {day.drinks.map((drink) => (
            <ViewTransition key={drink.id} {...rowMotion}>
              <li className="flex items-center gap-1 border-b border-border py-1">
                <div className="min-w-0 flex-1">
                  <p className="truncate text-sm font-medium">{drink.name}</p>
                  <p className="text-xs text-muted-foreground tabular-nums">
                    {formatMl(drink.volumeMl)}
                    {drink.diaryEntryId && " · Also in your meals"}
                  </p>
                </div>
                <button
                  type="button"
                  className="icon-button"
                  aria-label={`Change ${drink.name}, ${formatMl(drink.volumeMl)}`}
                  onClick={() => setEditing(drink)}
                >
                  <Pencil size={15} aria-hidden="true" />
                </button>
                <DeleteLogEntry
                  kind="Drinks"
                  id={drink.id}
                  name={`${drink.name}, ${formatMl(drink.volumeMl)}`}
                  note={
                    drink.diaryEntryId
                      ? "It stays in your meals with its calories."
                      : undefined
                  }
                />
              </li>
            </ViewTransition>
          ))}
        </ul>
      )}
      <LogEntryButton kind="drink" date={day.date} className="text-link mt-3">
        Other drink or amount
      </LogEntryButton>
      {editing && (
        <EditDrink
          key={editing.id}
          drink={editing}
          onClose={() => setEditing(null)}
        />
      )}
      {changingTarget && (
        <WaterTarget
          targetMl={day.targetMl}
          onSaved={refresh}
          onClose={() => setChangingTarget(false)}
        />
      )}
    </section>
  );
}
