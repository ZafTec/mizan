"use client";

import { useState } from "react";
import Loading from "@/components/Loading";
import { useRouter } from "next/navigation";
import { updateIngredientData, type Ingredient } from "@/data/ingredient";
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

    const formData = new FormData(e.currentTarget);
    const name = formData.get("name") as string;
    const brand = formData.get("brand") as string;
    const barcode = formData.get("barcode") as string;
    const servingSize =
      parseFloat(formData.get("servingSize") as string) || 100;
    const calories = parseInt(formData.get("calories") as string) || 0;
    const protein = parseFloat(formData.get("protein") as string) || 0;
    const carbs = parseFloat(formData.get("carbs") as string) || 0;
    const fat = parseFloat(formData.get("fat") as string) || 0;
    const fiber = parseFloat(formData.get("fiber") as string) || 0;
    const isVerified = (formData.get("isVerified") as string) === "on";

    if (!name || isNaN(calories)) {
      setError("Name and calories are required");
      setIsPending(false);
      return;
    }

    try {
      await updateIngredientData(ingredient.id, {
        name,
        brand,
        barcode,
        servingSize,
        calories,
        protein,
        carbs,
        fat,
        fiber,
        isVerified,
      });

      setSuccess(true);
      setTimeout(() => {
        router.refresh();
        router.push(`/ingredients/${slugOf(ingredient)}`);
      }, 1000);
    } catch (err: any) {
      setError(err.message || "Failed to update ingredient");
    } finally {
      setIsPending(false);
    }
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-6">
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
          <Field label="Calories (kcal)">
            <input
              type="number"
              inputMode="decimal"
              id="calories"
              name="calories"
              min={0}
              defaultValue={ingredient.caloriesPer100g}
              className="input"
            />
          </Field>
          <Field label="Protein (g)">
            <input
              type="number"
              inputMode="decimal"
              id="protein"
              name="protein"
              min={0}
              step="0.1"
              defaultValue={ingredient.proteinPer100g}
              className="input"
            />
          </Field>
          <Field label="Carbs (g)">
            <input
              type="number"
              inputMode="decimal"
              id="carbs"
              name="carbs"
              min={0}
              step="0.1"
              defaultValue={ingredient.carbsPer100g}
              className="input"
            />
          </Field>
          <Field label="Fat (g)">
            <input
              type="number"
              inputMode="decimal"
              id="fat"
              name="fat"
              min={0}
              step="0.1"
              defaultValue={ingredient.fatPer100g}
              className="input"
            />
          </Field>
          <Field label="Fiber (g)">
            <input
              type="number"
              inputMode="decimal"
              id="fiber"
              name="fiber"
              min={0}
              step="0.1"
              defaultValue={ingredient.fiberPer100g ?? 0}
              className="input"
            />
          </Field>
          <Field label="Serving Size (g)">
            <input
              type="number"
              inputMode="decimal"
              id="servingSize"
              name="servingSize"
              min={1}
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
