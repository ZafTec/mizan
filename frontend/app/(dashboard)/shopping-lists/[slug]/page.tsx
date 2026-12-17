import { notFound } from "next/navigation";
import { getShoppingListServer } from "@/lib/api/shoppingLists.server";
import ShoppingListView from "@/components/planning/ShoppingListView";
import { redirectToSlug } from "@/lib/slug";

export const dynamic = "force-dynamic";

export default async function ShoppingListPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const list = await getShoppingListServer(slug);
  if (!list) notFound();
  redirectToSlug(slug, list, (s) => `/shopping-lists/${s}`);
  return <ShoppingListView list={list} />;
}
