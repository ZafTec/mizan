import { clientApi } from "@/lib/api.client";
import type { components } from "@/types/api.generated";

/**
 * Browser calls for the meal form. Types come from the generated OpenAPI
 * document. The preview writes nothing: the server says what each line and
 * the meal come to, so the form shows numbers and computes none.
 */
type Schemas = components["schemas"];

export type MealPreviewLine = Schemas["MealPreviewLine"];
export type MealPreviewResult = Schemas["MealPreviewResult"];
export type MealPreviewDay = Schemas["MealPreviewDay"];
export type MacroFigures = Schemas["MacroFigures"];

/** What the lines come to and, with a date, what the day holds and what is left before and after them. */
export const previewMeal = (lines: MealPreviewLine[], date?: string) =>
  clientApi<MealPreviewResult>("/api/Meals/preview", {
    method: "POST",
    body: { lines, date } satisfies Schemas["PreviewMealQuery"],
  });

export type MealLogSuggestion = Schemas["MealLogSuggestion"];
export type MealLogSuggestions = Schemas["MealLogSuggestionsResult"];

/**
 * What the person logs most in a meal slot, and what they pair with the foods and recipes already in the meal,
 * from their own log. Every figure is the API's.
 */
export const mealSuggestions = ({
  mealType,
  date,
  foodIds = [],
  recipeIds = [],
  count,
}: {
  mealType: string;
  date?: string;
  foodIds?: string[];
  recipeIds?: string[];
  count?: number;
}) => {
  const params = new URLSearchParams({ mealType });
  if (date) params.set("date", date);
  if (count) params.set("count", String(count));
  foodIds.forEach((id) => params.append("foodIds", id));
  recipeIds.forEach((id) => params.append("recipeIds", id));
  return clientApi<MealLogSuggestions>(`/api/Meals/suggestions?${params}`);
};

export type LogFoodResult = Schemas["LogFoodResult"];

/** Logs a food by the grams typed, or a recipe by servings. The answer names the row, or the recipe's group. */
export const logFood = (
  body: Omit<Schemas["LogFoodCommand"], "servings"> & { servings?: number },
) => clientApi<LogFoodResult>("/api/Nutrition/log", { method: "POST", body });

/** Removes one logged row, or every row of a logged recipe by its group. */
export const deleteLogged = (ref: { id: string; groupId?: string | null }) =>
  ref.groupId
    ? clientApi<unknown>(`/api/Meals/groups/${ref.groupId}`, {
        method: "DELETE",
      })
    : clientApi<unknown>(`/api/Meals/${ref.id}`, { method: "DELETE" });

export type RecipeFitResult = Schemas["RecipeFitResult"];
export type RecipeFitItem = Schemas["RecipeFitItem"];

/**
 * The person's saved recipes, best first, by how well one serving fits what is
 * left of the day's targets. The ranking and every figure are the API's.
 */
export const recipesThatFit = (date: string, count = 3) =>
  clientApi<RecipeFitResult>(
    `/api/Recipes/fit?${new URLSearchParams({ date, count: String(count) })}`,
  );

export type UpdateMealEntryRequest =
  components["schemas"]["UpdateMealEntryRequest"];
export type UpdateMealEntryResult =
  components["schemas"]["UpdateMealEntryResult"];

/** A new portion, meal or day for one logged row. The API scales its nutrition. */
export const updateMealEntry = (id: string, body: UpdateMealEntryRequest) =>
  clientApi<UpdateMealEntryResult>(`/api/Meals/${id}`, {
    method: "PUT",
    body,
    headers: { "Idempotency-Key": crypto.randomUUID() },
  });
