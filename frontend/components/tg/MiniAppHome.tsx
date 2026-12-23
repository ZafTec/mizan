"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ChevronRight } from "lucide-react";
import { ApiError } from "@/lib/api";
import { clientApi } from "@/lib/api.client";
import { getSession } from "@/lib/auth-client";
import {
  getPlanDay,
  logPlanEntry,
  type PlanDayView,
  type PlanEntry,
} from "@/lib/api/mealPlans";
import { listShoppingLists } from "@/lib/api/shoppingLists";
import { dateInTimeZone } from "@/lib/log-date";
import { formatMealType } from "@/lib/utils/mealType";
import { getErrorMessage } from "@/lib/toast";
import { useMainButton } from "@/lib/tg/useMainButton";
import {
  NAV_FORWARD,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import { preloadMiniAppPlan } from "./MiniAppPlan";
import { preloadMiniAppList } from "./MiniAppShoppingList";
import { openExternal } from "@/lib/tg/webApp";
import type { components } from "@/types/api.generated";

type Schemas = components["schemas"];
type Diary = Schemas["FoodDiaryResult"];
type Goal = Schemas["UserGoalDto"];
type ListSummary = Schemas["ShoppingListSummaryDto"];

type Home = {
  name: string | null;
  date: string;
  diary: Diary | null;
  goal: Goal | null;
  plan: PlanDayView | null;
  list: ListSummary | null;
};

/** Each part is fetched on its own; one that fails or has nothing is left off the page. */
async function load(): Promise<Home> {
  const user = await getSession();
  const date = dateInTimeZone(user.timeZoneId || "UTC");
  const [diary, goal, plan, lists] = await Promise.allSettled([
    clientApi<Diary>(`/api/Meals?date=${date}`),
    clientApi<Goal | null>("/api/Goals", { expectedStatuses: [404] }),
    getPlanDay(date),
    listShoppingLists(1),
  ]);
  const value = <T,>(result: PromiseSettledResult<T>) =>
    result.status === "fulfilled" ? result.value : null;
  return {
    name: user.name?.split(" ")[0] || null,
    date,
    diary: value(diary),
    goal: value(goal),
    plan: value(plan),
    list: value(lists)?.items[0] ?? null,
  };
}

const entryName = (entry: PlanEntry) =>
  entry.recipeTitle || entry.foodName || entry.text || "Planned meal";

function nextEntry(plan: PlanDayView | null) {
  for (const slot of plan?.day.slots ?? [])
    for (const entry of slot.entries)
      if (!entry.logged) return { slot: slot.slot, entry };
  return null;
}

const longDate = (date: string) =>
  new Date(`${date}T12:00:00Z`).toLocaleDateString(undefined, {
    weekday: "long",
    day: "numeric",
    month: "long",
    timeZone: "UTC",
  });

/**
 * The Mini App's first page, /tg (design board TgHome.dc.html): today's
 * totals as the API counts them, the next meal on today's plan with a Log
 * button, and the ways to log, see the plan and the shopping list. Every link
 * stays inside /tg; the full app opens in the browser.
 */
export default function MiniAppHome() {
  const router = useRouter();
  const [home, setHome] = useState<Home | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [logging, setLogging] = useState(false);
  const [logged, setLogged] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    try {
      const next = await load();
      setHome(next);
      // The pages these rows open render at once, so their titles travel from the row.
      if (next.plan) void preloadMiniAppPlan();
      if (next.list) void preloadMiniAppList();
    } catch (error) {
      setFailure(getErrorMessage(error, "Could not load today."));
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- loads once on mount; state changes come from the request
    void refresh();
  }, [refresh]);

  useMainButton({
    text: "Log a meal",
    onClick: () => router.push("/tg/log", { transitionTypes: NAV_FORWARD }),
  });

  if (failure)
    return (
      <section className="log-page space-y-4">
        <p role="alert" className="text-base">
          {failure}
        </p>
        <button
          type="button"
          className="btn-secondary min-h-11"
          onClick={() => window.location.reload()}
        >
          Try again
        </button>
      </section>
    );
  if (!home)
    return (
      <p role="status" className="text-muted-foreground">
        Loading today…
      </p>
    );

  const next = nextEntry(home.plan);
  const totals = home.diary?.totals;
  const target = home.goal?.targetCalories;
  const proteinTarget = home.goal?.targetProteinGrams;

  const logNext = async () => {
    if (!home.plan || !next) return;
    setLogging(true);
    try {
      await logPlanEntry(home.plan.planId, next.entry.id);
      setLogged(`${entryName(next.entry)} logged.`);
      await refresh();
    } catch (error) {
      setLogged(
        error instanceof ApiError
          ? getErrorMessage(error, "Could not log it.")
          : "Could not log it.",
      );
    } finally {
      setLogging(false);
    }
  };

  return (
    <div className="flex flex-col gap-6" data-testid="tg-home">
      <header className="flex flex-col gap-1">
        <p className="text-[10px] font-semibold tracking-[0.14em] uppercase text-muted-foreground">
          {longDate(home.date)}
        </p>
        <h1 className="text-2xl font-semibold">
          {home.name ? `Hi ${home.name}` : "Today"}
        </h1>
      </header>

      {totals && (
        <section
          aria-label="Today"
          className="border-y border-t-foreground border-b-border py-4"
        >
          <p className="flex items-baseline gap-2">
            <span className="tabular-nums text-[34px] leading-none font-semibold">
              {target && target > 0
                ? Math.abs(
                    Math.round(target - totals.calories),
                  ).toLocaleString()
                : Math.round(totals.calories).toLocaleString()}
            </span>
            <span className="text-sm text-muted-foreground">
              {target && target > 0
                ? target - totals.calories >= 0
                  ? `kcal left of ${target.toLocaleString()}`
                  : `kcal over ${target.toLocaleString()}`
                : "kcal"}
            </span>
          </p>
          {target && target > 0 ? (
            <Meter
              label="Energy"
              value={totals.calories}
              target={target}
              unit="kcal"
            />
          ) : null}
          {proteinTarget && proteinTarget > 0 ? (
            <Meter
              label="Protein"
              value={totals.protein}
              target={proteinTarget}
              unit="g"
              color="var(--protein)"
            />
          ) : null}
          <p className="tabular-nums mt-3 flex flex-wrap gap-x-4 gap-y-1 text-sm">
            {!(proteinTarget && proteinTarget > 0) && (
              <span>Protein {Math.round(totals.protein)} g</span>
            )}
            <span>Carbs {Math.round(totals.carbs)} g</span>
            <span>Fat {Math.round(totals.fat)} g</span>
          </p>
        </section>
      )}

      {next && (
        <section
          aria-label="Next on your plan"
          className="flex items-center gap-3 border-b border-border pb-4"
        >
          <span className="min-w-0 flex-1">
            <span className="block text-[10px] font-semibold tracking-[0.14em] uppercase text-muted-foreground">
              Next on your plan · {formatMealType(next.slot)}
            </span>
            <span className="mt-1 block text-[17px] font-medium break-words">
              {entryName(next.entry)}
            </span>
          </span>
          <button
            type="button"
            className="btn-secondary min-h-11"
            disabled={logging}
            onClick={logNext}
            aria-label={`Log ${entryName(next.entry)}`}
          >
            {logging ? "Logging…" : "Log"}
          </button>
        </section>
      )}
      {logged && (
        <p
          role="status"
          className="-mt-3 text-sm transition-opacity duration-medium ease-out starting:opacity-0"
        >
          {logged}
        </p>
      )}

      <nav aria-label="Actions">
        <ul>
          <Action
            href="/tg/log"
            title="Log a meal"
            shared="tg-log-title"
            detail="Search, or write what you ate"
          />
          {home.plan && (
            <Action
              href="/tg/plan"
              title="Today's plan"
              shared={`plan-title-${home.plan.planId}`}
              detail={`${home.plan.day.loggedCount} of ${home.plan.day.entryCount} logged`}
            />
          )}
          {home.list && (
            <Action
              href="/tg/shopping-list"
              title="Shopping list"
              shared={`list-title-${home.list.id}`}
              detail={`${home.list.totalItems} item${home.list.totalItems === 1 ? "" : "s"} · ${home.list.checkedItems} ticked`}
            />
          )}
        </ul>
      </nav>

      <button
        type="button"
        className="text-link self-start text-sm"
        onClick={() => openExternal(`${window.location.origin}/today`)}
      >
        Open in browser
      </button>
    </div>
  );
}

