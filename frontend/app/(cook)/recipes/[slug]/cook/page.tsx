import { notFound, redirect } from "next/navigation";
import CookingView from "@/components/Recipes/cook/CookingView";
import { getRecipeById } from "@/data/recipe";
import { redirectToSlug, slugOf } from "@/lib/slug";

type Props = { params: Promise<{ slug: string }> };

export async function generateMetadata({ params }: Props) {
  const recipe = await getRecipeById((await params).slug);
  return { title: `${recipe ? `Cook ${recipe.title}` : "Recipe"} · Mizan` };
}

/**
 * The recipe one step at a time, for a phone beside the stove (#362). It is in a
 * route group of its own, so it has neither the app's frame nor the public one:
 * nothing but the step is on screen. Whoever can read the recipe can cook from it.
 */
export default async function CookPage({ params }: Props) {
  const { slug } = await params;
  const recipe = await getRecipeById(slug);
  if (!recipe) notFound();
  redirectToSlug(slug, recipe, (s) => `/recipes/${s}/cook`);
  if (recipe.steps.length === 0) redirect(`/recipes/${slugOf(recipe)}`);
  return <CookingView recipe={recipe} />;
}
