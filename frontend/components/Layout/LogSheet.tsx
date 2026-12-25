"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import * as Dialog from "@radix-ui/react-dialog";
import { ChevronRight } from "lucide-react";
import { Icon } from "@/components/ui/icon";
import { DialogContent } from "@/components/ui/dialog";
import { Drawer, DrawerContent } from "@/components/ui/drawer";
import { useNarrowScreen } from "@/lib/hooks/useMediaQuery";
import MealSheet, {
  type LoggedMeal,
} from "@/components/logging/sheet/MealSheet";
import {
  drinkRef,
  loggedName,
  showLoggedToast,
} from "@/components/logging/loggedToast";
import { markSheetOpen } from "@/components/logging/mealDraft";
import { changeList } from "@/components/motion/changeList";
import { formatMealType } from "@/lib/utils/mealType";
import DrinkLogForm from "@/components/hydration/DrinkLogForm";
import type { Drink } from "@/lib/api/hydration";
import MeasurementLogForm from "@/components/logging/MeasurementLogForm";
import { type LogKind } from "@/components/logging/LogEntryButton";
import type { RecipeResult } from "@/components/logging/logging";
import { appToast } from "@/lib/toast";
import { useSession } from "@/lib/auth-client";

type LogSheetProps = {
  onClose: () => void;
  initialKind?: LogKind;
  initialDate?: string;
  initialMealType?: string;
  initialRecipe?: RecipeResult;
};

/**
 * Every entry starts over the current page and returns to that same context. The shell mounts a fresh one on
 * every opening, so saved or dismissed values never leak into the next meal. The drawer or dialog owns focus
 * trapping, Escape and scroll locking.
 */
