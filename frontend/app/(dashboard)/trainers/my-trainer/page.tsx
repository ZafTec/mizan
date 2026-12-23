"use client";

import { useSession } from "@/lib/auth-client";
import { clientApi } from "@/lib/api.client";
import Link from "next/link";
import { useState, useEffect } from "react";
import { ApiError } from "@/lib/api";
import { ConfirmButton } from "@/components/ConfirmDialog";
import { ListSkeleton } from "@/components/ui/skeletons";
import { ToggleRow } from "@/components/ui/toggle-row";
import { useSaveStatus } from "@/lib/hooks/useSaveStatus";
import { appToast } from "@/lib/toast";
import type { MyTrainerDto } from "@/types/api-contracts";
import { CoachingHeader } from "../CoachingHeader";
import { CoachAvatar } from "../CoachAvatar";

type GrantKey =
  | "canViewNutrition"
  | "canViewWorkouts"
  | "canViewMeasurements"
  | "canMessage"
  | "canPlanMeals";

/** What a coach may see or do; the client switches each one. */
const GRANTS: { key: GrantKey; label: string; description: string }[] = [
  {
    key: "canViewNutrition",
    label: "Meals and nutrition",
    description: "Your food log, totals and targets.",
  },
  {
    key: "canViewWorkouts",
    label: "Workouts and training",
    description: "Sessions, sets and templates.",
  },
  {
    key: "canViewMeasurements",
    label: "Body measurements",
    description: "Weight and circumference history.",
  },
  {
    key: "canMessage",
    label: "Messages",
    description: "Your coach can write to you in the app.",
  },
  {
    key: "canPlanMeals",
    label: "Meal plan drafts",
    description: "Your coach drafts plans; you accept or decline each one.",
  },
];

function since(value: string | null | undefined) {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? null
    : date.toLocaleDateString(undefined, {
        day: "numeric",
        month: "short",
        year: "numeric",
      });
}

export default function MyTrainerPage() {
  const { data: session, isPending } = useSession();
  const [trainer, setTrainer] = useState<MyTrainerDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [ending, setEnding] = useState(false);
  const status = useSaveStatus();

  // The client owns these flags - the trainer cannot change what they see.
  // The switch moves at once and goes back if the save fails.
  async function updateGrant(key: GrantKey, checked: boolean) {
    if (!trainer) return;
    const relationshipId = trainer.relationshipId;
    setTrainer((current) => current && { ...current, [key]: checked });
    try {
      await status.track(() =>
        clientApi(`/api/Trainers/relationships/${relationshipId}/grants`, {
          method: "PATCH",
          body: { [key]: checked },
        }),
      );
    } catch (error) {
      setTrainer((current) => current && { ...current, [key]: !checked });
      appToast.error(error, "Could not change what you share");
    }
  }

  // The confirmation dialog shows a failure itself and stays open.
  async function endRelationship() {
    if (!trainer) return;
    setEnding(true);
    try {
      await clientApi(
        `/api/Trainers/relationships/${trainer.relationshipId}/grants`,
        {
          method: "PATCH",
          body: { end: true },
        },
      );
      setTrainer(null);
    } finally {
      setEnding(false);
    }
  }

  useEffect(() => {
    const fetchMyTrainer = async () => {
      try {
        const data = await clientApi<MyTrainerDto>("/api/Trainers/my-trainer");
        setTrainer(data);
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) {
          setTrainer(null);
        } else {
          console.error("Failed to fetch trainer:", error);
        }
      } finally {
        setIsLoading(false);
      }
    };

    if (session?.user) {
      fetchMyTrainer();
    }
  }, [session]);

  const loading = isPending || (session?.user && isLoading);
  const name =
    trainer?.trainerName ||
    trainer?.trainerEmail?.split("@")[0] ||
    "Your coach";
  const started = since(trainer?.startedAt);

  return (
    <div className="log-page" data-testid="my-trainer-page">
      <CoachingHeader
        lead={
          trainer
            ? "Your coach, and what they may see and do."
            : "Your coach, once one accepts your request."
        }
      />

      {loading ? (
        <ListSkeleton header={false} count={3} />
      ) : !session?.user ? (
        <p className="log-empty text-muted-foreground">
          Sign in to see your coach.
        </p>
      ) : !trainer ? (
        <div className="log-empty border-t border-foreground">
          <p>No coach yet.</p>
          <p className="mt-2 text-sm text-muted-foreground">
            Ask a coach to work with you; they appear here once they accept.
          </p>
          <Link href="/trainers" className="btn-primary mt-5 min-h-11">
            Find a coach
          </Link>
        </div>
      ) : (
        <div className="space-y-10">
          <section aria-labelledby="coach-title">
            <header className="log-section-header">
              <h2 id="coach-title">Your coach</h2>
            </header>
            <div className="ledger-row">
              <CoachAvatar image={trainer.trainerImage} name={name} />
              <div className="min-w-0 flex-1">
                <p className="truncate text-[15px] font-medium">{name}</p>
                <p className="mt-0.5 truncate text-[13px] text-muted-foreground">
                  {[trainer.trainerEmail, started ? `Since ${started}` : null]
                    .filter(Boolean)
                    .join(" · ")}
                </p>
              </div>
              {trainer.canMessage && (
                <Link
                  href={`/messaging?with=${trainer.trainerSlug || trainer.trainerId}`}
                  className="btn-primary btn-sm min-h-11 shrink-0"
                >
                  Message
                </Link>
              )}
            </div>
          </section>

          <section aria-labelledby="share-title">
            <header className="log-section-header">
              <h2 id="share-title">What you share</h2>
              <span
                role="status"
                className="text-xs text-brand-700 dark:text-brand-300"
              >
                <span
                  key={status.text}
                  className="inline-block transition-opacity duration-fast ease-out starting:opacity-0"
                >
                  {status.text}
                </span>
              </span>
            </header>
            <p className="pt-3 pb-1 text-sm text-muted-foreground">
              Only you can change this. Turning something off takes effect at
              once.
            </p>
            <div className="border-b border-border">
              {GRANTS.map((grant) => (
                <ToggleRow
                  key={grant.key}
                  label={grant.label}
                  description={grant.description}
                  checked={trainer[grant.key]}
                  onChange={(checked) => void updateGrant(grant.key, checked)}
                />
              ))}
            </div>
          </section>

          <section aria-labelledby="end-title" className="pt-2">
            <h2 id="end-title" className="sr-only">
              End coaching
            </h2>
            <div className="ledger-row flex-wrap">
              <p className="min-w-0 flex-1 text-sm text-muted-foreground">
                Ending stops your coach seeing anything at once. Either of you
                can send a new request later.
              </p>
              <ConfirmButton
                className="btn-ghost-destructive min-h-11"
                disabled={ending}
                title={`End coaching with ${name}?`}
                description="Your coach immediately loses access to everything you shared. To work together again, one of you sends a new request."
                confirmLabel="End coaching"
                pendingLabel="Ending…"
                errorFallback="Could not end coaching"
                onConfirm={endRelationship}
              >
                End coaching
              </ConfirmButton>
            </div>
          </section>
        </div>
      )}
    </div>
  );
}
