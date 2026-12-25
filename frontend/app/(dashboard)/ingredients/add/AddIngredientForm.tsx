"use client";

import { ArrowLeft } from "lucide-react";
import { addIngredientData } from "@/data/ingredient";
import Loading from "@/components/Loading";
import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";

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

    if (!name || isNaN(calories)) {
      setError("Name and calories are required");
      setIsPending(false);
      return;
    }

    try {
      await addIngredientData({
        name,
        brand,
        barcode,
        servingSize,
        calories,
        protein,
        carbs,
        fat,
        fiber,
      });

      setSuccess(true);
      setTimeout(() => {
        router.refresh();
        router.push("/ingredients");
      }, 1500);
    } catch (err: any) {
      console.error("Failed to add ingredient:", err);
      setError(err.message || "Failed to add ingredient");
    } finally {
      setIsPending(false);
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
          <div>
            <label htmlFor="name" className="label">
              Ingredient Name
            </label>
            <input
              type="text"
              id="name"
              name="name"
              className="input"
              placeholder="e.g., Chicken Breast, Brown Rice"
              required
            />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label htmlFor="brand" className="label">
                Brand (optional)
              </label>
              <input
                type="text"
                id="brand"
                name="brand"
                className="input"
                placeholder="e.g., Organic Valley"
              />
            </div>
            <div>
              <label htmlFor="barcode" className="label">
                Barcode (optional)
              </label>
              <input
                type="text"
                id="barcode"
                name="barcode"
                className="input"
                placeholder="e.g., 123456789"
              />
            </div>
          </div>
        </div>

        <div className="card p-6 space-y-5">
          <h2 className="flex items-center gap-2 font-semibold text-foreground">
            Nutritional Information
          </h2>

          <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
            <div>
              <label htmlFor="calories" className="label">
                Calories (kcal)
              </label>
              <input
                type="number"
                id="calories"
                name="calories"
                min={0}
                defaultValue={0}
                className="input"
              />
            </div>
            <div>
              <label htmlFor="protein" className="label">
                Protein (g)
              </label>
              <input
                type="number"
                id="protein"
                name="protein"
                min={0}
                step="0.1"
                defaultValue={0}
                className="input"
              />
            </div>
            <div>
              <label htmlFor="carbs" className="label">
                Carbs (g)
              </label>
              <input
                type="number"
                id="carbs"
                name="carbs"
                min={0}
                step="0.1"
                defaultValue={0}
                className="input"
              />
            </div>
            <div>
              <label htmlFor="fat" className="label">
                Fat (g)
              </label>
              <input
                type="number"
                id="fat"
                name="fat"
                min={0}
                step="0.1"
                defaultValue={0}
                className="input"
              />
            </div>
            <div>
              <label htmlFor="fiber" className="label">
                Fiber (g)
              </label>
              <input
                type="number"
                id="fiber"
                name="fiber"
                min={0}
                step="0.1"
                defaultValue={0}
                className="input"
              />
            </div>
            <div>
              <label htmlFor="servingSize" className="label">
                Serving Size (g)
              </label>
              <input
                type="number"
                id="servingSize"
                name="servingSize"
                min={1}
                defaultValue={100}
                className="input"
              />
            </div>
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
