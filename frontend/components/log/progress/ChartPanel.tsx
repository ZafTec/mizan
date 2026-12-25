import type { ReactNode } from "react";
import { dateTick } from "@/components/charts/theme";

/** One chart with its title, what it measures, and its figures as a table. */
export function ChartPanel({
  id,
  title,
  aside,
  children,
}: {
  id: string;
  title: string;
  aside: ReactNode;
  children: ReactNode;
}) {
  return (
    <section
      aria-labelledby={id}
      className="rounded-[3px] border border-border bg-card p-4 sm:p-5"
    >
      <header className="mb-3 flex flex-wrap items-baseline justify-between gap-x-3 gap-y-2">
        <h2 id={id} className="text-[15px] font-semibold">
          {title}
        </h2>
        {typeof aside === "string" ? (
          <span className="tabular-nums text-xs text-muted-foreground">
            {aside}
          </span>
        ) : (
          aside
        )}
      </header>
      {children}
    </section>
  );
}

/** The same figures as the chart above it, for reading or for a screen reader. */
export function DataRows({
  rows,
  columns,
}: {
  rows: Array<{ date: string; [key: string]: string | number | null }>;
  columns: Array<{ key: string; label: string }>;
}) {
  return (
    <details className="mt-3 text-[12px] [&_:is(th,td)]:border-b [&_:is(th,td)]:border-border [&_:is(th,td)]:p-2 [&_:is(th,td)]:text-right [&_:is(th,td):first-child]:text-left [&_summary]:flex [&_summary]:min-h-11 [&_summary]:items-center [&_summary]:text-teal [&_table]:w-full [&_table]:border-collapse">
      <summary>View data</summary>
      <div className="overflow-x-auto">
        <table>
          <thead>
            <tr>
              <th>Date</th>
              {columns.map((column) => (
                <th key={column.key}>{column.label}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => (
              <tr key={`${row.date}-${index}`}>
                <td>{dateTick(row.date)}</td>
                {columns.map((column) => (
                  <td className="tabular-nums" key={column.key}>
                    {row[column.key]?.toLocaleString() ?? "—"}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  );
}
