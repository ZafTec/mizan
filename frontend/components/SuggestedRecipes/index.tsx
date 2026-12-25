"use client";

import Link from "next/link";
import type { SuggestedRecipe } from "@/data/suggestion";

interface SuggestedRecipesProps {
  user?: {
    id: string;
    name?: string | null;
    email: string;
  } | null;
  suggestions?: SuggestedRecipe[];
  serverError?: string;
}

export default function SuggestedRecipes({
  user,
  suggestions,
  serverError,
}: SuggestedRecipesProps) {
  if (serverError) {
    return (
      <div className="bg-danger-wash border border-destructive/40 rounded-lg p-4 mb-6">
        <p className="text-destructive">{serverError}</p>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-foreground">Suggestions</h1>
          <p className="text-muted-foreground mt-1">
            Based on your remaining macros
          </p>
        </div>
        {user && (
          <Link href="/suggestions/regenerate" className="btn-secondary">
            Regenerate
          </Link>
        )}
      </div>

      {!suggestions || suggestions.length === 0 ? (
        <div className="card p-8 text-center">
          <h3 className="text-lg font-semibold text-foreground mb-2">
            No suggestions yet
          </h3>
          <p className="text-muted-foreground mb-4">
            Log more meals to get personalized suggestions.
          </p>
          <Link href="/today" className="btn-primary">
            Log a meal
          </Link>
        </div>
      ) : (
        <div className="space-y-4">
          {suggestions.map((recipe) => (
            <article key={recipe.title} className="card p-6">
              <div className="mb-4">
                <h3 className="text-lg font-semibold text-foreground mb-2">
                  {recipe.title}
                </h3>
                <p className="text-muted-foreground text-sm">
                  {recipe.description}
                </p>
                {recipe.reason && (
                  <p className="mt-2 text-sm text-teal">{recipe.reason}</p>
                )}
              </div>
              <div className="flex flex-wrap gap-2">
                <span className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-warning-wash text-warning text-sm font-medium">
                  {recipe.calories} kcal
                </span>
                <span className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-danger-wash text-destructive text-sm font-medium">
                  {recipe.protein}g protein
                </span>
                <span className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-warning-wash text-warning text-sm font-medium">
                  {recipe.carbs}g carbs
                </span>
                <span className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-warning-wash text-warning text-sm font-medium">
                  {recipe.fat}g fat
                </span>
              </div>
              {/* A proposal, not a recipe. There is no id to link to, and
							    inventing one would render a link that 404s. */}
              <Link
                href={`/recipes?search=${encodeURIComponent(recipe.title)}`}
                className="btn-ghost btn-sm mt-4"
              >
                Find a recipe for this
              </Link>
            </article>
          ))}
        </div>
      )}
    </div>
  );
}
