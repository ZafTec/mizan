import { Skeleton } from "@/components/ui/skeleton";

/** Today and History while they load: the heading, the four totals, the first meals. */
export default function LogSkeleton() {
  return (
    <div className="log-page space-y-8" role="status">
      <span className="sr-only">Loading your log</span>
      <Skeleton className="h-10 w-48" />
      <div className="grid grid-cols-2 gap-6 border-y border-border py-6 sm:grid-cols-4">
        {[0, 1, 2, 3].map((item) => (
          <Skeleton key={item} className="h-16" />
        ))}
      </div>
      {[0, 1, 2].map((item) => (
        <Skeleton key={item} className="h-20" />
      ))}
    </div>
  );
}
