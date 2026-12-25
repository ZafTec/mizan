"use client";

import {
  useEffect,
  useEffectEvent,
  useRef,
  useState,
  type TouchEvent,
} from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Icon } from "@/components/ui/icon";
import type { Recipe } from "@/data/recipe";
import { useWakeLock } from "@/lib/hooks/useWakeLock";
import {
  secondsLeft,
  shortTime,
  type CookTimer,
} from "@/lib/recipes/cook-session";
import type { RecipeStep } from "@/lib/recipes/step-rows";
import { slugOf } from "@/lib/slug";
import { RecipeNotes, StepAmounts } from "../RecipeSteps";
import CookIngredients from "./CookIngredients";
import CookTimers from "./CookTimers";
import { useCookSession } from "./useCookSession";

/** How far a finger travels sideways before it turns the page. */
const SWIPE = 60;

/**
 * One step on screen at a time (#362), in text that reads from an arm's length,
 * with its amounts and a timer for each time it names. The screen stays on, and
 * the place and the timers are kept for this tab.
 */
export default function CookingView({ recipe }: { recipe: Recipe }) {
  const { steps, notes } = recipe;
  const router = useRouter();
  const recipePath = `/recipes/${slugOf(recipe)}`;
  const cook = useCookSession(recipe.id, steps.length);
  const awake = useWakeLock();
  const [back, setBack] = useState(false);
  const page = useRef<HTMLElement>(null);
  const touch = useRef<{ x: number; y: number } | null>(null);
  // One past the last step is the end of the recipe.
  const finished = cook.step >= steps.length;
  const step = finished ? null : steps[cook.step];

  function goTo(next: number) {
    if (next === cook.step || next < 0 || next > steps.length) return;
    setBack(next < cook.step);
    cook.goTo(next);
    page.current?.scrollTo({ top: 0, behavior: "instant" });
  }

  const onKey = useEffectEvent((event: KeyboardEvent) => {
    if (event.defaultPrevented || event.altKey || event.ctrlKey) return;
    if (event.metaKey || document.querySelector("[role=dialog]")) return;
    if (event.key === "ArrowRight") goTo(cook.step + 1);
    else if (event.key === "ArrowLeft") goTo(cook.step - 1);
    else if (event.key === "Escape") router.replace(recipePath);
  });
  useEffect(() => {
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  function onTouchEnd(event: TouchEvent) {
    const start = touch.current;
    touch.current = null;
    if (!start) return;
    const { clientX, clientY } = event.changedTouches[0];
    const across = clientX - start.x;
    if (
      Math.abs(across) < SWIPE ||
      Math.abs(across) < 2 * Math.abs(clientY - start.y)
    )
      return;
    goTo(cook.step + (across < 0 ? 1 : -1));
  }

  return (
    <div className="flex h-dvh flex-col bg-background pt-[env(safe-area-inset-top,0px)] text-foreground">
      <header className="shrink-0">
        <div className="mx-auto flex max-w-3xl items-center gap-2 py-1.5 pr-6 pl-3">
          <Link
            href={recipePath}
            replace
            aria-label="Close and go back to the recipe"
            className="icon-button"
          >
            <Icon name="x" size={20} aria-hidden="true" />
          </Link>
          <h1 className="min-w-0 flex-1 truncate text-base leading-normal font-medium tracking-normal">
            {recipe.title}
          </h1>
          <CookIngredients recipe={recipe} />
        </div>
        <div aria-hidden="true" className="h-[3px] bg-border">
          <span
            className="block h-full origin-left bg-foreground transition-transform duration-slow ease-out"
            style={{ transform: `scaleX(${cook.step / steps.length})` }}
          />
        </div>
      </header>

      <main
        ref={page}
        className="flex min-h-0 flex-1 flex-col overflow-x-clip overflow-y-auto overscroll-contain"
        onTouchStart={(event) => {
          const finger = event.touches[0];
          touch.current =
            event.touches.length === 1
              ? { x: finger.clientX, y: finger.clientY }
              : null;
        }}
        onTouchEnd={onTouchEnd}
      >
        <div
          key={cook.step}
          aria-live="polite"
          className={`mx-auto w-full max-w-3xl px-6 pt-[clamp(1.5rem,12dvh,8rem)] pb-8 transition-[opacity,translate] duration-medium ease-out starting:opacity-0 ${back ? "starting:-translate-x-4" : "starting:translate-x-4"}`}
        >
          {step ? (
            <Step
              step={step}
              number={cook.step + 1}
              count={steps.length}
              timers={cook.timers}
              now={cook.now}
              onStart={cook.startTimer}
            />
          ) : (
            <>
              <h2 className="text-[clamp(1.75rem,1.25rem+2.2vw,2.5rem)] leading-tight font-semibold">
                That was the last step
              </h2>
              {notes.length > 0 && (
                <>
                  <h3 className="mt-8 border-b border-border pb-2 text-sm font-semibold">
                    Notes
                  </h3>
                  <RecipeNotes notes={notes} className="pt-4 text-lg!" />
                </>
              )}
            </>
          )}
        </div>
      </main>

      <CookTimers
        timers={cook.timers}
        now={cook.now}
        onOpenStep={goTo}
        onAddMinute={cook.addMinute}
        onStop={cook.stopTimer}
      />

      <footer className="shrink-0 border-t border-border pb-[env(safe-area-inset-bottom,0px)]">
        <div className="mx-auto max-w-3xl px-6 py-3">
          <p className="mb-3 flex min-h-5 justify-between gap-4 text-sm text-muted-foreground">
            <span className="truncate">
              {steps[cook.step + 1]
                ? `Next: ${steps[cook.step + 1].text}`
                : step
                  ? "This is the last step"
                  : ""}
            </span>
            {awake && <span className="shrink-0">Screen stays on</span>}
          </p>
          <div className="grid grid-cols-[1fr_2fr] gap-3">
            <button
              type="button"
              className="btn-secondary min-h-14 text-base!"
              disabled={cook.step === 0}
              onClick={() => goTo(cook.step - 1)}
            >
              Back
            </button>
            {step ? (
              <button
                type="button"
                className="btn-primary min-h-14 text-base!"
                onClick={() => goTo(cook.step + 1)}
              >
                {cook.step === steps.length - 1 ? "Finish" : "Next"}
              </button>
            ) : (
              <Link
                href={recipePath}
                replace
                className="btn-primary min-h-14 text-base!"
              >
                Back to the recipe
              </Link>
            )}
          </div>
        </div>
      </footer>
    </div>
  );
}

function Step({
  step,
  number,
  count,
  timers,
  now,
  onStart,
}: {
  step: RecipeStep;
  number: number;
  count: number;
  timers: CookTimer[];
  now: number;
  onStart: (timer: { step: number; label: string; seconds: number }) => void;
}) {
  // A long step takes smaller letters, so it still fits a phone without scrolling.
  const size =
    step.text.length > 180
      ? "text-[clamp(1.25rem,1.1rem+0.8vw,1.75rem)]"
      : "text-[clamp(1.5rem,1.2rem+1.4vw,2.25rem)]";
  return (
    <>
      <h2 className="text-base leading-normal font-normal tracking-normal text-muted-foreground tabular-nums">
        Step {number} of {count}
        {step.section && (
          <span className="font-semibold text-foreground">
            {" "}
            · {step.section}
          </span>
        )}
      </h2>
      <p
        className={`mt-3 leading-snug font-medium tracking-[-0.01em] text-pretty break-words ${size}`}
      >
        {step.text}
      </p>
      <StepAmounts step={step} className="mt-5 text-lg" />
      {step.estimated && (
        <p className="mt-4 text-base text-muted-foreground">
          Estimated, not in the source
        </p>
      )}
      {step.timers.length > 0 && (
        <div className="mt-7 flex flex-wrap gap-3">
          {step.timers.map(({ label, seconds }) => {
            const running = timers.find(
              (timer) => timer.step === number && timer.label === label,
            );
            // The same button through its three states, so it keeps the keyboard's place.
            return (
              <button
                key={label}
                type="button"
                className="btn-secondary min-h-12 text-base! aria-disabled:border-transparent aria-disabled:bg-transparent aria-disabled:px-0 aria-disabled:text-muted-foreground aria-disabled:ring-0!"
                aria-disabled={!!running}
                onClick={() => {
                  if (!running) onStart({ step: number, label, seconds });
                }}
              >
                {!running
                  ? `Start a ${shortTime(seconds)} timer`
                  : secondsLeft(running, now) > 0
                    ? "Timer running"
                    : "Timer ended"}
              </button>
            );
          })}
        </div>
      )}
    </>
  );
}
