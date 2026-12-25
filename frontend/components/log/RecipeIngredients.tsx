"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { clientApi } from "@/lib/api.client";
import { appToast, getErrorMessage } from "@/lib/toast";
import { groupBySection } from "@/lib/recipes/ingredient-groups";
import { recipeUpdateBody } from "@/lib/recipes/recipe-update";
import type { Recipe, RecipeIngredient } from "@/data/recipe";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";

const INGREDIENT_ROW =
  "flex justify-between gap-5 border-b border-border py-3.5 text-[14px]";

const nameOf = (line: RecipeIngredient) =>
  line.name || line.foodName || line.ingredientText || "";

/** "500 g", "3 tbsp", and a bare count such as 2 eggs as "2". */
function amountOf(line: RecipeIngredient): string | null {
  if (line.amount == null) return null;
  const unit = line.unit === "piece" ? "" : (line.unit ?? "");
  return `${line.amount.toLocaleString()} ${unit}`.trim();
}

/**
 * The line's words after its amount changed. "1 tbsp olive oil" says the old
 * amount, so the words are written again; a line left alone keeps its own.
 */
function wordsFor(line: RecipeIngredient, amount: number | null): string {
  const written = line.ingredientText || line.foodName || "";
  if (amount === null || amount === line.amount) return written;
  const words = `${amount} ${line.unit ?? ""} ${nameOf(line)}`.replace(
    /\s+/g,
    " ",
  );
  return line.section ? `${line.section}: ${words}` : words;
}

export default function RecipeIngredients({ recipe }: { recipe: Recipe }) {
  const [editing, setEditing] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const router = useRouter();
  const ingredients = recipe.ingredients || [];
  const groups = groupBySection(ingredients);

  // The header's Edit link and /recipes/[slug]/edit land on #ingredients: open the editor there.
  useEffect(() => {
    if (!recipe.isOwner) return;
    const open = () => {
      if (window.location.hash === "#ingredients") setEditing(true);
    };
    open();
    window.addEventListener("hashchange", open);
    return () => window.removeEventListener("hashchange", open);
  }, [recipe.isOwner]);
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setError("");
    try {
      await clientApi(`/api/Recipes/${recipe.id}`, {
        method: "PUT",
        body: recipeUpdateBody(recipe, {
          servings: Number(form.get("servings")),
          ingredients: ingredients.map((ingredient, index) => {
            const typed = form.get(`amount-${index}`);
            // Lines without an amount have no field: the words stay as they are.
            const amount =
              typed === null || typed === "" ? null : Number(typed);
            return {
              foodId: ingredient.foodId,
              ingredientText: wordsFor(ingredient, amount),
              amount,
              unit: ingredient.unit,
            };
          }),
        }),
      });
      setEditing(false);
      router.refresh();
      appToast.success("Recipe quantities updated");
    } catch (cause) {
      setError(
        getErrorMessage(
          cause,
          "Could not update the quantities. Please try again.",
        ),
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <section id="ingredients" className="scroll-mt-6">
      <header className="log-section-header">
        <h2>Ingredients</h2>
        {recipe.isOwner && !editing && (
          <button className="text-link" onClick={() => setEditing(true)}>
            Adjust quantities
          </button>
        )}
      </header>
      {editing ? (
        <form onSubmit={save}>
          <fieldset disabled={busy}>
            <Field
              className="flex items-center justify-between gap-4 py-4 border-b"
              label="Servings per recipe"
            >
              <input
                id="recipe-servings"
                className="input max-w-28 tabular-nums"
                type="number"
                inputMode="decimal"
                name="servings"
                min={1}
                step={1}
                required
                defaultValue={recipe.servings}
              />
            </Field>
            {groups.map((group, order) => (
              <div
                key={group.section ?? ""}
                className={order > 0 ? "mt-7" : undefined}
              >
                {group.section && <PartHeading>{group.section}</PartHeading>}
                {group.lines.map(({ line, index }) =>
                  line.amount == null ? (
                    <IngredientRow key={index} line={line} />
                  ) : (
                    <div
                      key={index}
                      className={`${INGREDIENT_ROW} items-center`}
                    >
                      <label
                        className="min-w-0"
                        htmlFor={`recipe-amount-${index}`}
                      >
                        {nameOf(line)}
                      </label>
                      <div className="flex items-center gap-2">
                        <input
                          id={`recipe-amount-${index}`}
                          className="input w-28! tabular-nums"
                          type="number"
                          inputMode="decimal"
                          min="0.01"
                          step="any"
                          name={`amount-${index}`}
                          defaultValue={line.amount}
                          required
                        />
                        <span className="min-w-6 text-xs text-muted-foreground">
                          {line.unit === "piece" ? "" : line.unit}
                        </span>
                      </div>
                    </div>
                  ),
                )}
              </div>
            ))}
            {error && <ErrorNote className="mt-3">{error}</ErrorNote>}
            <div className="flex gap-3 mt-4">
              <button type="submit" className="btn-primary">
                {busy ? "Saving…" : "Save quantities"}
              </button>
              <button
                type="button"
                className="btn-secondary"
                onClick={() => {
                  setEditing(false);
                  setError("");
                }}
              >
                Cancel
              </button>
            </div>
          </fieldset>
        </form>
      ) : (
        groups.map((group, order) => (
          <div
            key={group.section ?? ""}
            className={order > 0 ? "mt-7" : undefined}
          >
            {group.section && <PartHeading>{group.section}</PartHeading>}
            <ul aria-label={group.section ?? "Main ingredients"}>
              {group.lines.map(({ line, index }) => (
                <li key={index}>
                  <IngredientRow line={line} />
                </li>
              ))}
            </ul>
          </div>
        ))
      )}
    </section>
  );
}

function PartHeading({ children }: { children: string }) {
  return (
    <h3 className="border-b border-border pb-2 text-[13px] font-semibold">
      {children}
    </h3>
  );
}

/** The food and what the recipe calls it on the left; its weight and energy on the right. */
function IngredientRow({ line }: { line: RecipeIngredient }) {
  const amount = amountOf(line);
  return (
    <div className={INGREDIENT_ROW}>
      <span className="min-w-0 break-words">
        {nameOf(line)}
        {line.detail && (
          <span className="block text-[13px] text-muted-foreground">
            {line.detail}
          </span>
        )}
      </span>
      <span className="shrink-0 text-right tabular-nums">
        {amount ?? (
          <span className="text-muted-foreground">{line.note ?? ""}</span>
        )}
        {line.calories != null ? (
          <span className="block text-[13px] text-muted-foreground">
            {line.calories.toLocaleString()} kcal
            {!!line.proteinGrams && ` · ${line.proteinGrams} g protein`}
          </span>
        ) : (
          amount &&
          line.note && (
            <span className="block text-[13px] text-muted-foreground">
              {line.note}
            </span>
          )
        )}
      </span>
    </div>
  );
}
