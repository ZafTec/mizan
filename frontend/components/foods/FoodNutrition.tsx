import { Field } from "@/components/ui/field";
import type { Ingredient } from "@/data/ingredient";

const NUTRIENTS = [
  { name: "calories", label: "Calories (kcal)", of: "caloriesPer100g" },
  { name: "protein", label: "Protein (g)", of: "proteinPer100g" },
  { name: "carbs", label: "Carbs (g)", of: "carbsPer100g" },
  { name: "fat", label: "Fat (g)", of: "fatPer100g" },
  { name: "fiber", label: "Fiber (g)", of: "fiberPer100g", optional: true },
  { name: "sugar", label: "Sugar (g)", of: "sugarPer100g", optional: true },
  { name: "sodium", label: "Sodium (mg)", of: "sodiumPer100g", optional: true },
] as const;

/** What a food holds per 100 g. An optional value left empty is unknown, which is not the same as 0. */
export function FoodNutrition({ food }: { food?: Ingredient }) {
  return NUTRIENTS.map(({ name, label, of, ...rest }) => (
    <Field key={name} label={label}>
      <input
        type="number"
        inputMode="decimal"
        name={name}
        min={0}
        step="any"
        defaultValue={food?.[of] ?? undefined}
        required={!("optional" in rest)}
        className="input"
      />
    </Field>
  ));
}
