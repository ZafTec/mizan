import Link from "next/link";
import { getAuditLogs } from "@/data/audit";
import {
  getAdminNeedsServer,
  getAdminOverviewServer,
  getSystemHealthServer,
} from "@/lib/api/admin-ops.server";
import AdminPageHeader from "@/components/admin/AdminPageHeader";
import HealthGrid from "./HealthGrid";
import NeedsList from "./NeedsList";

export const metadata = {
  title: "Needs you | Mizan admin",
  description: "What needs an administrator, and how the system is doing",
};

const count = new Intl.NumberFormat("en-GB");

export default async function AdminOverviewPage() {
  const [needs, overview, health, audit] = await Promise.all([
    getAdminNeedsServer(),
    getAdminOverviewServer(),
    getSystemHealthServer(),
    getAuditLogs({ pageSize: 6 }),
  ]);

  return (
    <div className="flex flex-col gap-10 [&>header]:mb-0">
      <AdminPageHeader
        title="Needs you"
        lead="What is broken or waiting, each with the page that fixes it."
      />

      <NeedsList needs={needs} />

      {overview ? (
        <div className="grid grid-cols-2 border-t sm:grid-cols-3 border-b border-t-foreground border-b-border">
          <Fact
            label="People"
            value={count.format(overview.totalUsers)}
            note={`${count.format(overview.joinedThisWeek)} joined this week`}
            href="/admin/users"
          />
          <Fact
            label="Seen in 24 hours"
            value={count.format(overview.seenLastDay)}
            note={`${count.format(overview.activeSessions)} open sessions`}
            href="/admin/sessions"
          />
          <Fact
            label="Suspended"
            value={count.format(overview.bannedUsers)}
            note={`${count.format(overview.activeTrainers)} coaches`}
            href="/admin/users?banned=true"
          />
        </div>
      ) : (
        <p role="alert" className="text-[14px] text-destructive">
          The overview did not load. The API may be down.
        </p>
      )}

      <div className="grid gap-10 lg:grid-cols-2">
        <HealthGrid health={health} />

        <section aria-labelledby="changes-title" className="flex flex-col">
          <div className="log-section-header">
            <h2 id="changes-title">Recent changes</h2>
            <Link href="/admin/audit-logs" className="text-link text-[13px]">
              Audit log
            </Link>
          </div>
          {audit.logs.length === 0 ? (
            <p className="log-empty text-[14px] text-muted-foreground">
              Nothing has changed yet.
            </p>
          ) : (
            <ul>
              {audit.logs.map((entry) => (
                <li
                  key={entry.id}
                  className="grid grid-cols-[88px_minmax(0,1fr)] gap-x-4 gap-y-0.5 border-b border-border py-2.5 text-[14px]"
                >
                  <time
                    dateTime={entry.timestamp}
                    className="text-[12px] text-muted-foreground tabular-nums"
                  >
                    {new Date(entry.timestamp).toLocaleString("en-GB", {
                      day: "numeric",
                      month: "short",
                      hour: "2-digit",
                      minute: "2-digit",
                      timeZone: "UTC",
                    })}
                  </time>
                  <span className="truncate font-medium">
                    {entry.userEmail ?? "System"}
                  </span>
                  <span className="col-start-2 text-charcoal-blue-700 dark:text-charcoal-blue-200">
                    {entry.action} {entry.entityType}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </div>
  );
}

function Fact({
  label,
  value,
  note,
  href,
}: {
  label: string;
  value: string;
  note: string;
  href: string;
}) {
  return (
    <Link
      href={href}
      className="flex flex-col gap-0.5 border-r border-border py-3.5 pr-4 pl-4 transition-colors duration-fast first:pl-0 last:border-r-0 hover:bg-muted/60 max-sm:nth-2:border-r-0 max-sm:nth-3:border-t max-sm:nth-3:pl-0"
    >
      <span className="text-[12px] text-muted-foreground">{label}</span>
      <span className="text-[26px] leading-tight font-semibold tabular-nums max-sm:text-[22px]">
        {value}
      </span>
      <span className="text-[12px] text-muted-foreground">{note}</span>
    </Link>
  );
}
