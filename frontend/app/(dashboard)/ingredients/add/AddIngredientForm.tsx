"use client";

import { ArrowLeft } from "lucide-react";
import { addIngredient } from "@/data/ingredient";
import { EMPTY_FORM_STATE } from "@/helper/FormErrorHandler";
import { FoodNutrition } from "@/components/foods/FoodNutrition";
import Loading from "@/components/Loading";
import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { Field } from "@/components/ui/field";

export default function AddIngredientForm() {
  const router = useRouter();
  const [isPending, setIsPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);

  const handleSubmit = async (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    setIsPending(true);
    setError(null);
    setSuccess(false);

    const result = await addIngredient(
      EMPTY_FORM_STATE,
      new FormData(e.currentTarget),
    );
    setIsPending(false);
    if (result.status === "success") {
      setSuccess(true);
      setTimeout(() => {
        router.refresh();
        router.push("/ingredients");
      }, 1500);
    } else {
      setError(result.message ?? "The food was not saved");
    }
  };

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div className="flex items-center gap-4">
        <Link
          href="/ingredients"
          aria-label="Back to ingredients"
          className="flex size-11 items-center justify-center rounded-md border border-border bg-card text-muted-foreground transition-colors hover:bg-hair hover:text-foreground"
        >
          <ArrowLeft className="size-5" aria-hidden="true" />
        </Link>
        <div>
          <h1 className="text-3xl font-semibold tracking-tight text-foreground sm:text-4xl">
            Add Ingredient
          </h1>
          <p className="text-muted-foreground">
            Add a new ingredient to the database
          </p>
        </div>
      </div>

      <form onSubmit={handleSubmit} className="space-y-6">
        <div className="card p-6 space-y-5">
          <h2 className="flex items-center gap-2 font-semibold text-foreground">
            Basic Information
          </h2>
          <Field label="Ingredient Name">
            <input
              type="text"
              id="name"
              name="name"
              className="input"
              placeholder="e.g., Chicken Breast, Brown Rice"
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
                placeholder="e.g., Organic Valley"
              />
            </Field>
            <Field label="Barcode (optional)">
              <input
                type="text"
                id="barcode"
                name="barcode"
                className="input"
                placeholder="e.g., 123456789"
              />
            </Field>
          </div>
        </div>

        <div className="card p-6 space-y-5">
          <h2 className="flex items-center gap-2 font-semibold text-foreground">
            Nutritional Information
          </h2>

          <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
            <FoodNutrition />
            <Field label="Serving Size (g)">
              <input
                type="number"
                inputMode="decimal"
                id="servingSize"
                name="servingSize"
                min={0}
                step="any"
                defaultValue={100}
                className="input"
              />
            </Field>
          </div>
        </div>

        {success ? (
          <div className="flex items-center gap-2 rounded-md bg-teal-soft p-4 text-teal">
            <span>Ingredient added successfully! Redirecting...</span>
          </div>
        ) : null}

        {error ? (
          <div className="flex items-center gap-2 rounded-md bg-danger-wash p-4 text-destructive">
            <span>{error}</span>
          </div>
        ) : null}

        <button
          type="submit"
          disabled={isPending}
          className="btn-primary w-full"
        >
          {isPending ? (
            <>
              <Loading size="sm" />
              Adding Ingredient...
            </>
          ) : (
            <>Add Ingredient</>
          )}
        </button>
      </form>
    </div>
  );
}
