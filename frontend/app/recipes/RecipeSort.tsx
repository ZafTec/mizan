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
    <div ref={field} className="w-full text-sm sm:w-64">
      <label htmlFor="recipe-sort" className="mb-1 block">
        Sort by
      </label>
      <Select
        id="recipe-sort"
        name="sort"
        value={value}
        onChange={setValue}
        options={options}
      />
    </div>
  );
}
