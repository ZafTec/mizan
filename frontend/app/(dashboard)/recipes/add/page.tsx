import type { Metadata } from "next";
import NewRecipeForm from "@/components/Recipes/NewRecipeForm";

export const metadata: Metadata = {
  title: "New recipe · Mizan",
};

export default function AddRecipePage() {
  return (
    <div className="log-page">
      <header className="log-page-header block!">
        <h1>New recipe</h1>
        <p className="text-muted-foreground mt-2">
          Write out a recipe and Mizan works out its nutrition.
        </p>
      </header>
      <NewRecipeForm />
    </div>
  );
}
