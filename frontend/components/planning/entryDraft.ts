import type { PlanEntry, PlanEntryRequest } from "@/lib/api/mealPlans";

export type EntryDraft = {
  dayIndex: number;
  slot: string;
  kind: "Recipe" | "Food" | "Text" | "Note";
  item: { id: string; name: string } | null;
  amount: string;
  text: string;
  notes: string;
  prepSessionId: string;
};

/** A meal in words, or a note that is not food: both are a line of text. */
export const isWords = (kind: EntryDraft["kind"]) =>
  kind === "Text" || kind === "Note";

export function draftFrom(entry: PlanEntry): EntryDraft {
  return {
    dayIndex: entry.dayIndex,
    slot: entry.slot,
    kind: entry.kind as EntryDraft["kind"],
    item:
      entry.kind === "Recipe" && entry.recipeId
        ? { id: entry.recipeId, name: entry.recipeTitle ?? "Recipe" }
        : entry.kind === "Food" && entry.foodId
          ? { id: entry.foodId, name: entry.foodName ?? "Food" }
          : null,
    amount: String(entry.servings ?? entry.grams ?? ""),
    text: entry.text ?? "",
    notes: entry.notes ?? "",
    prepSessionId: entry.prepSessionId ?? "",
  };
}

export function toRequest(
  draft: EntryDraft,
  sortOrder: number,
): PlanEntryRequest | string {
  const amount = Number(draft.amount);
  if (isWords(draft.kind)) {
    if (!draft.text.trim())
      return draft.kind === "Note"
        ? "Write the note."
        : "Write what the meal is.";
  } else {
    if (!draft.item) return "Pick a food or a recipe.";
    if (!(amount > 0))
      return draft.kind === "Food"
        ? "Grams must be above zero."
        : "Servings must be above zero.";
  }
  return {
    dayIndex: draft.dayIndex,
    slot: draft.slot,
    kind: draft.kind,
    recipeId: draft.kind === "Recipe" ? draft.item!.id : null,
    servings: draft.kind === "Recipe" ? amount : null,
    foodId: draft.kind === "Food" ? draft.item!.id : null,
    grams: draft.kind === "Food" ? amount : null,
    text: isWords(draft.kind) ? draft.text.trim() : null,
    notes: draft.notes.trim() || null,
    sortOrder,
    prepSessionId: draft.prepSessionId || null,
  };
}
