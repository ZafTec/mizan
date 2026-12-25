import Link from "next/link";
import {
  listAdminRelationships,
  type AdminRelationship,
} from "@/data/admin/relationships";
import {
  DataTable,
  Pill,
  TableToolbar,
  readPage,
  readSort,
  type Column,
} from "@/components/ui/data-table";
import EndRelationshipButton from "./EndRelationshipButton";
import AdminPageHeader from "@/components/admin/AdminPageHeader";

export const dynamic = "force-dynamic";

export const metadata = {
  title: "Coaching links | Mizan admin",
  description: "Who coaches whom, and what they can see",
};

const PAGE_SIZE = 20;

const STATUS_TONE: Record<string, "good" | "warn" | "neutral"> = {
  active: "good",
  pending: "warn",
  paused: "warn",
};

/**
 * The grants, as three letters. The full words do not fit and the question an
 * admin is answering is usually "can this coach see their weight", which a
 * lit or unlit N/W/M answers at a glance.
 */
function Grants({ r }: { r: AdminRelationship }) {
  const axes: [string, boolean, string][] = [
    ["N", r.canViewNutrition, "Nutrition"],
    ["W", r.canViewWorkouts, "Workouts"],
    ["M", r.canViewMeasurements, "Measurements"],
  ];

  return (
    <span className="inline-flex gap-1">
      {axes.map(([letter, granted, label]) => (
        <span
          key={letter}
          title={`${label}: ${granted ? "shared" : "not shared"}`}
          className={
            granted
              ? "flex h-5 w-5 items-center justify-center rounded-[3px] bg-teal-soft text-[11px] font-semibold text-teal"
              : "flex h-5 w-5 items-center justify-center rounded-[3px] bg-hair text-[11px] text-muted-foreground"
          }
        >
          {letter}
        </span>
      ))}
    </span>
  );
}

const columns: Column<AdminRelationship>[] = [
  {
    id: "trainer",
    header: "Trainer",
    sortKey: "trainer",
    cell: (r) => (
      <div className="min-w-0">
        <Link
          href={`/admin/users/${r.trainerSlug || r.trainerId}`}
          className="truncate font-medium text-foreground hover:underline"
        >
          {r.trainerName || "Unnamed"}
        </Link>
        <p className="truncate text-xs text-muted-foreground">
          {r.trainerEmail}
        </p>
      </div>
    ),
  },
  {
    id: "client",
    header: "Client",
    sortKey: "client",
    cell: (r) => (
      <div className="min-w-0">
        <Link
          href={`/admin/users/${r.clientSlug || r.clientId}`}
          className="truncate font-medium text-foreground hover:underline"
        >
          {r.clientName || "Unnamed"}
        </Link>
        <p className="truncate text-xs text-muted-foreground">
          {r.clientEmail}
        </p>
      </div>
    ),
  },
  {
    id: "status",
    header: "Status",
    sortKey: "status",
    cell: (r) => (
      <Pill tone={STATUS_TONE[r.status] ?? "neutral"}>{r.status}</Pill>
    ),
  },
  {
    id: "grants",
    header: "Shares",
    align: "center",
    cell: (r) => <Grants r={r} />,
  },
  {
    id: "since",
    header: "Since",
    sortKey: "createdAt",
    secondary: true,
    cell: (r) => (
      <span className="whitespace-nowrap text-xs tabular-nums text-muted-foreground">
        {new Date(r.startedAt ?? r.createdAt).toLocaleDateString()}
      </span>
    ),
  },
  {
    id: "actions",
    header: "",
    align: "right",
    width: "1%",
    cell: (r) =>
      r.status === "ended" ? null : (
        <EndRelationshipButton
          id={r.id}
          trainer={r.trainerName || r.trainerEmail}
          client={r.clientName || r.clientEmail}
        />
      ),
  },
];

export default async function AdminRelationshipsPage({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | undefined>>;
}) {
  const params = await searchParams;
  const page = readPage(params);
  const sort = readSort(params);

  const result = await listAdminRelationships({
    page,
    pageSize: PAGE_SIZE,
    search: params.search,
    status: params.status,
    sortBy: sort.sortBy ?? undefined,
    sortOrder: sort.sortBy ? sort.sortOrder : undefined,
  });

  return (
    <div className="flex flex-col gap-6 [&>header]:mb-2">
      <AdminPageHeader
        title="Coaching links"
        lead="Who coaches whom and what each client shares; ending a link revokes the coach's access at once."
      />

      <TableToolbar
        searchPlaceholder="Trainer or client…"
        filters={[
          {
            name: "status",
            label: "Any status",
            options: ["pending", "active", "paused", "ended"].map((v) => ({
              value: v,
              label: v,
            })),
          },
        ]}
      />

      <DataTable
        columns={columns}
        rows={result.items}
        rowKey={(r) => r.id}
        pathname="/admin/relationships"
        searchParams={params}
        sort={sort}
        page={{
          page: result.page,
          pageSize: result.pageSize,
          totalCount: result.totalCount,
          totalPages: result.totalPages,
        }}
        empty={{
          title: "No relationships match",
          description: "Try a different search or clear the filters.",
        }}
      />
    </div>
  );
}
