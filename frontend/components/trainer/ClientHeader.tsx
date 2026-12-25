"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import Link from "next/link";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { MessageSquare } from "lucide-react";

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
      <div className="animate-pulse">
        <div className="h-8 bg-border rounded w-1/4 mb-4"></div>
        <div className="h-12 bg-border rounded w-1/3"></div>
      </div>
    );
  }

  if (!relationship) {
    return (
      <div>
        <Link
          href="/trainer"
          className="inline-flex items-center text-muted-foreground hover:text-foreground mb-4"
        >
          Back to Dashboard
        </Link>
        <div className="bg-warning-wash border border-warning/40 rounded-lg p-4">
          <p className="text-warning">
            Client not found or no active relationship
          </p>
        </div>
      </div>
    );
  }

  return (
    <div>
      <Link
        href="/trainer"
        className="inline-flex items-center text-muted-foreground hover:text-foreground mb-4"
      >
        Back to Dashboard
      </Link>

      <div className="flex items-start justify-between">
        <div>
          <h1 className="text-3xl font-bold mb-2">
            {relationship.clientName ||
              relationship.clientEmail ||
              "Unknown Client"}
          </h1>
          {relationship.clientEmail && (
            <p className="text-muted-foreground mb-4">
              {relationship.clientEmail}
            </p>
          )}

          <div className="flex flex-wrap gap-2">
            <Badge
              variant={
                relationship.status === "active" ? "default" : "secondary"
              }
            >
              {relationship.status}
            </Badge>

            {relationship.canViewNutrition && (
              <Badge variant="outline">Can View Nutrition</Badge>
            )}
            {relationship.canViewWorkouts && (
              <Badge variant="outline">Can View Workouts</Badge>
            )}
            {relationship.canViewMeasurements && (
              <Badge variant="outline">Can View Measurements</Badge>
            )}
            {relationship.canPlanMeals && (
              <Badge variant="outline">Can Plan Meals</Badge>
            )}
          </div>
        </div>

        <div className="flex flex-wrap gap-2">
          <Link
            href={`/trainer/clients/${clientSlug}/plan`}
            className="btn-secondary"
          >
            Draft a plan
          </Link>
          {relationship.canMessage && (
            <Link href={`/messaging?with=${clientSlug}`}>
              <Button>
                <MessageSquare className="w-4 h-4 mr-2" />
                Message Client
              </Button>
            </Link>
          )}
        </div>
      </div>
    </div>
  );
}
