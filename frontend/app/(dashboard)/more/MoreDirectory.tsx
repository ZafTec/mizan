"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { Search, ChevronRight, X } from "lucide-react";
import type { NavGroup, NavItem } from "@/components/Layout/nav";
import { EmptyState } from "@/components/ui/states";

export default function MoreDirectory({
  groups,
  searchOnlyItems = [],
}: {
  groups: NavGroup[];
  searchOnlyItems?: NavItem[];
}) {
  const [query, setQuery] = useState("");
  const inputRef = useRef<HTMLInputElement>(null);
  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.key !== "/" || event.metaKey || event.ctrlKey || event.altKey)
        return;
      const active = document.activeElement;
      if (
        active instanceof HTMLInputElement ||
        active instanceof HTMLTextAreaElement ||
        (active instanceof HTMLElement && active.isContentEditable)
      )
        return;
      event.preventDefault();
      inputRef.current?.focus();
    }
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);
  const filtered = useMemo(() => {
    const needle = query.trim().toLowerCase();
    const base = groups
      .map((group) => ({
        ...group,
        items: group.items.filter(
          (item) =>
            !needle ||
            group.label.toLowerCase().includes(needle) ||
            item.label.toLowerCase().includes(needle) ||
            item.description?.toLowerCase().includes(needle) ||
            item.href.toLowerCase().includes(needle),
        ),
      }))
      .filter((group) => group.items.length);
    if (needle && searchOnlyItems.length) {
      const matched = searchOnlyItems.filter(
        (item) =>
          item.label.toLowerCase().includes(needle) ||
          item.description?.toLowerCase().includes(needle) ||
          item.href.toLowerCase().includes(needle),
      );
      if (matched.length)
        base.push({ label: "Account & Settings", items: matched });
    }
    return base;
  }, [groups, searchOnlyItems, query]);
  const resultCount = filtered.reduce(
    (total, group) => total + group.items.length,
    0,
  );
  return (
    <div>
      <div className="directory-search">
        <Search size={18} aria-hidden="true" />
        <input
          ref={inputRef}
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Find a feature…"
          aria-label="Search features"
          autoComplete="off"
        />
        {query && (
          <button
            className="icon-button"
            aria-label="Clear search"
            onClick={() => {
              setQuery("");
              inputRef.current?.focus();
            }}
          >
            <X size={16} />
          </button>
        )}
      </div>
      {query.trim() && (
        <p aria-live="polite" className="text-sm text-muted-foreground mb-6">
          {resultCount} {resultCount === 1 ? "result" : "results"}
        </p>
      )}
      {resultCount ? (
        <div className="grid grid-cols-2 items-start gap-x-14 gap-y-9 max-sm:grid-cols-1 max-sm:gap-8 [&_h2]:border-b [&_h2]:border-foreground [&_h2]:pb-3.5 [&_h2]:text-[18px] [&_h2]:font-semibold">
          {filtered.map((group) => (
            <section key={group.label}>
              <h2>{group.label}</h2>
              <div>
                {group.items.map((item) => (
                  <Link
                    key={item.href}
                    href={item.href}
                    className="flex min-h-[60px] items-center justify-between gap-4 border-b border-border px-1 py-3.5 text-[14px] transition-[background-color] duration-fast ease-out hover:bg-muted [&>svg]:shrink-0 [&>svg]:text-muted-foreground"
                  >
                    <span className="min-w-0">
                      <span className="block font-medium">{item.label}</span>
                      {item.description && (
                        <span className="block text-xs text-muted-foreground mt-1">
                          {item.description}
                        </span>
                      )}
                    </span>
                    <ChevronRight size={16} aria-hidden="true" />
                  </Link>
                ))}
              </div>
            </section>
          ))}
        </div>
      ) : (
        <EmptyState
          level={2}
          title="No matching features"
          action={
            <button
              type="button"
              className="btn-secondary"
              onClick={() => {
                setQuery("");
                inputRef.current?.focus();
              }}
            >
              Clear search
            </button>
          }
        >
          Try a shorter word, or clear the search to browse everything.
        </EmptyState>
      )}
    </div>
  );
}
