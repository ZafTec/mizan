"use client";

import { Search, X } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState, useCallback, useEffect } from "react";
import { useDebounce } from "@/lib/hooks/useDebounce";

const TAG_SUGGESTIONS = [
  "HIGH-PROTEIN",
  "LOW-CARB",
  "QUICK",
  "VEGAN",
  "VEGETARIAN",
  "GLUTEN-FREE",
] as const;

const TAG_ICONS: Record<string, string> = {};

const SORT_OPTIONS = [
  { label: "Newest", sortBy: "createdAt", sortOrder: "desc" },
  { label: "Oldest", sortBy: "createdAt", sortOrder: "asc" },
  { label: "Title A-Z", sortBy: "title", sortOrder: "asc" },
  { label: "Title Z-A", sortBy: "title", sortOrder: "desc" },
  {
    label: "P/Cal High\u2192Low",
    sortBy: "proteinCalorieRatio",
    sortOrder: "desc",
  },
  {
    label: "P/Cal Low\u2192High",
    sortBy: "proteinCalorieRatio",
    sortOrder: "asc",
  },
] as const;

interface RecipeFiltersProps {
  currentSearch?: string;
  currentTags?: string[];
  currentSortBy?: string;
  currentSortOrder?: string;
}

export default function RecipeFilters({
  currentSearch = "",
  currentTags = [],
  currentSortBy,
  currentSortOrder,
}: RecipeFiltersProps) {
  const router = useRouter();
  const [search, setSearch] = useState(currentSearch);
  const debouncedSearch = useDebounce(search, 400);

  const buildUrl = useCallback(
    (overrides: {
      search?: string;
      tags?: string[];
      sortBy?: string;
      sortOrder?: string;
    }) => {
      const params = new URLSearchParams();
      const s = overrides.search ?? debouncedSearch;
      const t = overrides.tags ?? currentTags;
      const sb = overrides.sortBy ?? currentSortBy;
      const so = overrides.sortOrder ?? currentSortOrder;

      if (s) params.set("search", s);
      t.forEach((tag) => params.append("tags", tag));
      if (sb) params.set("sortBy", sb);
      if (so) params.set("sortOrder", so);

      const qs = params.toString();
      return qs ? `/recipes?${qs}` : "/recipes";
    },
    [debouncedSearch, currentTags, currentSortBy, currentSortOrder],
  );

  useEffect(() => {
    if (debouncedSearch !== currentSearch) {
      router.push(buildUrl({ search: debouncedSearch }));
    }
  }, [debouncedSearch, currentSearch, router, buildUrl]);

  const toggleTag = (tag: string) => {
    const next = currentTags.includes(tag)
      ? currentTags.filter((t) => t !== tag)
      : [...currentTags, tag];
    router.push(buildUrl({ tags: next }));
  };

  const handleSort = (sortBy: string, sortOrder: string) => {
    router.push(buildUrl({ sortBy, sortOrder }));
  };

  const currentSortIndex = SORT_OPTIONS.findIndex(
    (o) => o.sortBy === currentSortBy && o.sortOrder === currentSortOrder,
  );

  const hasActiveFilters = currentTags.length > 0 || currentSortIndex >= 0;

  return (
    <div className="space-y-4">
      {/* Search bar */}
      <div className="flex items-center gap-3 w-full px-4 py-3 rounded-md border border-charcoal-blue-200 bg-white dark:bg-charcoal-blue-900 dark:border-charcoal-blue-800 transition-[border-color,box-shadow] duration-fast focus-within:ring-2 focus-within:ring-brand-500/20 focus-within:border-brand-500 dark:focus-within:border-brand-400">
        <Search
          className="size-[18px] text-muted-foreground shrink-0"
          aria-hidden="true"
        />
        <input
          type="text"
          placeholder="Search by name, description, or tag..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          className="flex-1 bg-transparent text-charcoal-blue-900 dark:text-charcoal-blue-100 placeholder-charcoal-blue-400 dark:placeholder-charcoal-blue-500 outline-none text-base min-w-0"
        />
        {search && (
          <button
            type="button"
            onClick={() => setSearch("")}
            className="text-charcoal-blue-400 hover:text-charcoal-blue-600 transition-colors shrink-0"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        )}
      </div>

      {/* Tags row */}
      <div className="flex flex-wrap gap-2">
        {TAG_SUGGESTIONS.map((tag) => {
          const active = currentTags.includes(tag);
          return (
            <button
              key={tag}
              type="button"
              onClick={() => toggleTag(tag)}
              className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-[3px] text-sm font-medium transition-colors border ${
                active
                  ? "bg-foreground text-background border-foreground"
                  : "bg-card text-muted-foreground border-border hover:border-input hover:text-foreground"
              }`}
            >
              {tag
                .replace("-", " ")
                .toLowerCase()
                .replace(/\b\w/g, (c) => c.toUpperCase())}
              {active && (
                <X className="size-3.5 ml-0.5 opacity-80" aria-hidden="true" />
              )}
            </button>
          );
        })}
      </div>

      {/* Sort row */}
      <div className="flex flex-wrap items-center gap-1.5">
        <span className="text-xs text-charcoal-blue-400 dark:text-charcoal-blue-500 font-medium mr-1">
          Sort:
        </span>
        {SORT_OPTIONS.map((opt, i) => (
          <button
            key={opt.label}
            type="button"
            onClick={() => handleSort(opt.sortBy, opt.sortOrder)}
            className={`px-3 py-1.5 rounded-lg text-xs font-medium transition-colors ${
              currentSortIndex === i
                ? "bg-charcoal-blue-900 text-white dark:bg-charcoal-blue-100 dark:text-charcoal-blue-900"
                : "bg-charcoal-blue-100 text-charcoal-blue-500 hover:bg-charcoal-blue-200 hover:text-charcoal-blue-700 dark:bg-charcoal-blue-900 dark:text-charcoal-blue-400 dark:hover:bg-charcoal-blue-700"
            }`}
          >
            {opt.label}
          </button>
        ))}
      </div>

      {/* Active filter summary */}
      {hasActiveFilters && (
        <div className="flex items-center justify-between">
          <p className="text-xs text-charcoal-blue-400 dark:text-charcoal-blue-500">
            {currentTags.length > 0 &&
              `${currentTags.length} tag${currentTags.length > 1 ? "s" : ""} selected`}
            {currentTags.length > 0 && currentSortIndex >= 0 && " · "}
            {currentSortIndex >= 0 &&
              `Sorted by ${SORT_OPTIONS[currentSortIndex].label}`}
          </p>
          <button
            type="button"
            onClick={() =>
              router.push(
                search
                  ? `/recipes?search=${encodeURIComponent(search)}`
                  : "/recipes",
              )
            }
            className="text-xs text-brand-500 hover:text-brand-600 font-medium transition-colors"
          >
            Clear filters
          </button>
        </div>
      )}
    </div>
  );
}