function Action({
  href,
  title,
  shared,
  detail,
}: {
  href: string;
  title: string;
  /** The name the opened page's title carries, so the row's title travels into it. */
  shared: string;
  detail: string;
}) {
  return (
    <li>
      <Link
        href={href}
        transitionTypes={NAV_FORWARD}
        className="ledger-row transition-colors hover:bg-muted"
      >
        <span className="min-w-0 flex-1">
          <SharedTitle name={shared}>
            <span className="block text-[15px] font-medium">{title}</span>
          </SharedTitle>
          <span className="mt-0.5 block text-[13px] text-muted-foreground">
            {detail}
          </span>
        </span>
        <ChevronRight
          aria-hidden="true"
          size={18}
          strokeWidth={1.6}
          className="text-muted-foreground"
        />
      </Link>
    </li>
  );
}

/**
 * One amount against its target: a thin bar scaled from the left (transform
 * only, so it never reflows) with the figures in words beside it, so the bar
 * is never the only way to read it.
 */
function Meter({
  label,
  value,
  target,
  unit,
  color = "var(--foreground)",
}: {
  label: string;
  value: number;
  target: number;
  unit: string;
  color?: string;
}) {
  const share = Math.min(1, Math.max(0, value / target));
  return (
    <div className="mt-3">
      <p className="flex justify-between gap-3 text-sm">
        <span className="text-muted-foreground">{label}</span>
        <span className="tabular-nums">
          {Math.round(value).toLocaleString()} of{" "}
          {Math.round(target).toLocaleString()} {unit}
        </span>
      </p>
      <div
        role="meter"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={Math.round(target)}
        aria-valuenow={Math.round(value)}
        aria-valuetext={`${Math.round(value)} of ${Math.round(target)} ${unit}`}
        className="mt-1.5 h-1.5 overflow-hidden rounded-[1px] bg-muted"
      >
        <div
          className="h-full w-full origin-left transition-transform duration-slow ease-out"
          style={{ background: color, transform: `scaleX(${share})` }}
        />
      </div>
    </div>
  );
}
