"use server";

import { serverApi } from "@/lib/api.server";
import type { components } from "@/types/api.generated";
import { logger } from "@/lib/logger";

const recipeLogger = logger.createModuleLogger("recipe-data");

// Base generated types
export type RecipeIngredient = components["schemas"]["RecipeIngredientDto"];

// Extended nutrition type with fiber support
export interface RecipeNutrition {
  caloriesPerServing?: number | null;
  proteinGrams?: number | null;
  carbsGrams?: number | null;
  fatGrams?: number | null;
  fiberGrams?: number | null;
  proteinCalorieRatio?: number | null;
}

// Extended recipe types with fiber in nutrition
export interface Recipe extends Omit<
  components["schemas"]["RecipeDetailDto"],
  "nutrition"
> {
  nutrition?: RecipeNutrition;
}

export interface RecipeDto extends Omit<
  components["schemas"]["RecipeDto"],
  "nutrition"
> {
  nutrition?: RecipeNutrition;
}

/**
 * Get all recipes with optional filters
 */
export async function getAllRecipes(
  searchTerm?: string,
  page: number = 1,
  limit: number = 20,
  favoritesOnly: boolean = false,
  sortBy?: string,
  sortOrder?: string,
  tags?: string[],
  minProteinCalorieRatio?: number,
): Promise<{ recipes: RecipeDto[]; totalCount: number; totalPages: number }> {
  try {
    const params = new URLSearchParams();
    if (searchTerm) params.append("SearchTerm", searchTerm);
    if (favoritesOnly) params.append("FavoritesOnly", "true");
    params.append("IncludePublic", "true");
    params.append("Page", page.toString());
    params.append("PageSize", limit.toString());
    if (sortBy) params.append("SortBy", sortBy);
    if (sortOrder) params.append("SortOrder", sortOrder);
    if (tags) tags.forEach((t) => params.append("Tags", t));
    if (minProteinCalorieRatio && minProteinCalorieRatio > 0)
      params.append("MinProteinCalorieRatio", String(minProteinCalorieRatio));

    const result = await serverApi<{
      items: RecipeDto[];
      totalCount: number;
      page: number;
      pageSize: number;
      totalPages: number;
    }>(`/api/Recipes?${params.toString()}`, { requireAuth: favoritesOnly });

    return {
      recipes: result.items || [],
      totalCount: result.totalCount || 0,
      totalPages: result.totalPages || 0,
    };
  } catch (error) {
    recipeLogger.error("Failed to get all recipes", {
      error,
      searchTerm,
      page,
      limit,
      favoritesOnly,
    });
    return { recipes: [], totalCount: 0, totalPages: 0 };
  }
}

/**
 * Get a recipe by its id or slug from the backend API.
 * Public recipes can be viewed without authentication.
 */
export async function getRecipeById(recipeId: string): Promise<Recipe | null> {
  try {
    const result = await serverApi<Recipe>(
      `/api/Recipes/${encodeURIComponent(recipeId)}`,
      {
        requireAuth: false,
      },
    );
    return result;
  } catch (error) {
    recipeLogger.error("Failed to get recipe by ID", { error, recipeId });
    return null;
  }
}
