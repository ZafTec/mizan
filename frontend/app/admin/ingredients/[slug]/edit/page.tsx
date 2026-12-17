import { getIngredientById, updateIngredient } from "@/data/ingredient";
import IngredientForm from "../../IngredientForm";
import AdminPageHeader from "@/components/admin/AdminPageHeader";
import { notFound } from "next/navigation";
import { redirectToSlug } from "@/lib/slug";

export default async function EditIngredientPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const ingredient = await getIngredientById(slug);

  if (!ingredient) {
    notFound();
  }
  redirectToSlug(slug, ingredient, (s) => `/admin/ingredients/${s}/edit`);

  return (
    <>
      <AdminPageHeader
        title="Edit food"
        lead={`Changes apply wherever ${ingredient.name} is used.`}
        back={{ href: "/admin/ingredients", label: "Foods" }}
      />

      <div className="max-w-2xl">
        <IngredientForm
          action={updateIngredient}
          initialData={ingredient}
          submitText="Save food"
        />
      </div>
    </>
  );
}
