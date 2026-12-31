"use server";

import { revalidatePath } from "next/cache";
import { serverApi } from "@/lib/api.server";
import {
  createErrorState,
  createSuccessState,
  FormState,
} from "@/helper/FormErrorHandler";
import { logger } from "@/lib/logger";

const ingredientLogger = logger.createModuleLogger("ingredient-data");

export interface Ingredient {
  id: string;
  /** Names the food in page addresses (#281). */
  slug: string;
  name: string;
  brand?: string;
  barcode?: string;
  servingSize: number;
  servingUnit: string;
  caloriesPer100g: number;
  proteinPer100g: number;
  carbsPer100g: number;
  fatPer100g: number;
  fiberPer100g?: number | null;
  sugarPer100g?: number | null;
  sodiumPer100g?: number | null;
  proteinCalorieRatio: number;
  isVerified: boolean;
}

/**
 * Get all ingredients (foods) from the backend API
 */
export async function getAllIngredient(
  searchTerm?: string,
  sortBy?: string,
  sortOrder?: string,
  page: number = 1,
  limit: number = 20,
  minProteinCalorieRatio?: number,
): Promise<{
  ingredients: Ingredient[];
  totalCount: number;
  totalPages: number;
}> {
  try {
    const params = new URLSearchParams();
    params.set("Page", String(page));
    params.set("PageSize", String(limit));
    if (searchTerm) params.set("SearchTerm", searchTerm);
    if (sortBy) params.set("SortBy", sortBy);
    if (sortOrder) params.set("SortOrder", sortOrder);
    if (minProteinCalorieRatio && minProteinCalorieRatio > 0)
      params.set("MinProteinCalorieRatio", String(minProteinCalorieRatio));

    const result = await serverApi<{
      items: Ingredient[];
      totalCount: number;
      page: number;
      pageSize: number;
      totalPages: number;
    }>(`/api/Foods/search?${params.toString()}`, { requireAuth: false });

    return {
      ingredients: result.items || [],
      totalCount: result.totalCount || 0,
      totalPages: result.totalPages || 0,
    };
  } catch (error) {
    ingredientLogger.error("Failed to get all ingredients", { error });
    return { ingredients: [], totalCount: 0, totalPages: 0 };
  }
}

/**
 * Get an ingredient by its id or slug from the backend API
 */
export async function getIngredientById(
  id: string,
): Promise<Ingredient | null> {
  try {
    const result = await serverApi<Ingredient>(
      `/api/Foods/${encodeURIComponent(id)}`,
      {
        requireAuth: false,
      },
    );
    return result;
  } catch (error) {
    ingredientLogger.error("Failed to get ingredient by ID", {
      error,
      ingredientId: id,
    });
    return null;
  }
}

/** Saves every value a food form holds; a food without an id is new. An empty optional field is unknown, not 0. */
async function saveFood(formData: FormData) {
  const id = formData.get("id");
  const text = (name: string) => String(formData.get(name) ?? "").trim();
  const known = (name: string) => (text(name) ? Number(text(name)) : null);

  await serverApi(id ? `/api/Foods/${id}` : "/api/Foods", {
    method: id ? "PUT" : "POST",
    body: {
      ...(id && { id }),
      name: text("name"),
      brand: text("brand") || null,
      barcode: text("barcode") || null,
      servingSize: known("servingSize") ?? 100,
      servingUnit: text("servingUnit") || "g",
      caloriesPer100g: known("calories") ?? 0,
      proteinPer100g: known("protein") ?? 0,
      carbsPer100g: known("carbs") ?? 0,
      fatPer100g: known("fat") ?? 0,
      fiberPer100g: known("fiber"),
      sugarPer100g: known("sugar"),
      sodiumPer100g: known("sodium"),
      isVerified: formData.has("isVerified"),
    },
  });

  revalidatePath("/admin/ingredients");
  revalidatePath("/ingredients");
  revalidatePath("/ingredients/[slug]", "page");
}

/** Adds a food from a form. */
export async function addIngredient(
  _: FormState,
  formData: FormData,
): Promise<FormState> {
  try {
    await saveFood(formData);
    return createSuccessState("Ingredient added successfully!");
  } catch (error) {
    ingredientLogger.error("Failed to add ingredient", { error });
    return createErrorState("Failed to add ingredient");
  }
}

/** Changes a food from a form, which names it in `id`. */
export async function updateIngredient(
  _: FormState,
  formData: FormData,
): Promise<FormState> {
  try {
    await saveFood(formData);
    return createSuccessState("Ingredient updated successfully!");
  } catch (error) {
    ingredientLogger.error("Failed to update ingredient", { error });
    return createErrorState("Failed to update ingredient");
  }
}

/**
 * Delete an ingredient entry
 */
export async function deleteIngredient(
  id: string,
): Promise<{ success: boolean; message?: string }> {
  try {
    await serverApi(`/api/Foods/${id}`, {
      method: "DELETE",
    }).then(() => {
      revalidatePath("/admin/ingredients");
    });

    return { success: true };
  } catch (error) {
    ingredientLogger.error("Failed to delete ingredient", {
      error,
      ingredientId: id,
    });
    return { success: false, message: "Failed to delete ingredient" };
  }
}
