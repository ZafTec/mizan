"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import Link from "next/link";
import { Skeleton } from "@/components/ui/skeleton";
import { ErrorNote } from "@/components/ui/states";

interface ClientRelationship {
  relationshipId: string;
  clientId: string;
  clientName?: string;
  clientEmail?: string;
  status: string;
  canViewNutrition: boolean;
  canViewWorkouts: boolean;
  canViewMeasurements: boolean;
  canMessage: boolean;
  canPlanMeals: boolean;
  startedAt: string;
  endedAt?: string;
}

interface ClientHeaderProps {
  clientId: string;
  /** Names the client in links (#284). */
  clientSlug: string;
}

export function ClientHeader({ clientId, clientSlug }: ClientHeaderProps) {
  const [relationship, setRelationship] = useState<ClientRelationship | null>(
    null,
  );
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    async function fetchClientRelationship() {
      try {
        const clients = await clientApi<ClientRelationship[]>(
          "/api/Trainers/clients",
        );
        const client = Array.isArray(clients)
          ? clients.find((c) => c.clientId === clientId)
          : undefined;
        setRelationship(client || null);
      } catch (error) {
        console.error("Failed to fetch client relationship:", error);
      } finally {
        setLoading(false);
      }
    }

    fetchClientRelationship();
  }, [clientId]);

  if (loading) {
    return (
      <div className="space-y-4" aria-busy>
        <span className="sr-only">Loading…</span>
        <Skeleton className="h-8 w-1/4" />
        <Skeleton className="h-12 w-1/3" />
      </div>
    );
  }

  if (!relationship) {
    return (
      <div>
        <Link href="/trainer" className="text-link mb-4">
          Back to Dashboard
        </Link>
        <ErrorNote>
          This person is not your client, or the coaching ended.
        </ErrorNote>
      </div>
    );
  }

  const shared = [
    relationship.canViewNutrition && "nutrition",
    relationship.canViewWorkouts && "workouts",
    relationship.canViewMeasurements && "measurements",
  ].filter((part) => part !== false);

  return (
    <div>
      <Link href="/trainer" className="text-link mb-1">
        Back to your clients
      </Link>
      <header className="log-page-header mb-0!">
        <div className="min-w-0">
          <h1 className="break-words">
            {relationship.clientName || relationship.clientEmail || "Client"}
          </h1>
          <p className="mt-1.5 text-muted-foreground">
            {relationship.clientName && relationship.clientEmail && (
              <span className="block break-all">
                {relationship.clientEmail}
              </span>
            )}
            {shared.length > 0
              ? `Shares ${shared.join(", ")} with you.`
              : "Shares no records with you yet."}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link
            href={`/trainer/clients/${clientSlug}/plan`}
            className="btn-secondary"
          >
            Draft a plan
          </Link>
          {relationship.canMessage && (
            <Link
              href={`/messaging?with=${clientSlug}`}
              className="btn-primary max-sm:inline-flex!"
            >
              Message
            </Link>
          )}
        </div>
      </header>
    </div>
  );
}
