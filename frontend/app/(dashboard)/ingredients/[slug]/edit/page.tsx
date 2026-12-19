import { ArrowLeft } from "lucide-react";
import { getIngredientById } from "@/data/ingredient";
import { getUserServer } from "@/helper/session";
import Link from "next/link";
import { redirect } from "next/navigation";
import EditIngredientForm from "./EditIngredientForm";
import { redirectToSlug, slugOf } from "@/lib/slug";

export default async function EditIngredientPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const [ingredient, user] = await Promise.all([
    getIngredientById(slug),
    getUserServer(),
  ]);

  if (user.role !== "admin") {
    redirect(
      `/ingredients/${ingredient ? slugOf(ingredient) : encodeURIComponent(slug)}`,
    );
  }

  if (!ingredient) {
    return (
      <div className="min-h-[50vh] flex flex-col items-center justify-center">
        <div className="w-20 h-20 rounded-2xl bg-muted flex items-center justify-center mb-4"></div>
        <h2 className="text-xl font-semibold text-foreground mb-2">
          Ingredient not found
        </h2>
        <p className="text-muted-foreground mb-6">
          The ingredient you&apos;re looking for doesn&apos;t exist.
        </p>
        <Link href="/ingredients" className="btn-primary">
          Back to Ingredients
        </Link>
      </div>
    );
  }

  redirectToSlug(slug, ingredient, (s) => `/ingredients/${s}/edit`);

  return (
    <div className="max-w-3xl mx-auto space-y-6">
      <div className="flex items-center gap-4">
        <Link
          href={`/ingredients/${slugOf(ingredient)}`}
          className="w-10 h-10 rounded-xl bg-muted hover:bg-accent flex items-center justify-center transition-colors"
        >
          <ArrowLeft
            className="size-5 text-muted-foreground"
            aria-hidden="true"
          />
        </Link>
        <div>
          <h1 className="text-3xl font-semibold tracking-tight text-foreground">
            Edit Ingredient
          </h1>
          <p className="text-muted-foreground capitalize">{ingredient.name}</p>
        </div>
      </div>

      <EditIngredientForm ingredient={ingredient} />
    </div>
  );
}
