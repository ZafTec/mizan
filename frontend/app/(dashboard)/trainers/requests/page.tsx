"use client";

import { useSession } from "@/lib/auth-client";
import { clientApi } from "@/lib/api.client";
import Link from "next/link";
import { useState, useEffect } from "react";
import { ListSkeleton } from "@/components/ui/skeletons";
import type {
  MyTrainerRequestDto,
  MyTrainerRequestPagedResultDto,
} from "@/types/api-contracts";
import { getPagedItems } from "@/types/api-contracts";
import { CoachingHeader } from "../CoachingHeader";
import { CoachAvatar } from "../CoachAvatar";

function sentOn(value: string | null | undefined) {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? null
    : date.toLocaleDateString(undefined, { day: "numeric", month: "short" });
}

export default function TrainerRequestsPage() {
  const { data: session, isPending } = useSession();
  const [requests, setRequests] = useState<MyTrainerRequestDto[]>([]);
  const [isLoading, setIsLoading] = useState(true);

  useEffect(() => {
    const fetchRequests = async () => {
      try {
        const data = await clientApi<MyTrainerRequestPagedResultDto>(
          "/api/Trainers/my-requests",
        );
        setRequests(getPagedItems(data));
      } catch (error) {
        console.error("Failed to fetch requests:", error);
      } finally {
        setIsLoading(false);
      }
    };

    if (session?.user) {
      fetchRequests();
    }
  }, [session]);

  return (
    <div className="log-page" data-testid="trainer-requests-page">
      <CoachingHeader lead="Requests you sent that a coach has not answered yet." />

      {isPending || (session?.user && isLoading) ? (
        <ListSkeleton header={false} count={3} />
      ) : !session?.user ? (
        <p className="log-empty text-muted-foreground">
          Sign in to see your requests.
        </p>
      ) : (
        <div className="space-y-10">
          <section aria-labelledby="requests-title">
            <header className="log-section-header">
              <h2 id="requests-title">Waiting for an answer</h2>
              <span className="tabular-nums text-sm text-muted-foreground">
                {requests.length}
              </span>
            </header>
            {requests.length === 0 ? (
              <div className="log-empty">
                <p>No requests waiting.</p>
                <p className="mt-2 text-sm text-muted-foreground">
                  Ask a coach from{" "}
                  <Link href="/trainers" className="text-link">
                    Find a coach
                  </Link>
                  ; the request waits here until they answer.
                </p>
              </div>
            ) : (
              <ul>
                {requests.map((request) => {
                  const name =
                    request.trainerName ||
                    request.trainerEmail?.split("@")[0] ||
                    "Coach";
                  const sent = sentOn(request.requestedAt);
                  return (
                    <li key={request.relationshipId} className="ledger-row">
                      <CoachAvatar image={request.trainerImage} name={name} />
                      <div className="min-w-0 flex-1">
                        <h3 className="truncate text-[15px] font-medium">
                          {name}
                        </h3>
                        {request.trainerEmail && (
                          <p className="mt-0.5 truncate text-[13px] text-muted-foreground">
                            {request.trainerEmail}
                          </p>
                        )}
                      </div>
                      <span className="tabular-nums shrink-0 text-right text-[13px] text-muted-foreground">
                        {sent ? `Sent ${sent}` : "Pending"}
                      </span>
                    </li>
                  );
                })}
              </ul>
            )}
          </section>

          <section aria-labelledby="next-title">
            <header className="log-section-header">
              <h2 id="next-title">What happens next</h2>
            </header>
            <ol className="list-decimal space-y-2 pt-4 pl-5 text-sm text-muted-foreground">
              <li>The coach reads your request and accepts or declines it.</li>
              <li>
                Once they accept, you choose what they may see under My coach.
              </li>
              <li>You get a notification when they answer.</li>
            </ol>
          </section>
        </div>
      )}
    </div>
  );
}
