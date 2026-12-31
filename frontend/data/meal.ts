"use server";

import { serverApi } from "@/lib/api.server";
import { logger } from "@/lib/logger";
import type { components } from "@/types/api.generated";

const mealLogger = logger.createModuleLogger("meal-data");

/**
 * The diary as GET /api/Meals sends it and a day of GET /api/Meals/range,
 * from the generated OpenAPI document; nothing here declares its own shape.
 */
type Schemas = components["schemas"];
export type MealEntry = Schemas["FoodDiaryEntryDto"];
export type FoodDiaryResult = Schemas["FoodDiaryResult"];
export type DailyNutritionSummary = Schemas["DailyNutritionSummaryDto"];
export type DailyNutritionRange = Schemas["DailyNutritionRangeResult"];

/**
 * Get today's meals from the backend API
 */
export async function getTodayMeal(): Promise<MealEntry[]> {
  try {
    const today = new Date().toISOString().split("T")[0];
    const result = await serverApi<FoodDiaryResult>(`/api/Meals?date=${today}`);
    return result.entries || [];
  } catch (error) {
    mealLogger.error("Failed to get today's meals", { error });
    return [];
  }
}

/**
 * Get daily totals
 */
export async function getDailyTotals(
  date?: string,
): Promise<FoodDiaryResult["totals"] | null> {
  try {
    const queryDate = date || new Date().toISOString().split("T")[0];
    const result = await serverApi<FoodDiaryResult>(
      `/api/Meals?date=${queryDate}`,
    );
    return result.totals;
  } catch (error) {
    mealLogger.error("Failed to get daily totals", {
      error,
      date: date || "today",
    });
    return null;
  }
}
