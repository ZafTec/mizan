"use client";

import { useEffect, useId, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { clientApi } from "@/lib/api.client";
import { appToast, getErrorMessage } from "@/lib/toast";
import type { FoodResult } from "@/components/logging/logging";
import { newRow, notesFrom, stepsFrom } from "@/lib/recipes/step-rows";
import { slugOf } from "@/lib/slug";
import SourceFields, { sourcesToSend, type SourceDraft } from "./SourceFields";
import StepsEditor, { type MethodDraft } from "./StepsEditor";

/** One ingredient line: a catalogue food with its grams, or a note such as "salt to taste". */
type NewLine =
  | { kind: "food"; foodId: string; name: string; grams: string }
  | { kind: "note"; text: string };
type Line = NewLine & { key: number };

type Search = { term: string; foods: FoodResult[]; failed: boolean };

const NUTRIENTS = [
  { name: "calories", label: "Calories (kcal)" },
  { name: "proteinGrams", label: "Protein (g)" },
  { name: "carbsGrams", label: "Carbs (g)" },
  { name: "fatGrams", label: "Fat (g)" },
] as const;

function optionalNumber(value: FormDataEntryValue | null): number | null {
  if (value === null || String(value).trim() === "") return null;
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
}

/**
 * Writes out a recipe from scratch (#213): title, servings, the
 * ingredients picked from the food list with their grams, and the steps. Mizan sums the
 * nutrition; the recipe's own page shows what it came to.
 */
export default function NewRecipeForm() {
  const id = useId();
  const router = useRouter();
  const [lines, setLines] = useState<Line[]>([]);
  const [nextKey, setNextKey] = useState(1);
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState<Search | null>(null);
  const [note, setNote] = useState("");
  const [method, setMethod] = useState<MethodDraft>(() => ({
    rows: [newRow()],
    notes: "",
  }));
  const [sources, setSources] = useState<SourceDraft[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  const term = query.trim();
  const results = search?.term === term ? search.foods : [];

  useEffect(() => {
    if (term.length < 2) return;
    let active = true;
    const timer = window.setTimeout(async () => {
      const params = new URLSearchParams({ SearchTerm: term, PageSize: "8" });
      try {
        const found = await clientApi<{ items: FoodResult[] }>(
          `/api/Foods/search?${params}`,
        );
        if (active) setSearch({ term, foods: found.items, failed: false });
      } catch {
        if (active) setSearch({ term, foods: [], failed: true });
      }
    }, 250);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [term]);

  function add(line: NewLine) {
    setLines((current) => [...current, { ...line, key: nextKey }]);
    setNextKey((key) => key + 1);
  }

  function addFood(food: FoodResult) {
    add({ kind: "food", foodId: food.id, name: food.name, grams: "" });
    setQuery("");
  }

  function addNote() {
    const text = note.trim();
    if (!text) return;
    add({ kind: "note", text });
    setNote("");
  }

  function setGrams(key: number, grams: string) {
    setLines((current) =>
      current.map((line) =>
        line.key === key && line.kind === "food" ? { ...line, grams } : line,
      ),
    );
  }

  function remove(key: number) {
    setLines((current) => current.filter((line) => line.key !== key));
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    if (lines.length === 0) {
      setError("Add at least one ingredient.");
      return;
    }
    const form = new FormData(event.currentTarget);
    const stated = NUTRIENTS.map((n) => optionalNumber(form.get(n.name)));
    const statesNutrition = stated.some((value) => value !== null);
    if (statesNutrition && stated.some((value) => value === null)) {
      setError(
        "Give calories, protein, carbs and fat per serving, or leave all four empty.",
      );
      return;
    }
    setBusy(true);
    setError("");
    try {
      const created = await clientApi<{
        id: string;
        slug: string;
        title: string;
      }>("/api/Recipes", {
        method: "POST",
        body: {
          title: String(form.get("title") ?? "").trim(),
          servings: Number(form.get("servings")),
          steps: stepsFrom(method.rows),
          notes: notesFrom(method.notes),
          ingredients: lines.map((line) =>
            line.kind === "food"
              ? {
                  foodId: line.foodId,
                  ingredientText: `${line.grams} g ${line.name}`,
                  amount: Number(line.grams),
                  unit: "g",
                }
              : { ingredientText: line.text },
          ),
          sources: sourcesToSend(sources),
          statedNutritionPerServing: statesNutrition
            ? {
                calories: stated[0],
                proteinGrams: stated[1],
                carbsGrams: stated[2],
                fatGrams: stated[3],
              }
            : null,
        },
      });
      appToast.success("Recipe saved");
      router.push(`/recipes/${slugOf(created)}`);
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not save the recipe."));
      setBusy(false);
    }
  }

  return (
    <form onSubmit={save} aria-label="New recipe">
      <fieldset disabled={busy} className="space-y-6">
        <div className="card p-6 space-y-4">
          <div>
            <label htmlFor={`${id}-title`} className="label">
              Title
            </label>
            <input
              id={`${id}-title`}
              name="title"
              className="input"
              required
              maxLength={255}
              placeholder="e.g. Chipotle steak alfredo"
            />
          </div>
          <div>
            <label htmlFor={`${id}-servings`} className="label">
              Servings
            </label>
            <input
              id={`${id}-servings`}
              name="servings"
              className="input max-w-28 tabular-nums"
              type="number"
              min={1}
              step={1}
              required
              defaultValue={1}
            />
          </div>
        </div>

        <section className="card p-6 space-y-4" aria-labelledby={`${id}-ing`}>
          <h2 id={`${id}-ing`} className="font-semibold">
            Ingredients
          </h2>
          <p className="text-sm text-muted-foreground">
            Pick each food and give its grams. Mizan sums the nutrition from
            them. A line like &ldquo;salt to taste&rdquo; is left out of the
            totals.
          </p>
          {lines.length > 0 && (
            <ul className="divide-y divide-border">
              {lines.map((line) => (
                <li
                  key={line.key}
                  className="flex items-center justify-between gap-3 py-3"
                >
                  {line.kind === "food" ? (
                    <>
                      <span className="min-w-0">{line.name}</span>
                      <span className="flex items-center gap-2">
                        <input
                          aria-label={`Grams of ${line.name}`}
                          className="input w-28! tabular-nums"
                          type="number"
                          min="0.01"
                          step="any"
                          required
                          value={line.grams}
                          onChange={(e) => setGrams(line.key, e.target.value)}
                        />
                        <span className="text-xs text-muted-foreground">g</span>
                      </span>
                    </>
                  ) : (
                    <span className="min-w-0">{line.text}</span>
                  )}
                  <button
                    type="button"
                    className="text-link text-sm"
                    onClick={() => remove(line.key)}
                    aria-label={`Remove ${line.kind === "food" ? line.name : line.text}`}
                  >
                    Remove
                  </button>
                </li>
              ))}
            </ul>
          )}
          <div>
            <label htmlFor={`${id}-search`} className="label">
              Add a food
            </label>
            <input
              id={`${id}-search`}
              type="search"
              className="input"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Search foods"
              autoComplete="off"
            />
            {term.length >= 2 && search?.term === term && (
              <ul className="mt-2 divide-y divide-border" aria-label="Foods">
                {results.map((food) => (
                  <li key={food.id}>
                    <button
                      type="button"
                      className="flex w-full items-center justify-between gap-3 py-2 text-left"
                      onClick={() => addFood(food)}
                    >
                      <span>
                        {food.name}
                        {food.brand ? (
                          <span className="text-muted-foreground">
                            {" "}
                            · {food.brand}
                          </span>
                        ) : null}
                      </span>
                      <span className="text-xs text-muted-foreground tabular-nums">
                        {food.caloriesPer100g} kcal / 100 g
                      </span>
                    </button>
                  </li>
                ))}
                {results.length === 0 && (
                  <li className="py-2 text-sm text-muted-foreground">
                    {search.failed
                      ? "Could not search foods. Try again."
                      : "No food matches. Add it under Foods first."}
                  </li>
                )}
              </ul>
            )}
          </div>
          <div className="flex gap-2">
            <label htmlFor={`${id}-note`} className="sr-only">
              A line without a food
            </label>
            <input
              id={`${id}-note`}
              className="input"
              value={note}
              onChange={(e) => setNote(e.target.value)}
              placeholder="A line without a food, e.g. salt to taste"
            />
            <button
              type="button"
              className="btn-secondary whitespace-nowrap"
              onClick={addNote}
            >
              Add line
            </button>
          </div>
        </section>

        <section className="card p-6 space-y-4" aria-labelledby={`${id}-steps`}>
          <h2 id={`${id}-steps`} className="font-semibold">
            Instructions
          </h2>
          <p className="text-sm text-muted-foreground">
            One step to a field. Paste a whole method into one and each line
            becomes a step.
          </p>
          <StepsEditor value={method} onChange={setMethod} />
        </section>

        <section
          className="card p-6 space-y-4"
          aria-labelledby={`${id}-sources`}
        >
          <h2 id={`${id}-sources`} className="font-semibold">
            Source (optional)
          </h2>
          <p className="text-sm text-muted-foreground">
            The video or page the recipe comes from.
          </p>
          <SourceFields sources={sources} onChange={setSources} />
        </section>

        <section
          className="card p-6 space-y-4"
          aria-labelledby={`${id}-stated`}
        >
          <h2 id={`${id}-stated`} className="font-semibold">
            Stated nutrition per serving (optional)
          </h2>
          <p className="text-sm text-muted-foreground">
            Only when the label or the recipe&rsquo;s source gives it. Mizan
            shows it until every ingredient has a food and grams.
          </p>
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {NUTRIENTS.map((nutrient) => (
              <div key={nutrient.name}>
                <label htmlFor={`${id}-${nutrient.name}`} className="label">
                  {nutrient.label}
                </label>
                <input
                  id={`${id}-${nutrient.name}`}
                  name={nutrient.name}
                  className="input tabular-nums"
                  type="number"
                  min={0}
                  step="any"
                />
              </div>
            ))}
          </div>
        </section>

        {error && (
          <p role="alert" className="text-destructive text-sm">
            {error}
          </p>
        )}
        <button type="submit" className="btn-primary">
          {busy ? "Saving…" : "Save recipe"}
        </button>
      </fieldset>
    </form>
  );
}
