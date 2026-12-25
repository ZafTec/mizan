"use client";

import Link from "next/link";
import type { SuggestedRecipe } from "@/data/suggestion";
import { EmptyState, ErrorNote } from "@/components/ui/states";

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
    return <ErrorNote>{serverError}</ErrorNote>;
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
        <EmptyState
          level={2}
          className="border-t border-foreground"
          title="No suggestions yet"
          action={
            <Link href="/today" className="btn-primary">
              Log a meal
            </Link>
          }
        >
          Log more meals to get personalized suggestions.
        </EmptyState>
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
              <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm tabular-nums">
                <span className="font-semibold">{recipe.calories} kcal</span>
                <span className="text-protein">{recipe.protein} g protein</span>
                <span className="text-carbs">{recipe.carbs} g carbs</span>
                <span className="text-fat">{recipe.fat} g fat</span>
              </p>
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
