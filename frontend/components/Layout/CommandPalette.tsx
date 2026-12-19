"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import * as Dialog from "@radix-ui/react-dialog";
import { ChevronRight, Plus, Search } from "lucide-react";
import { DialogContent } from "@/components/ui/dialog";
import {
  openLogEntry,
  type LogKind,
} from "@/components/logging/LogEntryButton";
import { visibleGroups } from "./nav";

type JumpItem = {
  id: string;
  group: string;
  label: string;
  description?: string;
  href?: string;
  logKind?: LogKind;
};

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
    label: "Start a workout",
    description: "Open active training session",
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
  const inputRef = useRef<HTMLInputElement>(null);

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

  const filtered = useMemo(() => {
    const needle = query.trim().toLowerCase();
    if (!needle) return allItems.slice(0, 12);
    return allItems.filter(
      (item) =>
        item.label.toLowerCase().includes(needle) ||
        item.group.toLowerCase().includes(needle) ||
        item.description?.toLowerCase().includes(needle) ||
        item.href?.toLowerCase().includes(needle),
    );
  }, [allItems, query]);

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

  function run(item: JumpItem | undefined) {
    if (!item) return;
    setOpen(false);
    setQuery("");
    setActive(0);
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
        if (!next) {
          setQuery("");
          setActive(0);
        }
      }}
    >
      <Dialog.Trigger asChild>
        <button
          type="button"
          className="hidden h-9 min-w-[240px] max-w-[340px] flex-1 items-center gap-2.5 rounded-[3px] border border-border bg-card px-2.5 text-[13px] text-muted-foreground transition-colors hover:border-input hover:text-foreground md:flex"
          aria-label="Search or jump to a page"
        >
          <Search className="size-[15px] shrink-0" aria-hidden="true" />
          <span className="truncate">Search foods, recipes, or jump…</span>
          <kbd className="ml-auto rounded-[2px] border border-input bg-background px-1.5 py-0.5 text-[10.5px] font-semibold text-muted-foreground">
            ⌘K
          </kbd>
        </button>
      </Dialog.Trigger>
      <DialogContent className="top-[18%] max-w-[540px] -translate-y-0 gap-0 overflow-hidden p-0">
        <Dialog.Title className="sr-only">
          Jump to a page or log an entry
        </Dialog.Title>
        <Dialog.Description className="sr-only">
          Type to filter pages, settings, or quick log actions.
        </Dialog.Description>
        <div className="flex items-center gap-2.5 border-b border-border px-4">
          <Search
            className="size-4 shrink-0 text-muted-foreground"
            aria-hidden="true"
          />
          <input
            ref={inputRef}
            autoFocus
            value={query}
            onChange={(event) => {
              setQuery(event.target.value);
              setActive(0);
            }}
            onKeyDown={(event) => {
              if (event.key === "ArrowDown" && filtered.length) {
                event.preventDefault();
                setActive((idx) => (idx + 1) % filtered.length);
              } else if (event.key === "ArrowUp" && filtered.length) {
                event.preventDefault();
                setActive(
                  (idx) => (idx - 1 + filtered.length) % filtered.length,
                );
              } else if (event.key === "Enter" && filtered.length) {
                event.preventDefault();
                run(filtered[Math.min(active, filtered.length - 1)]);
              }
            }}
            placeholder="Search pages, settings, or log actions…"
            className="h-12 min-w-0 flex-1 bg-transparent text-sm text-foreground outline-none placeholder:text-muted-foreground"
          />
          {query && (
            <button
              type="button"
              onClick={() => {
                setQuery("");
                setActive(0);
                inputRef.current?.focus();
              }}
              className="text-xs text-muted-foreground hover:text-foreground"
            >
              Clear
            </button>
          )}
        </div>
        <div
          className="max-h-[360px] overflow-y-auto p-1.5"
          role="listbox"
          aria-label="Jump results"
        >
          {filtered.length === 0 ? (
            <p className="px-3 py-8 text-center text-sm text-muted-foreground">
              Nothing matches “{query.trim()}”.
            </p>
          ) : (
            filtered.map((item, idx) => (
              <button
                key={item.id}
                type="button"
                role="option"
                aria-selected={idx === active}
                onMouseEnter={() => setActive(idx)}
                onClick={() => run(item)}
                className={`flex min-h-12 w-full items-center gap-3 rounded-[3px] px-3 py-2 text-left text-sm transition-colors ${
                  idx === active
                    ? "bg-muted text-foreground"
                    : "text-foreground/90 hover:bg-muted"
                }`}
              >
                <span className="min-w-0 flex-1">
                  <span className="flex items-center gap-2">
                    <span className="font-medium">{item.label}</span>
                    <span className="text-[11px] text-muted-foreground">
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
                    className="size-4 shrink-0 text-chart-1"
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
        </div>
      </DialogContent>
    </Dialog.Root>
  );
}
