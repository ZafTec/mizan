import Link from "next/link";
import type { AdminNeed, AdminNeeds } from "@/lib/api/admin-ops";
import NeedActions from "./NeedActions";
import { Pill, type PillTone } from "@/components/ui/data-table";
import { Icon } from "@/components/ui/icon";

const LEVELS: Record<string, { label: string; tone: PillTone }> = {
  broken: { label: "Broken", tone: "bad" },
  waiting: { label: "Waiting", tone: "warn" },
  setup: { label: "Not set up", tone: "neutral" },
};

const count = new Intl.NumberFormat("en-GB");

function since(iso: string, now: string): string {
  const minutes = Math.max(
    0,
    Math.round((new Date(now).getTime() - new Date(iso).getTime()) / 60000),
  );
  if (minutes < 60) return `since ${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 48) return `since ${hours} h ago`;
  return `since ${Math.round(hours / 24)} days ago`;
}

/**
 * GET /api/admin/needs, in the API's order: what is broken, what waits, what
 * is not set up. A row opens the page that fixes it and names the act. A
 * connected app reads the same list (docs/ADMIN.md#needs-you).
 */
export default function NeedsList({ needs }: { needs: AdminNeeds | null }) {
  if (!needs)
    return (
      <p role="alert" className="text-[14px] text-destructive">
        What needs you did not load. The API may be down.
      </p>
    );
  if (needs.items.length === 0)
    return (
      <p className="log-empty border-y border-border text-[14px] text-muted-foreground">
        Nothing needs you.
      </p>
    );
  return (
    <ul aria-label="Needs you" className="border-t border-foreground">
      {needs.items.map((need) => (
        <li key={need.key} className="border-b border-border">
          <Row need={need} now={needs.measuredAt} />
          {(need.sourceId || need.failedAt) && <NeedActions need={need} />}
        </li>
      ))}
    </ul>
  );
}

function Row({ need, now }: { need: AdminNeed; now: string }) {
  const level = LEVELS[need.level] ?? LEVELS.waiting;
  return (
    <Link
      href={need.link}
      className="grid min-h-14 grid-cols-[minmax(0,1fr)_auto] items-center gap-x-4 gap-y-1 py-3 transition-colors duration-instant hover:bg-muted/60 sm:grid-cols-[104px_minmax(0,1fr)_auto]"
    >
      <Pill
        tone={level.tone}
        className="col-span-2 text-[12px] font-semibold sm:col-span-1"
      >
        {level.label}
      </Pill>
      <span className="min-w-0">
        <span className="block text-[14px] font-medium break-words">
          {need.title}
          {need.count ? (
            <span className="tabular-nums"> · {count.format(need.count)}</span>
          ) : null}
        </span>
        <span className="mt-0.5 block text-[13px] break-words text-muted-foreground">
          {need.detail}
          {need.since ? ` Waiting ${since(need.since, now)}.` : ""}
        </span>
      </span>
      <span className="flex items-center gap-1.5 text-[13px] font-medium text-chart-1">
        {need.linkText}
        <Icon name="arrowRight" size={16} />
      </span>
    </Link>
  );
}
