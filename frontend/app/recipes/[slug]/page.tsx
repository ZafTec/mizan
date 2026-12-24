import Image from "next/image";
import Link from "next/link";
import DirectionalTransition, {
  NAV_BACK,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import { notFound } from "next/navigation";
import { getRecipeById } from "@/data/recipe";
import { getUserOptionalServer } from "@/helper/session";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import RecipeIngredients from "@/components/log/RecipeIngredients";
import RecipeSources from "@/components/Recipes/RecipeSources";
import { redirectToSlug } from "@/lib/slug";
import RecipeActions from "./RecipeActions";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const recipe = await getRecipeById((await params).slug);
  return { title: `${recipe?.title || "Recipe not found"} · Mizan` };
}

/** A recipe's date as the API stores it, in UTC: "Sep 1, 2026". */
function recipeDate(iso: string): string {
  if (Number.isNaN(Date.parse(iso))) return "";
  return new Intl.DateTimeFormat("en-US", {
    month: "short",
    day: "numeric",
    year: "numeric",
    timeZone: "UTC",
  }).format(new Date(iso));
}

/** Changed after it was added; a save in the same minute is the add itself. */
function edited(recipe: { createdAt: string; updatedAt: string }): boolean {
  return Date.parse(recipe.updatedAt) - Date.parse(recipe.createdAt) > 60_000;
}

export default async function RecipePage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const [user, recipe] = await Promise.all([
    getUserOptionalServer(),
    getRecipeById(slug),
  ]);
  if (!recipe) notFound();
  redirectToSlug(slug, recipe, (s) => `/recipes/${s}`);
  const macros = [
    {
      name: "Calories",
      value: recipe.nutrition?.caloriesPerServing,
      unit: "kcal",
    },
    { name: "Protein", value: recipe.nutrition?.proteinGrams, unit: "g" },
    { name: "Carbs", value: recipe.nutrition?.carbsGrams, unit: "g" },
    { name: "Fat", value: recipe.nutrition?.fatGrams, unit: "g" },
  ];
  return (
    <DirectionalTransition>
      <div className="log-page max-w-4xl!">
        <Link
          href="/recipes"
          transitionTypes={NAV_BACK}
          className="text-link mb-6"
        >
          Recipes
        </Link>
        <header className="log-page-header">
          <div className="min-w-0">
            <SharedTitle name={`recipe-title-${recipe.id}`}>
              <h1 className="break-words">{recipe.title}</h1>
            </SharedTitle>
            <p className="text-muted-foreground mt-2">
              {recipe.servings} {recipe.servings === 1 ? "serving" : "servings"}
              {recipe.prepTimeMinutes
                ? ` · ${recipe.prepTimeMinutes} min prep`
                : ""}
              {recipe.cookTimeMinutes
                ? ` · ${recipe.cookTimeMinutes} min cook`
                : ""}
            </p>
            {recipeDate(recipe.createdAt) && (
              <p
                className="text-muted-foreground mt-1 text-sm"
                data-testid="recipe-dates"
              >
                Added {recipeDate(recipe.createdAt)}
                {edited(recipe) && ` · Edited ${recipeDate(recipe.updatedAt)}`}
              </p>
            )}
          </div>
          {/* The page's actions sit with its title; the rest wait at the end. */}
          <div className="flex shrink-0 flex-wrap gap-3 max-sm:w-full">
            {user ? (
              <>
                <LogEntryButton
                  kind="meal"
                  recipe={recipe}
                  className="btn-primary max-sm:flex! max-sm:flex-1"
                >
                  Log this recipe
                </LogEntryButton>
                {recipe.isOwner && (
                  <a
                    href="#ingredients"
                    className="btn-secondary max-sm:flex-1"
                  >
                    Edit
                  </a>
                )}
              </>
            ) : (
              <Link
                href="/login"
                className="btn-primary max-sm:flex! max-sm:flex-1"
              >
                Sign in to log this recipe
              </Link>
            )}
          </div>
        </header>
        {recipe.description && (
          <p className="text-muted-foreground leading-relaxed mb-6 max-w-prose">
            {recipe.description}
          </p>
        )}
        <RecipeSources recipe={recipe} />
        {recipe.imageUrl && (
          <div className="relative w-full h-64 sm:h-80 mb-8">
            <Image
              src={recipe.imageUrl}
              alt={recipe.title}
              fill
              sizes="(max-width: 768px) 100vw, 896px"
              className="object-cover rounded-md"
            />
          </div>
        )}
        <p className="text-sm text-muted-foreground mb-3">
          Nutrition per serving
        </p>
        <div className="nutrition-strip">
          {macros.map((macro) => (
            <div key={macro.name}>
              <p className="text-sm text-muted-foreground">{macro.name}</p>
              <p className="nutrition-value tabular-nums mb-0!">
                {macro.value != null ? Math.round(macro.value) : "—"}{" "}
                <span className="text-sm font-normal text-muted-foreground">
                  {macro.unit}
                </span>
              </p>
            </div>
          ))}
        </div>
        {recipe.nutrition?.proteinCalorieRatio != null && (
          <p
            className="-mt-5 mb-6 text-sm text-muted-foreground tabular-nums"
            data-testid="recipe-protein-share"
          >
            {Math.round(recipe.nutrition.proteinCalorieRatio)}% of calories from
            protein
          </p>
        )}
        <NutritionNotes recipe={recipe} />
        <RecipeIngredients recipe={recipe} />
        {recipe.instructions && (
          <section className="mt-8">
            <h2 className="mb-4">Instructions</h2>
            <p className="whitespace-pre-line leading-relaxed text-sm text-muted-foreground max-w-prose">
              {recipe.instructions}
            </p>
          </section>
        )}
        {user && (
          <RecipeActions
            recipeId={recipe.id}
            isOwner={recipe.isOwner}
            isFavorited={recipe.isFavorited}
          />
        )}
      </div>
    </DirectionalTransition>
  );
}

// Nutrition is summed from the ingredients. Say which lines it leaves out and
// which lines stop it, so an imported recipe is never shown as more complete
// than it is.
function NutritionNotes({
  recipe,
}: {
  recipe: {
    nutrition?: unknown;
    nutritionSource?: string | null;
    unmeasuredIngredients?: string[];
    unresolvedIngredients?: string[];
  };
}) {
  const unresolved = recipe.unresolvedIngredients ?? [];
  const unmeasured = recipe.unmeasuredIngredients ?? [];
  // Kept from the recipe's import: say so, and what would let it be calculated.
  if (recipe.nutrition && recipe.nutritionSource === "retained")
    return (
      <p
        className="text-sm text-muted-foreground -mt-2 mb-6 max-w-prose"
        role="note"
      >
        Nutrition from the original recipe, not calculated from these
        ingredients.
        {unresolved.length > 0 &&
          ` Link a food and a weight in grams for ${unresolved.join("; ")} to calculate it instead.`}
      </p>
    );
  if (!recipe.nutrition && unresolved.length > 0)
    return (
      <p
        className="text-sm text-muted-foreground -mt-2 mb-6 max-w-prose"
        role="note"
      >
        Nutrition is not available. These ingredients need a linked food and a
        weight in grams: {unresolved.join("; ")}.
      </p>
    );
  if (recipe.nutrition && unmeasured.length > 0)
    return (
      <p
        className="text-sm text-muted-foreground -mt-2 mb-6 max-w-prose"
        role="note"
      >
        Seasonings with no weight are not counted.
      </p>
    );
  return null;
}
