import type { ReactNode } from "react";
import Link from "next/link";
import { ChevronLeft, ChevronRight } from "lucide-react";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import { withParams, type TablePage } from "@/components/ui/data-table";
import DeleteMeasurementButton from "./DeleteMeasurementButton";
import { fullDate, otherMetrics, withUnit } from "./format";

/**
 * The history on a phone: one ruled row per measurement, the date on the
 * left and the weight on the right, everything else on a muted second line.
 * The delete sits at the row's far end, away from Add measurement. Wider
 * screens get the full table instead.
 */
export function MeasurementList({
  rows,
  page,
  pathname,
  searchParams,
}: {
  rows: BodyMeasurement[];
  page: TablePage;
  pathname: string;
  searchParams: Record<string, string | undefined>;
}) {
  return (
    <div className="sm:hidden">
      <ul>
        {rows.map((m) => {
          const date = fullDate(m.date);
          const others = otherMetrics(m);
          return (
            <li key={m.id} className="ledger-row items-start">
              <div className="min-w-0 flex-1 py-1">
                <div className="flex items-baseline justify-between gap-3">
                  <p className="text-[15px] font-medium tabular-nums">{date}</p>
                  <p className="shrink-0 text-[15px] font-medium tabular-nums">
                    {withUnit(m.weightKg, "kg")}
                  </p>
                </div>
                {others.length > 0 && (
                  <p className="mt-0.5 text-[13px] text-muted-foreground tabular-nums">
                    {others.join(" · ")}
                  </p>
                )}
                {m.notes && (
                  <p className="mt-0.5 truncate text-[13px] text-muted-foreground">
                    {m.notes}
                  </p>
                )}
              </div>
              <DeleteMeasurementButton id={m.id} dateLabel={date} />
            </li>
          );
        })}
      </ul>
      <Pager page={page} pathname={pathname} searchParams={searchParams} />
    </div>
  );
}

function Pager({
  page,
  pathname,
  searchParams,
}: {
  page: TablePage;
  pathname: string;
  searchParams: Record<string, string | undefined>;
}) {
  const count = `${page.totalCount} ${page.totalCount === 1 ? "measurement" : "measurements"}`;
  if (page.totalPages <= 1) {
    return (
      <p className="mt-3 text-xs text-muted-foreground tabular-nums">{count}</p>
    );
  }
  const link = (to: number, label: string, icon: ReactNode) =>
    to < 1 || to > page.totalPages ? (
      <span
        aria-disabled="true"
        aria-label={label}
        className="icon-button border border-border opacity-35"
      >
        {icon}
      </span>
    ) : (
      <Link
        href={withParams(pathname, searchParams, { page: to })}
        aria-label={label}
        className="icon-button border border-border"
      >
        {icon}
      </Link>
    );
  return (
    <nav
      aria-label="Measurement pages"
      className="mt-3 flex items-center justify-between gap-3"
    >
      <p className="text-xs text-muted-foreground tabular-nums">{count}</p>
      <div className="flex items-center gap-1">
        {link(
          page.page - 1,
          "Previous page",
          <ChevronLeft size={18} aria-hidden="true" />,
        )}
        <span className="px-2 text-xs tabular-nums">
          {page.page} / {page.totalPages}
        </span>
        {link(
          page.page + 1,
          "Next page",
          <ChevronRight size={18} aria-hidden="true" />,
        )}
      </div>
    </nav>
  );
}
