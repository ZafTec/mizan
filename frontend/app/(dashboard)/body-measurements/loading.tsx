import { Skeleton } from "@/components/ui/skeleton";
import { TableSkeleton } from "@/components/ui/data-table";

/** The page's shape while it loads: title, three figures, the action, chart, history. */
export default function Loading() {
  return (
    <div className="log-page">
      <div className="mb-8 space-y-2">
        <Skeleton className="h-9 w-56 rounded-md" />
        <Skeleton className="h-4 w-64 rounded-md" />
      </div>
      <div className="facts-strip mb-6">
        {[0, 1, 2].map((key) => (
          <div key={key} className="space-y-2">
            <Skeleton className="h-3 w-16 rounded-md" />
            <Skeleton className="h-7 w-20 rounded-md" />
          </div>
        ))}
      </div>
      <Skeleton className="mb-10 h-12 w-full rounded-md sm:w-44" />
      <Skeleton className="mb-10 h-64 w-full rounded-md" />
      <TableSkeleton columns={7} rows={6} toolbar={false} />
    </div>
  );
}
