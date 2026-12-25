import Link from "next/link";
import Image from "next/image";
import { getMyTrainer } from "@/data/trainer";

/**
 * Tier 2 - docs/ARCHITECTURE.md#navigation-and-logging. Absent until a coaching relationship exists.
 *
 * It states what the trainer can see, because the client controls those grants
 * (§11) and a consent decision the user cannot see is not a consent decision.
 */
export default async function TrainerStrip() {
  const trainer = await getMyTrainer();
  if (!trainer || trainer.status.toLowerCase() !== "active") return null;

  const shared = [
    trainer.canViewNutrition && "meals",
    trainer.canViewWorkouts && "workouts",
    trainer.canViewMeasurements && "measurements",
  ].filter(Boolean) as string[];

  const name = trainer.trainerName || trainer.trainerEmail || "Your trainer";

  return (
    <section className="flex flex-wrap items-center gap-3 rounded-md border border-border bg-card p-4">
      {trainer.trainerImage ? (
        <div className="relative h-10 w-10 shrink-0 overflow-hidden rounded-md ring-1 ring-border">
          <Image
            src={trainer.trainerImage}
            alt={name}
            fill
            sizes="40px"
            className="object-cover"
          />
        </div>
      ) : (
        <span className="inline-flex items-center justify-center text-muted-foreground h-10 w-10 shrink-0"></span>
      )}

      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold text-foreground">
          Coached by {name}
        </p>
        <p className="text-xs text-muted-foreground">
          {shared.length > 0
            ? `Can see your ${shared.join(", ")}`
            : "Cannot see any of your data yet"}
        </p>
      </div>

      <div className="flex shrink-0 items-center gap-2">
        {trainer.canMessage && (
          <Link href="/messaging" className="btn-ghost !rounded-md !py-2">
            Message
          </Link>
        )}
        <Link
          href="/trainers/my-trainer"
          className="btn-secondary !rounded-md !py-2"
        >
          Manage access
        </Link>
      </div>
    </section>
  );
}
