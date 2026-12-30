"use client";

import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  useSyncExternalStore,
} from "react";
import { useRouter } from "next/navigation";
import * as Dialog from "@radix-ui/react-dialog";
import { ChevronRight, Plus, Search } from "lucide-react";
import { DialogContent } from "@/components/ui/dialog";
import {
  openLogEntry,
  type LogKind,
} from "@/components/logging/LogEntryButton";
import { clientApi } from "@/lib/api.client";
import { slugOf } from "@/lib/slug";
import { visibleGroups } from "./nav";

type JumpItem = {
  id: string;
  group: string;
  label: string;
  description?: string;
  href?: string;
  logKind?: LogKind;
};

type FoodHit = {
  id: string;
  slug?: string | null;
  name: string;
  brand?: string | null;
};
type RecipeHit = { id: string; slug?: string | null; title: string };
type Found = { term: string; items: JumpItem[]; failed: boolean };

/** How long typing pauses before the panel asks the API for foods and recipes. */
export const FIND_DELAY_MS = 150;

/** The foods and recipes that match a term, as rows that open their pages. */
export async function findRecords(term: string): Promise<Found> {
  const params = new URLSearchParams({ SearchTerm: term, PageSize: "5" });
  const [foods, recipes] = await Promise.allSettled([
    clientApi<{ items: FoodHit[] }>(`/api/Foods/search?${params}`),
    clientApi<{ items: RecipeHit[] }>(
      `/api/Recipes?${params}&IncludePublic=true`,
    ),
  ]);
  return {
    term,
    failed: foods.status === "rejected" || recipes.status === "rejected",
    items: [
      ...(recipes.status === "fulfilled"
        ? (recipes.value.items ?? [])
        : []
      ).map((recipe): JumpItem => ({
        id: `recipe-${recipe.id}`,
        group: "Recipes",
        label: recipe.title,
        href: `/recipes/${slugOf(recipe)}`,
      })),
      ...(foods.status === "fulfilled" ? (foods.value.items ?? []) : []).map(
        (food): JumpItem => ({
          id: `food-${food.id}`,
          group: "Foods",
          label: food.name,
          description: food.brand ?? undefined,
          href: `/ingredients/${slugOf(food)}`,
        }),
      ),
    ],
  };
}

const noSubscribe = () => () => {};

/** Apple keyboards show ⌘, every other one Ctrl (Jakob's law). The server renders Ctrl. */
export function useShortcutLabel() {
  return useSyncExternalStore(
    noSubscribe,
    () =>
      /Mac|iPhone|iPad/.test(navigator.platform || navigator.userAgent)
        ? "⌘K"
        : "Ctrl K",
    () => "Ctrl K",
  );
}

const QUICK_LOG_ITEMS: JumpItem[] = [
  {
    id: "log-meal",
    group: "Log",
    label: "Log a meal",
    description: "Search, say what you ate, or snap a photo",
    logKind: "meal",
  },
  {
    id: "log-workout",
    group: "Log",
    label: "Log a past workout",
    description: "Add the exercises and sets you did",
    logKind: "workout",
  },
  {
    id: "log-measurement",
    group: "Log",
    label: "Log a measurement",
    description: "Record weight or waist",
    logKind: "measurement",
  },
];

const CORE_ROUTES: JumpItem[] = [
  {
    id: "route-today",
    group: "Pages",
    label: "Today",
    description: "Daily log, calories remaining and meals",
    href: "/today",
  },
  {
    id: "route-history",
    group: "Pages",
    label: "History",
    description: "14-day adherence strip and past logs",
    href: "/history",
  },
  {
    id: "route-progress",
    group: "Pages",
    label: "Progress",
    description: "Single-axis trends and target bands",
    href: "/progress",
  },
  {
    id: "route-more",
    group: "Pages",
    label: "More",
    description: "All secondary workspaces",
    href: "/more",
  },
];

