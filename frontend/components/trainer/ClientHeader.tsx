import Link from "next/link";
import type { components } from "@/types/api.generated";

/** Who the client is, what they share, and what their coach can do from here. */
export function ClientHeader({
  client,
}: {
  client: components["schemas"]["TrainerClientDto"];
}) {
  const shared = [
    client.canViewNutrition && "nutrition",
    client.canViewWorkouts && "workouts",
  ].filter((part) => part !== false);

  return (
    <div>
      <Link href="/trainer" className="text-link mb-1">
        Back to your clients
      </Link>
      <header className="log-page-header">
        <div className="min-w-0">
          <h1 className="break-words">
            {client.clientName || client.clientEmail || "Client"}
          </h1>
          <p className="mt-1.5 text-muted-foreground">
            {client.clientName && client.clientEmail && (
              <span className="block break-all">{client.clientEmail}</span>
            )}
            {shared.length > 0
              ? `Shares ${shared.join(" and ")} with you.`
              : "Shares no records with you."}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {client.canPlanMeals && (
            <Link
              href={`/trainer/clients/${client.clientSlug}/plan`}
              className="btn-secondary"
            >
              Draft a plan
            </Link>
          )}
          {client.canMessage && (
            <Link
              href={`/messaging?with=${client.clientSlug}`}
              className="btn-secondary"
            >
              Message
            </Link>
          )}
        </div>
      </header>
    </div>
  );
}
