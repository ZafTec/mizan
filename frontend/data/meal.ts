"use server";

import { serverApi } from "@/lib/api.server";
import { logger } from "@/lib/logger";
import type { components } from "@/types/api.generated";

const mealLogger = logger.createModuleLogger("meal-data");

/**
 * Records from the generated OpenAPI document; nothing here declares its own shape.
 */
type Schemas = components["schemas"];
export type MealEntry = Schemas["FoodDiaryEntryDto"];
export type DailyNutritionSummary = Schemas["DailyNutritionSummaryDto"];
export type DailyNutritionRange = Schemas["DailyNutritionRangeResult"];
export type DailyHabits = Schemas["DailyHabitsDto"];

/** Today's check-in, or null when Mizan does not answer. */
export async function getDailyHabits(): Promise<DailyHabits | null> {
  try {
    return await serverApi<DailyHabits>("/api/Nutrition/habits");
  } catch (error) {
    mealLogger.error("Failed to get today's habits", { error });
    return null;
  }
}
