"use client";

import { useEffect } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import type { PriceView } from "@/lib/api/prices";

const LABELS: Record<PriceView, string> = {
  missing: "Needs a price",
  match: "Products to match",
  book: "Price book",
  sources: "Sources",
  reports: "Reports",
};

/** The five parts of the prices console. Each is a URL; a part with work waiting shows how much. */
export default function PriceTabs({
  view,
  counts,
}: {
  view: PriceView;
  counts: Partial<Record<PriceView, number>>;
}) {
  const router = useRouter();

  // Notifications sent before the views had their own addresses link to
  // /admin/prices#reports, which only the browser can see.
  useEffect(() => {
    if (window.location.hash === "#reports")
      router.replace("/admin/prices?view=reports");
  }, [router]);

  return (
    <nav
      aria-label="Prices"
      className="period-tabs mb-0! overflow-x-auto [&_a]:shrink-0 [&_a]:px-3 [&_a]:first:pl-0"
    >
      {(Object.keys(LABELS) as PriceView[]).map((key) => (
        <Link
          key={key}
          href={
            key === "missing" ? "/admin/prices" : `/admin/prices?view=${key}`
          }
          aria-current={key === view ? "page" : undefined}
          className="gap-1.5"
        >
          {LABELS[key]}
          {counts[key] ? (
            <span className="text-[12px] tabular-nums text-muted-foreground">
              {counts[key]}
            </span>
          ) : null}
        </Link>
      ))}
    </nav>
  );
}
