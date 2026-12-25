import Link from "next/link";
import type { ReactNode } from "react";
import { Icon } from "@/components/ui/icon";
import { cn } from "@/lib/utils";
import type { Column, TablePage, TableSort } from "./types";
import { nextSort, withParams, withParamsResettingPage } from "./url";

interface DataTableProps<T> {
  columns: Column<T>[];
  rows: T[];
  rowKey: (row: T) => string;

  /** Where the header links point. Everything else in the query string is preserved. */
  pathname: string;
  searchParams: Record<string, string | undefined>;

  sort?: TableSort;
  page?: TablePage;

  /** Shown instead of the table when there is nothing. Never an empty grid. */
  empty?: { title: string; description?: string; action?: ReactNode };

  /** A row-level link. Makes the whole row clickable without nesting anchors in cells. */
  href?: (row: T) => string;

  /**
   * A wash, not a badge, for urgency (Main.dc.html rule 04) - a dead row
   * tints its whole background rather than growing a second coloured object.
   * Return `"bg-danger-wash"` or undefined.
   */
  rowClassName?: (row: T) => string | undefined;

  caption?: ReactNode;
}

const ALIGN = {
  left: "text-left",
  right: "text-right",
  center: "text-center",
} as const;

/**
 * The one table.
 *
 * Six admin screens hand-rolled `<table>` with their own sort links, their own
 * pagination and their own idea of what an empty state looks like. This is
 * that, once.
 *
 * A server component on purpose. These tables are server-paginated - the page
 * holds twenty rows out of thousands - so a client grid library would sort and
 * filter the wrong set while adding a bundle. Sorting and filtering are links
 * that change the query string; the server does the work and the URL stays
 * shareable.
 */
