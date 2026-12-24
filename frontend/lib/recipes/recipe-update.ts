import type { Recipe } from "@/data/recipe";

/**
 * The body of PUT /api/Recipes/{id}, which replaces the recipe. An editor of one
 * part sends the rest as it stands; sources left out stay as they are.
 */
export function recipeUpdateBody(
  recipe: Recipe,
  changes: {
    servings?: number;
    ingredients?: {
      foodId?: string | null;
      ingredientText: string;
      amount: number | null;
      unit?: string | null;
    }[];
    sources?: { url: string; label: string | null }[];
  },
) {
  return {
    id: recipe.id,
    title: recipe.title,
    description: recipe.description,
    instructions: recipe.instructions,
    servings: recipe.servings,
    prepTimeMinutes: recipe.prepTimeMinutes,
    cookTimeMinutes: recipe.cookTimeMinutes,
    imageUrl: recipe.imageUrl,
    isPublic: recipe.isPublic,
    ingredients: (recipe.ingredients ?? []).map((ingredient) => ({
      foodId: ingredient.foodId,
      ingredientText: ingredient.ingredientText || ingredient.foodName,
      amount: ingredient.amount,
      unit: ingredient.unit,
    })),
    ...changes,
  };
}
