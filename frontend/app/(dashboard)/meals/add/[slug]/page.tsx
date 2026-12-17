import { redirect } from "next/navigation";
export default async function LogRecipePage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  redirect(`/recipes/${encodeURIComponent(slug)}`);
}