export default function LogSheet({
  onClose,
  initialKind,
  initialDate,
  initialMealType,
  initialRecipe,
}: LogSheetProps) {
  const router = useRouter();
  const narrow = useNarrowScreen();
  const { data: session } = useSession();
  const timeZone = session?.user.timeZoneId || "UTC";
  const userId = session?.user.id ?? "";
  const [kind, setKind] = useState<LogKind | null>(initialKind ?? null);
  const [busy, setBusy] = useState(false);
  // On a phone the meal sheet opens at half height over the page and takes the full height once food is added.
  const [expanded, setExpanded] = useState(false);
  const expand = useCallback(() => setExpanded(true), []);
  const dragStart = useRef<number | null>(null);
  const titleRef = useRef<HTMLHeadingElement>(null);
  const title =
    kind === "meal"
      ? "Log a meal"
      : kind === "drink"
        ? "Log a drink"
        : kind === "measurement"
          ? "Log a measurement"
          : kind === "workout"
            ? "Log a workout"
            : "What would you like to log?";
  const description =
    kind === "meal"
      ? "Say what you ate, show it, or search. You check everything before it is saved."
      : kind === "drink"
        ? "Water, coffee, or anything else you drank."
        : kind === "measurement"
          ? "A quick check-in. Add only the measurements you took."
          : kind === "workout"
            ? "Start a session or pick up where you left off."
            : "A meal, a drink, a training session, or a body measurement.";

  useEffect(() => {
    titleRef.current?.focus();
  }, [kind]);

  useEffect(() => {
    markSheetOpen(true);
    return () => markSheetOpen(false);
  }, []);

  function saved(message: string) {
    appToast.success(message);
    router.refresh();
    onClose();
  }

  function drinkLogged(drink: Drink) {
    const refresh = () => changeList(() => router.refresh());
    const ref = drinkRef(drink);
    showLoggedToast(`Logged ${loggedName(ref)}`, [ref], refresh);
    refresh();
    onClose();
  }

  function mealLogged({ mealType, refs }: LoggedMeal) {
    const title =
      refs.length === 1
        ? `Logged ${loggedName(refs[0])}`
        : `Logged ${refs.every((ref) => ref.drink) ? `${refs.length} drinks` : `${formatMealType(mealType)}, ${refs.length} items`}`;
    showLoggedToast(title, refs, () => changeList(() => router.refresh()));
    changeList(() => router.refresh());
    onClose();
  }

  const surface = {
    onOpenAutoFocus: (event: Event) => {
      event.preventDefault();
      titleRef.current?.focus();
    },
    onEscapeKeyDown: (event: KeyboardEvent) => {
      if (busy) event.preventDefault();
    },
    onPointerDownOutside: (event: Event) => {
      if (busy) event.preventDefault();
    },
  };
  const close = (next: boolean) => {
    if (!next && !busy) onClose();
  };

  const body = (
    <>
      <header
        className={`shrink-0 ${kind === "meal" ? "mb-2" : "mb-6"} ${narrow ? "pt-3" : ""}`}
        onPointerDown={(event) => {
          dragStart.current = event.clientY;
        }}
        onPointerUp={(event) => {
          // Pulled up from the top of the half sheet: take the full height.
          if (
            dragStart.current !== null &&
            dragStart.current - event.clientY > 24
          )
            setExpanded(true);
          dragStart.current = null;
        }}
      >
        <div
          className={`flex items-center justify-between gap-4 ${kind === "meal" ? "" : "mb-3"}`}
        >
          {kind ? (
            <button
              type="button"
              onClick={() => setKind(null)}
              disabled={busy}
              className="flex min-h-11 items-center gap-2 text-sm text-muted-foreground disabled:opacity-50"
            >
              All entries
            </button>
          ) : (
            <span />
          )}
          <Dialog.Close
            aria-label="Close logging"
            disabled={busy}
            className="-mr-2 flex h-11 w-11 items-center justify-center rounded-sm text-muted-foreground hover:bg-muted disabled:opacity-50"
          >
            <Icon name="x" size={20} aria-hidden="true" />
          </Dialog.Close>
        </div>
        {kind !== "meal" && (
          <>
            <Dialog.Title
              ref={titleRef}
              tabIndex={-1}
              className="text-xl font-semibold tracking-tight outline-none"
            >
              {title}
            </Dialog.Title>
            <Dialog.Description className="mt-2 text-sm leading-relaxed text-muted-foreground">
              {description}
            </Dialog.Description>
          </>
        )}
      </header>
      {kind !== "meal" && (
        // The header stays put; what is below it scrolls.
        <div className="-mx-5 min-h-0 flex-1 overflow-y-auto overscroll-contain px-5 pb-[calc(1.25rem+env(safe-area-inset-bottom,0px))] sm:-mx-6 sm:px-6 sm:pb-6">
          {kind === null && (
            <div className="divide-y divide-border border-y border-border">
              {(
                [
                  {
                    kind: "meal",
                    title: "Meal",
                    detail: "Describe it, snap it, or search",
                  },
                  {
                    kind: "drink",
                    title: "Water or a drink",
                    detail: "A glass, a bottle, or any amount",
                  },
                  {
                    kind: "workout",
                    title: "Workout",
                    detail: "Exercises, sets, and reps",
                  },
                  {
                    kind: "measurement",
                    title: "Measurement",
                    detail: "Weight and body measurements",
                  },
                ] as const
              ).map((item) => (
                <button
                  key={item.kind}
                  type="button"
                  onClick={() => setKind(item.kind)}
                  className="flex min-h-[88px] w-full items-center gap-4 px-1 py-4 text-left transition-colors hover:bg-muted"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block font-semibold">{item.title}</span>
                    <span className="mt-1 block text-sm text-muted-foreground">
                      {item.detail}
                    </span>
                  </span>
                  <ChevronRight
                    aria-hidden="true"
                    size={17}
                    strokeWidth={1.7}
                    className="shrink-0 text-muted-foreground"
                  />
                </button>
              ))}
            </div>
          )}
          {kind === "drink" && (
            <DrinkLogForm
              initialDate={initialDate}
              timeZone={timeZone}
              onSaved={drinkLogged}
              onBusyChange={setBusy}
            />
          )}
          {kind === "measurement" && (
            <MeasurementLogForm
              initialDate={initialDate}
              timeZone={timeZone}
              onSaved={saved}
              onBusyChange={setBusy}
            />
          )}
          {kind === "workout" && (
            <div className="space-y-5">
              <p className="text-sm leading-relaxed text-muted-foreground">
                Your workout has its own space so you can record sets as you
                train. An active session is saved as you go.
              </p>
              <Link
                href={
                  initialDate
                    ? `/workout/active?date=${encodeURIComponent(initialDate)}`
                    : "/workout/active"
                }
                onClick={onClose}
                className="btn-primary min-h-11 w-full"
              >
                Open workout
              </Link>
            </div>
          )}
        </div>
      )}
      {kind === "meal" && userId && (
        <MealSheet
          userId={userId}
          titleRef={titleRef}
          initialDate={initialDate}
          initialMealType={initialMealType}
          initialRecipe={initialRecipe}
          timeZone={timeZone}
          onLogged={mealLogged}
          onBusyChange={setBusy}
          onExpand={expand}
        />
      )}
    </>
  );

  // A phone gets a sheet from the bottom that drags closed; a wider screen a centred dialog.
  return narrow ? (
    <Drawer open onOpenChange={close} dismissible={!busy}>
      <DrawerContent
        {...surface}
        className={`px-5 ${kind === "meal" ? (expanded ? "h-[92dvh]" : "h-[62dvh]") : ""}`}
        data-expanded={kind === "meal" ? expanded : undefined}
      >
        {body}
      </DrawerContent>
    </Drawer>
  ) : (
    <Dialog.Root open onOpenChange={close}>
      <DialogContent
        {...surface}
        showClose={false}
        className={`gap-0 pb-0 ${kind === "meal" ? "h-[min(780px,calc(100dvh-2rem))]" : ""}`}
      >
        {body}
      </DialogContent>
    </Dialog.Root>
  );
}