export default function DataTable<T>({
  columns,
  rows,
  rowKey,
  pathname,
  searchParams,
  sort,
  page,
  empty,
  href,
  rowClassName,
  caption,
}: DataTableProps<T>) {
  if (rows.length === 0 && empty) {
    return <EmptyState {...empty} />;
  }

  return (
    <div className="space-y-4">
      {/* No card, no shadow (Main.dc.html rule 01) - a hairline border is the
			    only surface. */}
      <div className="overflow-x-auto border border-border">
        <table className="w-full min-w-[36rem] border-collapse text-sm">
          {caption && (
            <caption className="caption-bottom px-4 py-3 text-left text-xs text-muted-foreground">
              {caption}
            </caption>
          )}
          {/* One rule under the header, full-ink - not a tinted band. */}
          <thead>
            <tr className="border-b border-foreground">
              {columns.map((column) => (
                <th
                  key={column.id}
                  scope="col"
                  style={column.width ? { width: column.width } : undefined}
                  className={cn(
                    "px-4 py-2.5 text-[10px] font-semibold uppercase tracking-[0.14em] text-muted-foreground",
                    ALIGN[column.align ?? "left"],
                    column.secondary && "hidden sm:table-cell",
                  )}
                  aria-sort={ariaSort(column, sort)}
                >
                  {column.sortKey && sort ? (
                    <SortLink
                      column={column}
                      sort={sort}
                      pathname={pathname}
                      searchParams={searchParams}
                    />
                  ) : (
                    column.header
                  )}
                </th>
              ))}
            </tr>
          </thead>

          {/* Hairlines between rows. No zebra, no vertical rules. */}
          <tbody className="divide-y divide-border">
            {rows.map((row) => (
              <tr
                key={rowKey(row)}
                className={cn(
                  "transition-colors hover:bg-surface-inset",
                  rowClassName?.(row),
                )}
              >
                {columns.map((column, index) => (
                  <td
                    key={column.id}
                    className={cn(
                      "px-4 py-3 text-muted-foreground",
                      ALIGN[column.align ?? "left"],
                      // Numbers right, tabular (rule 01) - a column of counts
                      // scans vertically or it is decoration.
                      column.align === "right" && "tabular-nums",
                      column.secondary && "hidden sm:table-cell",
                    )}
                  >
                    {href && index === 0 ? (
                      <Link
                        href={href(row)}
                        className="tap inline-flex items-center hover:underline"
                      >
                        {column.cell(row)}
                      </Link>
                    ) : (
                      column.cell(row)
                    )}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {page && (
        <Pager page={page} pathname={pathname} searchParams={searchParams} />
      )}
    </div>
  );
}

function ariaSort<T>(
  column: Column<T>,
  sort?: TableSort,
): "ascending" | "descending" | "none" | undefined {
  if (!column.sortKey || !sort) return undefined;
  if (sort.sortBy !== column.sortKey) return "none";
  return sort.sortOrder === "asc" ? "ascending" : "descending";
}

function SortLink<T>({
  column,
  sort,
  pathname,
  searchParams,
}: {
  column: Column<T>;
  sort: TableSort;
  pathname: string;
  searchParams: Record<string, string | undefined>;
}) {
  const next = nextSort(column.sortKey!, sort);
  const active = sort.sortBy === column.sortKey;

  return (
    <Link
      href={withParamsResettingPage(pathname, searchParams, {
        sortBy: next.sortBy,
        sortOrder: next.sortBy ? next.sortOrder : null,
      })}
      className={cn(
        "tap inline-flex min-w-11 items-center gap-1 transition-colors hover:text-foreground",
        active && "text-foreground",
      )}
    >
      {column.header}
      <Icon
        name={active && sort.sortOrder === "desc" ? "arrowRight" : "arrowRight"}
        size={11}
        className={cn(
          "transition-transform",
          active
            ? sort.sortOrder === "asc"
              ? "-rotate-90"
              : "rotate-90"
            : "opacity-30 -rotate-90",
        )}
      />
    </Link>
  );
}

/** "1–25 of 80" with Previous and Next links; under a list that is not a table too. */
export function Pager({
  page,
  pathname,
  searchParams,
}: {
  page: TablePage;
  pathname: string;
  searchParams: Record<string, string | undefined>;
}) {
  if (page.totalPages <= 1) {
    return (
      <p className="tabular-nums px-1 text-xs text-muted-foreground">
        {page.totalCount} {page.totalCount === 1 ? "row" : "rows"}
      </p>
    );
  }

  const from = (page.page - 1) * page.pageSize + 1;
  const to = Math.min(page.page * page.pageSize, page.totalCount);

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 px-1">
      <p className="tabular-nums text-xs text-muted-foreground">
        {from}–{to} of {page.totalCount}
      </p>

      <div className="flex items-center gap-1">
        <PageLink
          pathname={pathname}
          searchParams={searchParams}
          page={page.page - 1}
          disabled={page.page <= 1}
          label="Previous"
        />
        <span className="tabular-nums px-2 text-xs text-muted-foreground">
          {page.page} / {page.totalPages}
        </span>
        <PageLink
          pathname={pathname}
          searchParams={searchParams}
          page={page.page + 1}
          disabled={page.page >= page.totalPages}
          label="Next"
        />
      </div>
    </div>
  );
}

function PageLink({
  pathname,
  searchParams,
  page,
  disabled,
  label,
}: {
  pathname: string;
  searchParams: Record<string, string | undefined>;
  page: number;
  disabled: boolean;
  label: string;
}) {
  const className =
    "inline-flex min-h-11 items-center border border-border px-3 text-xs transition-colors";

  if (disabled) {
    return (
      <span aria-disabled className={cn(className, "text-muted-foreground")}>
        {label}
      </span>
    );
  }

  return (
    <Link
      href={withParams(pathname, searchParams, { page })}
      className={cn(className, "text-foreground hover:border-input")}
    >
      {label}
    </Link>
  );
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string;
  description?: string;
  action?: ReactNode;
}) {
  return (
    <div className="border border-dashed border-input p-10 text-center">
      <h3 className="text-base font-medium text-foreground">{title}</h3>
      {description && (
        <p className="mx-auto mt-1 max-w-sm text-sm text-muted-foreground">
          {description}
        </p>
      )}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}
