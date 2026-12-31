"use client";

import { useState } from "react";
import Loading from "@/components/Loading";
import { useRouter } from "next/navigation";
import { updateIngredient, type Ingredient } from "@/data/ingredient";
import { EMPTY_FORM_STATE } from "@/helper/FormErrorHandler";
import { FoodNutrition } from "@/components/foods/FoodNutrition";
import { slugOf } from "@/lib/slug";
import { Field } from "@/components/ui/field";

export default function EditIngredientForm({
  ingredient,
}: {
  ingredient: Ingredient;
}) {
  const router = useRouter();
  const [isPending, setIsPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);

  const handleSubmit = async (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    setIsPending(true);
    setError(null);
    setSuccess(false);

    const result = await updateIngredient(
      EMPTY_FORM_STATE,
      new FormData(e.currentTarget),
    );
    setIsPending(false);
    if (result.status === "success") {
      setSuccess(true);
      setTimeout(() => {
        router.refresh();
        router.push(`/ingredients/${slugOf(ingredient)}`);
      }, 1000);
    } else {
      setError(result.message ?? "The food was not saved");
    }
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-6">
      <input type="hidden" name="id" value={ingredient.id} />
      <input type="hidden" name="servingUnit" value={ingredient.servingUnit} />
      <div className="card p-6 space-y-5">
        <h2 className="font-semibold text-foreground flex items-center gap-2">
          Basic Information
        </h2>
        <Field label="Ingredient Name">
          <input
            type="text"
            id="name"
            name="name"
            className="input"
            defaultValue={ingredient.name}
            required
          />
        </Field>
        <div className="grid grid-cols-2 gap-4">
          <Field label="Brand (optional)">
            <input
              type="text"
              id="brand"
              name="brand"
              className="input"
              defaultValue={ingredient.brand || ""}
            />
          </Field>
          <Field label="Barcode (optional)">
            <input
              type="text"
              id="barcode"
              name="barcode"
              className="input"
              defaultValue={ingredient.barcode || ""}
            />
          </Field>
        </div>
      </div>

      <div className="card p-6 space-y-5">
        <h2 className="font-semibold text-foreground flex items-center gap-2">
          Nutritional Information
        </h2>

        <div className="grid grid-cols-2 sm:grid-cols-3 gap-4">
          <FoodNutrition food={ingredient} />
          <Field label={`Serving Size (${ingredient.servingUnit})`}>
            <input
              type="number"
              inputMode="decimal"
              id="servingSize"
              name="servingSize"
              min={0}
              step="any"
              defaultValue={ingredient.servingSize}
              className="input"
            />
          </Field>
        </div>
      </div>

      <div className="card p-6">
        <label className="flex items-center gap-3 cursor-pointer">
          <input
            type="checkbox"
            name="isVerified"
            defaultChecked={ingredient.isVerified}
            className="w-4 h-4 rounded border-input accent-teal"
          />
          <span className="text-sm font-medium text-muted-foreground">
            Mark as verified
          </span>
        </label>
      </div>

      {success && (
        <div className="flex items-center gap-2 p-4 rounded-md bg-teal-soft text-teal">
          <span>Ingredient updated successfully! Redirecting...</span>
        </div>
      )}

      {error && (
        <div className="flex items-center gap-2 p-4 rounded-md bg-danger-wash text-destructive">
          <span>{error}</span>
        </div>
      )}

      <button type="submit" disabled={isPending} className="btn-primary w-full">
        {isPending ? (
          <>
            <Loading size="sm" />
            Updating...
          </>
        ) : (
          <>Update Ingredient</>
        )}
      </button>
    </form>
  );
}