const SETTINGS_ANCHORS: JumpItem[] = [
  {
    id: "set-account",
    group: "Settings",
    label: "Account & Profile",
    description: "Name and avatar",
    href: "/profile/settings#account",
  },
  {
    id: "set-day",
    group: "Settings",
    label: "Time zone & prices",
    description: "Your day and grocery region",
    href: "/profile/settings#day",
  },
  {
    id: "set-assistant",
    group: "Settings",
    label: "Assistant permissions & usage",
    description: "Choose what Mizan AI can read",
    href: "/profile/settings#assistant",
  },
  {
    id: "set-appearance",
    group: "Settings",
    label: "Appearance",
    description: "Light, dark, density and motion",
    href: "/profile/settings#appearance",
  },
  {
    id: "set-security",
    group: "Settings",
    label: "Sign-in & security",
    description: "Password and sessions",
    href: "/profile/settings#security",
  },
  {
    id: "set-data",
    group: "Settings",
    label: "Export data",
    description: "Download your log as JSON",
    href: "/profile/settings#data",
  },
  {
    id: "set-billing",
    group: "Settings",
    label: "Billing & subscription",
    description: "Plan, invoices and AI quota",
    href: "/billing",
  },
];

export default function CommandPalette({
  isAdmin,
  date,
}: {
  isAdmin: boolean;
  date?: string;
}) {
  const router = useRouter();
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [active, setActive] = useState(0);
  const [found, setFound] = useState<Found | null>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLDivElement>(null);
  const listId = useId();
  const shortcut = useShortcutLabel();
  const term = query.trim();

  const allItems = useMemo<JumpItem[]>(() => {
    const moreItems = visibleGroups(isAdmin).flatMap((group) =>
      group.items.map((item) => ({
        id: `more-${item.href}`,
        group: group.label,
        label: item.label,
        description: item.description,
        href: item.href,
      })),
    );
    return [
      ...QUICK_LOG_ITEMS,
      ...CORE_ROUTES,
      ...moreItems,
      ...SETTINGS_ANCHORS,
    ];
  }, [isAdmin]);

  // Foods and recipes come from the API once two letters are typed. A slow
  // answer for an older term is dropped.
  useEffect(() => {
    if (term.length < 2) return;
    let current = true;
    const timer = window.setTimeout(async () => {
      const next = await findRecords(term);
      if (current) setFound(next);
    }, FIND_DELAY_MS);
    return () => {
      current = false;
      window.clearTimeout(timer);
    };
  }, [term]);

  const records = term.length >= 2 && found?.term === term ? found : null;
  const searching = term.length >= 2 && !records;

  const filtered = useMemo(() => {
    const needle = term.toLowerCase();
    if (!needle) return allItems.slice(0, 12);
    const pages = allItems.filter(
      (item) =>
        item.label.toLowerCase().includes(needle) ||
        item.group.toLowerCase().includes(needle) ||
        item.description?.toLowerCase().includes(needle) ||
        item.href?.toLowerCase().includes(needle),
    );
    return [...pages, ...(records?.items ?? [])];
  }, [allItems, term, records]);

  const activeIndex = Math.min(active, Math.max(0, filtered.length - 1));
  const optionId = (idx: number) => `${listId}-option-${idx}`;

  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setOpen((prev) => !prev);
      }
    }
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);

  function move(next: number) {
    setActive(next);
    listRef.current
      ?.querySelector(`#${CSS.escape(optionId(next))}`)
      ?.scrollIntoView({ block: "nearest" });
  }

  function reset() {
    setQuery("");
    setActive(0);
    setFound(null);
  }

  function run(item: JumpItem | undefined) {
    if (!item) return;
    setOpen(false);
    reset();
    if (item.logKind) {
      openLogEntry({ kind: item.logKind, date });
    } else if (item.href) {
      router.push(item.href);
    }
  }

  return (
    <Dialog.Root
      open={open}
      onOpenChange={(next) => {
        setOpen(next);
        if (!next) reset();
      }}
    >
      <Dialog.Trigger asChild>
        <button
          type="button"
          className="hidden h-9 min-w-[240px] max-w-[340px] flex-1 items-center gap-2.5 rounded-md border border-border bg-card px-2.5 text-[13px] text-muted-foreground transition-colors hover:border-input hover:text-foreground md:flex"
          aria-label="Search or jump to a page"
          aria-keyshortcuts="Control+K Meta+K"
        >
          <Search className="size-[15px] shrink-0" aria-hidden="true" />
          <span className="truncate">Search foods, recipes, or jump…</span>
          <kbd className="ml-auto rounded-sm border border-input bg-background px-1.5 py-0.5 text-[10.5px] font-semibold whitespace-nowrap text-muted-foreground">
            {shortcut}
          </kbd>
        </button>
      </Dialog.Trigger>
      {/* Anchored near the top, not centred, so the box stays where the eye
          went when the list grows; it never leaves the window (#326). It
          opens with a short fade and no scale, as a tool used many times a
          day should (ui-motion-laws 20). */}
      <DialogContent
        showClose={false}
        placement="top"
        className="max-w-[560px] gap-0 p-0"
      >
        <Dialog.Title className="sr-only">
          Search foods and recipes, jump to a page, or log an entry
        </Dialog.Title>
        <Dialog.Description className="sr-only">
          Type to find foods, recipes, pages, settings, or quick log actions.
        </Dialog.Description>
        <div className="flex shrink-0 items-center gap-2.5 border-b border-border px-4">
          <Search
            className="size-4 shrink-0 text-muted-foreground"
            aria-hidden="true"
          />
          <input
            ref={inputRef}
            autoFocus
            role="combobox"
            aria-label="Search"
            aria-expanded="true"
            aria-controls={listId}
            aria-autocomplete="list"
            aria-activedescendant={
              filtered.length ? optionId(activeIndex) : undefined
            }
            value={query}
            onChange={(event) => {
              setQuery(event.target.value);
              setActive(0);
            }}
            onKeyDown={(event) => {
              if (event.key === "ArrowDown" && filtered.length) {
                event.preventDefault();
                move((activeIndex + 1) % filtered.length);
              } else if (event.key === "ArrowUp" && filtered.length) {
                event.preventDefault();
                move((activeIndex - 1 + filtered.length) % filtered.length);
              } else if (event.key === "Enter" && filtered.length) {
                event.preventDefault();
                run(filtered[activeIndex]);
              }
            }}
            placeholder="Search foods, recipes, pages or settings…"
            className="h-12 min-w-0 flex-1 bg-transparent text-sm text-foreground outline-none placeholder:text-muted-foreground"
          />
          {query ? (
            <button
              type="button"
              onClick={() => {
                reset();
                inputRef.current?.focus();
              }}
              className="-mr-2 min-h-11 px-2 text-xs text-muted-foreground hover:text-foreground"
            >
              Clear
            </button>
          ) : (
            <kbd className="rounded-sm border border-input px-1.5 py-0.5 text-[10.5px] font-semibold text-muted-foreground">
              Esc
            </kbd>
          )}
        </div>
        <div
          ref={listRef}
          id={listId}
          className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-1.5"
          role="listbox"
          aria-label="Results"
        >
          {filtered.length === 0 && !searching ? (
            <p className="px-3 py-8 text-center text-sm text-muted-foreground">
              Nothing matches “{term}”.
            </p>
          ) : (
            filtered.map((item, idx) => (
              <button
                key={item.id}
                id={optionId(idx)}
                type="button"
                role="option"
                tabIndex={-1}
                aria-selected={idx === activeIndex}
                onMouseMove={() => idx !== activeIndex && setActive(idx)}
                onClick={() => run(item)}
                className={`flex min-h-12 w-full items-center gap-3 rounded-sm px-3 py-2 text-left text-sm ${
                  idx === activeIndex
                    ? "bg-muted text-foreground"
                    : "text-foreground/90"
                }`}
              >
                <span className="min-w-0 flex-1">
                  <span className="flex items-center gap-2">
                    <span className="truncate font-medium">{item.label}</span>
                    <span className="shrink-0 text-[11px] text-muted-foreground">
                      {item.group}
                    </span>
                  </span>
                  {item.description && (
                    <span className="mt-0.5 block truncate text-xs text-muted-foreground">
                      {item.description}
                    </span>
                  )}
                </span>
                {item.logKind ? (
                  <Plus
                    className="size-4 shrink-0 text-teal"
                    aria-hidden="true"
                  />
                ) : (
                  <ChevronRight
                    className="size-4 shrink-0 text-muted-foreground"
                    aria-hidden="true"
                  />
                )}
              </button>
            ))
          )}
          {searching && (
            <p
              className="px-3 py-3 text-xs text-muted-foreground"
              role="status"
            >
              Looking for foods and recipes…
            </p>
          )}
          {records?.failed && (
            <p
              className="px-3 py-3 text-xs text-muted-foreground"
              role="status"
            >
              Some foods or recipes could not load.
            </p>
          )}
        </div>
      </DialogContent>
    </Dialog.Root>
  );
}
