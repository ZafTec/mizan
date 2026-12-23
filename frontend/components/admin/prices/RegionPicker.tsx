"use client";

import { useRouter } from "next/navigation";
import { Select } from "@/components/ui/select";
import type { PriceRegionOverview } from "@/lib/api/prices";

/** Which region's prices the page shows; the choice is in the address. */
export default function RegionPicker({
  regions,
  value,
  view,
}: {
  regions: PriceRegionOverview[];
  value: string;
  view: "missing" | "book";
}) {
  const router = useRouter();
  return (
    <div className="w-full sm:w-64">
      <Select
        aria-label="Region"
        value={value}
        onChange={(code) =>
          router.push(
            `/admin/prices?${view === "book" ? "view=book&" : ""}region=${encodeURIComponent(code)}`,
            { scroll: false },
          )
        }
        options={regions.map((region) => ({
          value: region.code,
          label: region.name,
          hint: region.currency,
        }))}
      />
    </div>
  );
}
