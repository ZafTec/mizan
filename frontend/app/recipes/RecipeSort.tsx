"use client";

import { useEffect, useRef, useState } from "react";
import { Select, type SelectOption } from "@/components/ui/select";

/**
 * The recipe list's sort. Picking an order applies it at once, so the one
 * choice everyone makes needs no Apply; the rest of the form travels with it.
 */
export default function RecipeSort({
  defaultValue,
  options,
}: {
  defaultValue: string;
  options: readonly SelectOption[];
}) {
  const [value, setValue] = useState(defaultValue);
  const submitted = useRef(defaultValue);
  const field = useRef<HTMLDivElement>(null);

  useEffect(() => {
    // Wait for the hidden input to carry the new value before submitting.
    if (value === submitted.current) return;
    submitted.current = value;
    field.current?.closest("form")?.requestSubmit();
  }, [value]);

  return (
    <div
      ref={field}
      className="flex w-full items-center gap-2 text-sm sm:w-72 md:shrink-0"
    >
      <label htmlFor="recipe-sort" className="shrink-0 text-muted-foreground">
        Sort by
      </label>
      <Select
        className="min-w-0 flex-1"
        id="recipe-sort"
        name="sort"
        value={value}
        onChange={setValue}
        options={options}
      />
    </div>
  );
}
