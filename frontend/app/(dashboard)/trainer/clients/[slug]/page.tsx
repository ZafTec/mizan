import { notFound } from "next/navigation";
import { ClientNutritionView } from "@/components/trainer/ClientNutritionView";
import { ClientHeader } from "@/components/trainer/ClientHeader";
import ClientAiPanel from "@/components/trainer/ClientAiPanel";
import { getTrainerClientServer } from "@/lib/api/mealPlans.server";
import { redirectToSlug, slugOf } from "@/lib/slug";

/** One client of a coach, named in the address by the client's slug (#284). */
export default async function ClientDetailPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const client = await getTrainerClientServer(slug);
  if (!client) notFound();
  redirectToSlug(
    slug,
    { slug: client.clientSlug },
    (s) => `/trainer/clients/${s}`,
  );
  const id = client.clientId;

  return (
    <div className="log-page">
      <ClientHeader
        clientId={id}
        clientSlug={slugOf({ id, slug: client.clientSlug })}
      />

      <div className="mt-8 space-y-8">
        <ClientNutritionView clientId={id} />
        <ClientAiPanel clientId={id} />
      </div>
    </div>
  );
}
