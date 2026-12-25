import { clientApi } from "@/lib/api.client";
import type { components } from "@/types/api.generated";

/** Browser calls for the hydration log (#88). The API adds the day up; nothing here does. */
type Schemas = components["schemas"];

export type HydrationDay = Schemas["HydrationDayDto"];
export type Drink = Schemas["DrinkDto"];
export type DrinkResult = Schemas["DrinkResult"];

/** The amounts offered with one tap. */
export const GLASS_ML = 250;
export const BOTTLE_ML = 500;
/** The API's limits for one drink and for the day's target, so a form can say them before it is sent. */
export const MAX_DRINK_ML = 5000;
export const MIN_TARGET_ML = 250;
export const MAX_TARGET_ML = 10_000;

export const formatMl = (value: number) => `${value.toLocaleString()} ml`;

/** Whole millilitres from what was typed, or null when it is not a drink's volume. */
export function drinkVolume(typed: string): number | null {
  const volume = Math.round(Number(typed));
  return volume >= 1 && volume <= MAX_DRINK_ML ? volume : null;
}

/** Logs a drink's volume. A retry of the same drink sends the same key, so it is saved once. */
export const logDrink = (
  body: Schemas["LogDrinkCommand"],
  idempotencyKey: string,
) =>
  clientApi<DrinkResult>("/api/Hydration/drinks", {
    method: "POST",
    body,
    headers: { "Idempotency-Key": idempotencyKey },
  });

export const updateDrink = (id: string, body: Schemas["UpdateDrinkRequest"]) =>
  clientApi<DrinkResult>(`/api/Hydration/drinks/${id}`, {
    method: "PUT",
    body,
    headers: { "Idempotency-Key": crypto.randomUUID() },
  });

export const deleteDrink = (id: string) =>
  clientApi<HydrationDay>(`/api/Hydration/drinks/${id}`, { method: "DELETE" });

/** The day's target in ml; null goes back to the default. */
export const setWaterTarget = (targetMl: number | null) =>
  clientApi<HydrationDay>("/api/Hydration/target", {
    method: "PUT",
    body: { targetMl } satisfies Schemas["SetHydrationTargetRequest"],
  });
