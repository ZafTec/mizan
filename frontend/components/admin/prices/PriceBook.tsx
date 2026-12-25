"use client";

import { startTransition, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import {
  deleteFoodPrice,
  type FoodPriceRow,
  type PriceRegionOverview,
} from "@/lib/api/prices";
import {
  confidenceLabel,
  formatMoney,
  formatPriceDate,
} from "@/lib/prices/format";
import { appToast } from "@/lib/toast";
import PriceForm from "./PriceForm";
import RegionPicker from "./RegionPicker";
import { EmptyState } from "@/components/ui/states";

/** Every stored price in a region, newest first, with a way to add one and to take a wrong one out. */
export default function PriceBook({
  prices,
  region,
  regions,
  search,
}: {
  prices: FoodPriceRow[];
  region: PriceRegionOverview;
  regions: PriceRegionOverview[];
  search: string;
}) {
  const router = useRouter();
  const [adding, setAdding] = useState(false);
  const [deleting, setDeleting] = useState<FoodPriceRow | null>(null);

  const remove = async () => {
    if (!deleting) return;
    await deleteFoodPrice(deleting.id);
    appToast.success(`Price of ${deleting.foodName ?? "the food"} deleted`);
    startTransition(() => router.refresh());
  };

  return (
    <section aria-label="Price book">
      <div className="flex flex-wrap items-center gap-3">
        <RegionPicker regions={regions} value={region.code} view="book" />
        <form
          action="/admin/prices"
          className="directory-search mb-0! min-w-0 flex-1 basis-56"
        >
          <input type="hidden" name="view" value="book" />
          <input type="hidden" name="region" value={region.code} />
          <input
            type="search"
            name="search"
            aria-label="Search the price book"
            placeholder="Search foods"
            defaultValue={search}
          />
        </form>
        {!adding && (
          <button
            type="button"
            className="btn-primary btn-sm min-h-11"
            onClick={() => setAdding(true)}
          >
            New price
          </button>
        )}
      </div>
      {adding && (
        <PriceForm
          region={region}
          onDone={() => {
            setAdding(false);
            startTransition(() => router.refresh());
          }}
          onCancel={() => setAdding(false)}
        />
      )}
      {prices.length === 0 ? (
        <EmptyState>
          {search
            ? `No price here matches “${search}”.`
            : `${region.name} has no prices yet.`}
        </EmptyState>
      ) : (
        <ul className="mt-4 border-t border-foreground">
          {prices.map((price) => (
            <li
              key={price.id}
              aria-label={`${price.foodName ?? "Food"}, ${formatMoney(price.price, price.currency)}`}
              className="ledger-row"
            >
              <span className="min-w-0 flex-1">
                <Link
                  href={`/ingredients/${price.foodSlug}`}
                  className="tap inline-flex items-center font-medium break-words underline-offset-4 hover:underline"
                >
                  {price.foodName ?? "Food"}
                </Link>
                <span className="mt-0.5 block text-xs text-muted-foreground">
                  {[
                    price.sourceName,
                    confidenceLabel(price.confidence),
                    formatPriceDate(price.observedAt),
                    price.outOfDate ? "Out of date" : null,
                    price.inForce ? "shown to people" : null,
                  ]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              </span>
              <span className="text-right text-sm tabular-nums">
                <span className="block">
                  {formatMoney(price.price, price.currency)} for{" "}
                  {price.quantity} {price.unit}
                </span>
                {price.pricePerKg != null && (
                  <span className="block text-xs text-muted-foreground">
                    {formatMoney(price.pricePerKg, price.currency)} per kg
                  </span>
                )}
              </span>
              <button
                type="button"
                className="btn-ghost-destructive btn-sm min-h-11"
                aria-label={`Delete the price of ${price.foodName ?? "the food"} from ${formatPriceDate(price.observedAt)}`}
                onClick={() => setDeleting(price)}
              >
                Delete
              </button>
            </li>
          ))}
        </ul>
      )}
      <ConfirmDialog
        open={deleting !== null}
        onClose={() => setDeleting(null)}
        onConfirm={remove}
        title={`Delete this price of ${deleting?.foodName ?? "the food"}?`}
        description="The food then takes its next newest price. This cannot be undone."
        pendingLabel="Deleting…"
        errorFallback="Could not delete the price"
      />
    </section>
  );
}
