"use client";

import { ChevronRight } from "lucide-react";
import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import Link from "next/link";
import { appToast } from "@/lib/toast";
import type {
  TrainerClientDto,
  TrainerClientPagedResultDto,
} from "@/types/api-contracts";
import { getPagedItems } from "@/types/api-contracts";
import { ListSkeleton } from "@/components/ui/skeletons";
import { Initial } from "@/components/ui/initial";
import { slugOf } from "@/lib/slug";
import { EmptyState } from "@/components/ui/states";

export function ClientList() {
  const [clients, setClients] = useState<TrainerClientDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [filter, setFilter] = useState<"all" | "active" | "paused">("all");

  useEffect(() => {
    async function fetchClients() {
      try {
        const data = await clientApi<TrainerClientPagedResultDto>(
          "/api/Trainers/clients",
        );
        setClients(getPagedItems(data));
      } catch (error) {
        console.error("Failed to fetch clients:", error);
        appToast.error(error, "Failed to load clients");
      } finally {
        setLoading(false);
      }
    }

    fetchClients();
  }, []);

  const filteredClients = clients.filter((client) => {
    if (filter === "all") return true;
    if (filter === "active") return client.status === "active";
    if (filter === "paused") return client.status === "paused";
    return true;
  });

  if (loading) {
    return <ListSkeleton header={false} count={3} />;
  }

  return (
    <div>
      <div role="group" aria-label="Show" className="flex gap-4">
        {(["all", "active", "paused"] as const).map((f) => (
          <button
            key={f}
            type="button"
            onClick={() => setFilter(f)}
            aria-pressed={filter === f}
            className={`min-h-11 min-w-11 text-left text-sm capitalize transition-colors ${filter === f ? "font-semibold text-foreground" : "text-muted-foreground hover:text-foreground"}`}
          >
            {f}
          </button>
        ))}
      </div>

      {filteredClients.length === 0 ? (
        <EmptyState>
          {clients.length === 0
            ? "Nobody is your client yet."
            : "No client matches this filter."}
        </EmptyState>
      ) : (
        <ul className="border-t border-border">
          {filteredClients.map((client) => {
            const name = client.clientName || client.clientEmail || "Client";
            const shared = [
              client.canViewNutrition && "nutrition",
              client.canViewWorkouts && "workouts",
            ].filter((part) => part !== false && part !== undefined);
            return (
              <li key={client.relationshipId || client.clientId}>
                <Link
                  href={`/trainer/clients/${slugOf({ id: client.clientId, slug: client.clientSlug })}`}
                  className="ledger-row hover:bg-muted"
                >
                  <Initial name={name} />
                  <span className="min-w-0 flex-1">
                    <span className="block break-words">{name}</span>
                    <span className="block text-xs text-muted-foreground">
                      {client.startedAt &&
                        `Since ${new Date(client.startedAt).toLocaleDateString()}. `}
                      {shared.length > 0 && `Shares ${shared.join(" and ")}.`}
                    </span>
                  </span>
                  <ChevronRight
                    size={16}
                    className="shrink-0 text-muted-foreground"
                    aria-hidden="true"
                  />
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
