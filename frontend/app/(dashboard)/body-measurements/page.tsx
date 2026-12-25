import { getBodyMeasurements } from "@/data/bodyMeasurement";
import { getCurrentGoal, getGoalHistory } from "@/data/goal";
import { getUserServer } from "@/helper/session";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import DeleteMeasurementButton from "./DeleteMeasurementButton";
import { RemindMeButton } from "@/components/reminders/RemindMeButton";
import MeasurementChart from "./MeasurementChart";
import {
  DataTable,
  readPage,
  readSort,
  type Column,
} from "@/components/ui/data-table";
import { MeasurementList } from "./MeasurementList";
import { fullDate, measurementFacts, withUnit as unit } from "./format";
import { EmptyState } from "@/components/ui/states";

export const dynamic = "force-dynamic";

type Measurement = Awaited<
  ReturnType<typeof getBodyMeasurements>
>["bodyMeasurements"][number];

const MEASUREMENT_COLUMNS: Column<Measurement>[] = [
  {
    id: "date",
    header: "Date",
    sortKey: "Date",
    cell: (m) => (
      <span className="whitespace-nowrap tabular-nums">{fullDate(m.date)}</span>
    ),
  },
  {
    id: "weight",
    header: "Weight",
    sortKey: "WeightKg",
    align: "right",
    cell: (m) => unit(m.weightKg, "kg"),
  },
  {
    id: "fat",
    header: "Body fat",
    align: "right",
    cell: (m) => unit(m.bodyFatPercentage, "%"),
  },
  {
    id: "muscle",
    header: "Muscle",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.muscleMassKg, "kg"),
  },
  {
    id: "waist",
    header: "Waist",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.waistCm, "cm"),
  },
  {
    id: "hips",
    header: "Hips",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.hipsCm, "cm"),
  },
  {
    id: "chest",
    header: "Chest",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.chestCm, "cm"),
  },
  {
    id: "larm",
    header: "L arm",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.leftArmCm, "cm"),
  },
  {
    id: "rarm",
    header: "R arm",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.rightArmCm, "cm"),
  },
  {
    id: "lthigh",
    header: "L thigh",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.leftThighCm, "cm"),
  },
  {
    id: "rthigh",
    header: "R thigh",
    align: "right",
    secondary: true,
    cell: (m) => unit(m.rightThighCm, "cm"),
  },
  {
    id: "notes",
    header: "Notes",
    secondary: true,
    cell: (m) => (
      <span className="line-clamp-1 max-w-[16rem]">{m.notes || "—"}</span>
    ),
  },
  {
    id: "actions",
    header: "",
    align: "right",
    width: "1%",
    cell: (m) => (
      <DeleteMeasurementButton id={m.id} dateLabel={fullDate(m.date)} />
    ),
  },
];

export default async function BodyMeasurementsPage({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | undefined>>;
}) {
  await getUserServer();
  const params = await searchParams;
  const page = readPage(params);
  const sort = readSort(params);
  const sortBy = sort.sortBy ?? "Date";
  const sortOrder = sort.sortBy ? sort.sortOrder : "desc";
  const [tableResult, chartResult, , goalHist] = await Promise.all([
    getBodyMeasurements(page, 20, sortBy, sortOrder),
    getBodyMeasurements(1, 200, "Date", "desc"),
    getCurrentGoal(),
    getGoalHistory(),
  ]);
  const {
    bodyMeasurements: measurements,
    totalCount,
    totalPages,
  } = tableResult;
  const all = chartResult.bodyMeasurements;

  const facts = measurementFacts(all);
  const tablePage = { page, pageSize: 20, totalCount, totalPages };

  return (
    <div className="log-page" data-testid="body-measurements-page">
      <header className="log-page-header">
        <div>
          <h1>Measurements</h1>
          <p className="mt-1.5 text-muted-foreground">
            Weight and measurements over time.
          </p>
        </div>
        <RemindMeButton
          className="btn-secondary btn-sm"
          heading="Remind me to measure"
          base={{ kind: "measurement" }}
        />
      </header>

      {all.length > 0 && (
        <section aria-label="Latest measurements" className="facts-strip mb-6">
          {facts.map((fact) => (
            <div key={fact.label} className="min-w-0">
              <p className="text-sm text-muted-foreground">{fact.label}</p>
              <p className="nutrition-value tabular-nums">
                {fact.value ?? "—"}
                {fact.value !== null && (
                  <span className="text-sm font-normal text-muted-foreground">
                    {fact.unit === "%" ? "" : " "}
                    {fact.unit}
                  </span>
                )}
              </p>
              {fact.note && (
                <p className="mt-1 text-xs text-muted-foreground">
                  {fact.note}
                </p>
              )}
            </div>
          ))}
        </section>
      )}

      <LogEntryButton
        kind="measurement"
        className="btn-primary mb-10 min-h-12 w-full sm:w-auto"
      >
        Add measurement
      </LogEntryButton>

      {all.length > 0 && (
        <div className="mb-10">
          <MeasurementChart measurements={all} goalHistory={goalHist} />
        </div>
      )}

      <section aria-labelledby="history-title" className="space-y-4">
        <header className="log-section-header">
          <h2 id="history-title">History</h2>
        </header>
        {measurements.length === 0 ? (
          <EmptyState title="Nothing measured yet">
            Record a weight or a measurement and the chart starts from there.
          </EmptyState>
        ) : (
          <>
            <MeasurementList
              rows={measurements}
              page={tablePage}
              pathname="/body-measurements"
              searchParams={params}
            />
            <div className="hidden sm:block">
              <DataTable
                columns={MEASUREMENT_COLUMNS}
                rows={measurements}
                rowKey={(m) => m.id}
                pathname="/body-measurements"
                searchParams={params}
                sort={sort}
                page={tablePage}
              />
            </div>
          </>
        )}
      </section>
    </div>
  );
}
