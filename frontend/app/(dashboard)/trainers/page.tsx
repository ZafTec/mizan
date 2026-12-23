"use client";

import { Search } from "lucide-react";
import { useSession } from "@/lib/auth-client";
import { clientApi } from "@/lib/api.client";
import { useState, useEffect } from "react";
import { appToast } from "@/lib/toast";
import { ListSkeleton } from "@/components/ui/skeletons";
import { useDebounce } from "@/lib/hooks/useDebounce";
import type {
  TrainerPublicDto,
  TrainerPublicPagedResultDto,
} from "@/types/api-contracts";
import { getPagedItems } from "@/types/api-contracts";
import { useProWall } from "@/components/billing/ProWall";
import { isUpgradeRequired } from "@/lib/billing";
import { CoachingHeader } from "./CoachingHeader";
import { CoachAvatar } from "./CoachAvatar";

export default function TrainersPage() {
  const { data: session, isPending } = useSession();
  const [trainers, setTrainers] = useState<TrainerPublicDto[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [searchQuery, setSearchQuery] = useState("");
  const [requestingTrainerId, setRequestingTrainerId] = useState<string | null>(
    null,
  );
  const [requested, setRequested] = useState<Set<string>>(() => new Set());
  const { openWall, wall } = useProWall({
    title: "Coaching is part of Pro",
    message:
      "Work with a coach who sees what you choose to share and messages you in the app.",
  });

  const debouncedQuery = useDebounce(searchQuery, 200);

  useEffect(() => {
    const fetchTrainers = async () => {
      try {
        const data = await clientApi<TrainerPublicPagedResultDto>(
          "/api/Trainers/available",
        );
        setTrainers(getPagedItems(data));
      } catch (error) {
        console.error("Failed to fetch trainers:", error);
      } finally {
        setIsLoading(false);
      }
    };

    if (session?.user) {
      fetchTrainers();
    }
  }, [session]);

  const handleSendRequest = async (trainerId: string) => {
    setRequestingTrainerId(trainerId);
    try {
      await clientApi("/api/Trainers/request", {
        method: "POST",
        body: { trainerId },
      });
      setRequested((previous) => new Set(previous).add(trainerId));
      appToast.success("Request sent", "You will hear when the coach answers.");
    } catch (error) {
      console.error("Failed to send request:", error);
      if (isUpgradeRequired(error)) openWall();
      else appToast.error(error, "Could not send the request");
    } finally {
      setRequestingTrainerId(null);
    }
  };

  const query = debouncedQuery.trim().toLowerCase();
  const filteredTrainers = trainers.filter((trainer) => {
    const specialties = trainer.specialties?.toLowerCase() ?? "";
    return (
      trainer.name?.toLowerCase().includes(query) || specialties.includes(query)
    );
  });

  return (
    <div className="log-page" data-testid="trainers-page">
      {wall}
      <CoachingHeader lead="Coaches on Mizan. A coach sees only what you choose to share." />

      {isPending || (session?.user && isLoading) ? (
        <ListSkeleton header={false} count={4} />
      ) : !session?.user ? (
        <p className="log-empty text-muted-foreground">
          Sign in to find a coach.
        </p>
      ) : (
        <>
          <label className="directory-search">
            <Search size={16} strokeWidth={1.7} aria-hidden="true" />
            <span className="sr-only">Search coaches</span>
            <input
              type="search"
              placeholder="Search by name or specialty"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              data-testid="search-input"
            />
          </label>

          <section aria-labelledby="coaches-title">
            <header className="log-section-header">
              <h2 id="coaches-title">Coaches</h2>
              <span className="tabular-nums text-sm text-muted-foreground">
                {filteredTrainers.length}
              </span>
            </header>
            {filteredTrainers.length === 0 ? (
              <p className="log-empty text-muted-foreground">
                {trainers.length === 0
                  ? "Coaches appear here once they join Mizan as trainers."
                  : "No coach matches that name or specialty."}
              </p>
            ) : (
              <ul>
                {filteredTrainers.map((trainer) => {
                  const name = trainer.name || "Unnamed trainer";
                  const sent = requested.has(trainer.id);
                  return (
                    <li key={trainer.id} className="ledger-row">
                      <CoachAvatar image={trainer.image} name={name} />
                      <div className="min-w-0 flex-1">
                        <h3 className="text-[15px] font-medium">{name}</h3>
                        <p className="mt-0.5 text-[13px] text-muted-foreground">
                          {[
                            trainer.specialties,
                            `${trainer.clientCount || 0} client${trainer.clientCount === 1 ? "" : "s"}`,
                          ]
                            .filter(Boolean)
                            .join(" · ")}
                        </p>
                      </div>
                      <button
                        type="button"
                        onClick={() => handleSendRequest(trainer.id)}
                        disabled={requestingTrainerId !== null || sent}
                        aria-label={`${sent ? "Request sent to" : "Ask to coach:"} ${name}`}
                        className="btn-secondary btn-sm min-h-11 shrink-0"
                      >
                        {requestingTrainerId === trainer.id
                          ? "Sending…"
                          : sent
                            ? "Sent"
                            : "Ask to coach"}
                      </button>
                    </li>
                  );
                })}
              </ul>
            )}
          </section>
        </>
      )}
    </div>
  );
}
