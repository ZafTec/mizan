import Link from "next/link";
import { getActiveWorkoutDraft } from "@/data/workout";

function relativeTime(iso: string): string {
  const minutes = Math.round((Date.now() - Date.parse(iso)) / 60000);
  if (!Number.isFinite(minutes) || minutes < 1) return "just now";
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `${hours}h ago`;
  const days = Math.round(hours / 24);
  return `${days}d ago`;
}

/**
 * Tier 2 - docs/ARCHITECTURE.md#navigation-and-logging. Renders nothing unless a session is open, which
 * is why it is safe to mount unconditionally on the spine.
 */
export default async function ResumeWorkoutBanner() {
  const draft = await getActiveWorkoutDraft();
  if (!draft) return null;

  const progress =
    draft.totalSets > 0
      ? `${draft.completedSets}/${draft.totalSets} sets`
      : `${draft.exerciseCount} exercise${draft.exerciseCount === 1 ? "" : "s"}`;

  return (
    <Link
      href="/workout/active"
      className="flex items-center gap-3 rounded-md border border-teal/40 bg-teal-soft p-4 transition-colors hover:border-teal/40"
    >
      <span className="inline-flex items-center justify-center text-muted-foreground h-10 w-10 shrink-0"></span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold text-foreground">
          {draft.name} in progress
        </p>
        <p className="text-xs text-muted-foreground">
          {progress} · saved {relativeTime(draft.updatedAt)}
        </p>
      </div>
      <span className="btn-primary shrink-0 !rounded-md !py-2">Resume</span>
    </Link>
  );
}
