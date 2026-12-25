"use client";

import { startTransition, useState, ViewTransition } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  createManualPrice,
  updatePriceAlias,
  type PriceRegionOverview,
  type PriceSourceAlias,
  type UnpricedFood,
} from "@/lib/api/prices";
import {
  formatMoney,
  formatPriceDate,
  formatSize,
  itemCount,
  matchOutcome,
} from "@/lib/prices/format";
import { appToast } from "@/lib/toast";
import MatchForm, { sizeOf } from "./MatchForm";
import PriceForm from "./PriceForm";
import { EmptyState } from "@/components/ui/states";

function uses(food: UnpricedFood): string {
  return [
    food.planUses > 0
      ? `${food.planUses} ${food.planUses === 1 ? "meal" : "meals"} in plans`
      : null,
    food.listUses > 0 ? `${itemCount(food.listUses)} on lists` : null,
  ]
    .filter(Boolean)
    .join(", ");
}

/** The size a product's price is for, when anything says it. */
function productSize(product: PriceSourceAlias): string | null {
  const size = sizeOf(product);
  return (
    formatSize(size.quantity, size.unit) ??
    formatSize(product.lastSeenQuantity, product.lastSeenUnit)
  );
}

/**
 * The foods people plan with that have no price, the most used first, each
 * with its fixes: a product from a shop, what people paid, the price of a food
 * like it, or a price typed in. One press saves the price.
 */
export default function UnpricedFoods({
  foods,
  region,
}: {
  foods: UnpricedFood[];
  region: PriceRegionOverview;
}) {
  const router = useRouter();
  const [busy, setBusy] = useState<string | null>(null);
  const [open, setOpen] = useState<{ foodId: string; form: string } | null>(
    null,
  );

  const refresh = () => {
    setOpen(null);
    startTransition(() => router.refresh());
  };

  const take = async (food: UnpricedFood, product: PriceSourceAlias) => {
    if (!productSize(product)) {
      setOpen({ foodId: food.foodId, form: product.id });
      return;
    }
    setBusy(product.id);
    try {
      const result = await updatePriceAlias(product.id, {
        foodId: food.foodId,
        ...sizeOf(product),
        ignored: false,
      });
      appToast.success(
        matchOutcome(result.price, product.productName, food.foodName),
      );
      refresh();
    } catch (error) {
      appToast.error(error, "Could not match the product");
    } finally {
      setBusy(null);
    }
  };

  const save = async (
    food: UnpricedFood,
    perKg: number,
    confidence: "Observed" | "Estimated",
  ) => {
    setBusy(food.foodId);
    try {
      await createManualPrice({
        foodId: food.foodId,
        regionCode: food.regionCode,
        price: perKg,
        quantity: 1,
        unit: "kg",
        confidence,
      });
      appToast.success(
        `${food.foodName}: ${formatMoney(perKg, food.currency)} per kg saved`,
      );
      refresh();
    } catch (error) {
      appToast.error(error, "Could not save the price");
    } finally {
      setBusy(null);
    }
  };

  if (foods.length === 0)
    return (
      <EmptyState>
        Every food that plans and lists use in {region.name} has a price.
      </EmptyState>
    );

  return (
    <ul>
      {foods.map((food) => {
        const form = open?.foodId === food.foodId ? open.form : null;
        const product = food.products.find((item) => item.id === form);
        return (
          <ViewTransition key={food.foodId} exit="row-exit" default="none">
            <li
              aria-label={food.foodName}
              className="border-b border-border py-3"
            >
              <div className="flex items-start justify-between gap-3">
                <span className="min-w-0">
                  <Link
                    href={`/ingredients/${food.foodSlug}`}
                    className="tap inline-flex items-center font-medium break-words underline-offset-4 hover:underline"
                  >
                    {food.foodName}
                  </Link>
                  <span className="mt-0.5 block text-xs text-muted-foreground tabular-nums">
                    {[
                      uses(food),
                      food.estimatePerKg != null
                        ? `rough estimate ${formatMoney(food.estimatePerKg, food.currency)} per kg`
                        : null,
                      food.outOfDatePerKg != null && food.outOfDateSince
                        ? `out of date: ${formatMoney(food.outOfDatePerKg, food.currency)} per kg from ${formatPriceDate(food.outOfDateSince)}`
                        : null,
                    ]
                      .filter(Boolean)
                      .join(" · ")}
                  </span>
                </span>
                {form !== "price" && (
                  <button
                    type="button"
                    className="btn-ghost btn-sm min-h-11 shrink-0"
                    aria-label={`Enter a price for ${food.foodName}`}
                    onClick={() =>
                      setOpen({ foodId: food.foodId, form: "price" })
                    }
                  >
                    Enter a price
                  </button>
                )}
              </div>
              <ul className="mt-1 flex flex-col">
                {food.products.map((item) => (
                  <Fix
                    key={item.id}
                    title={item.productName}
                    detail={[
                      item.sourceName,
                      item.lastSeenPrice != null
                        ? formatMoney(item.lastSeenPrice, item.currency)
                        : "no price seen",
                      productSize(item) ?? "size not known",
                    ].join(" · ")}
                    href={item.lastSeenUrl}
                    action="Use"
                    label={`Use ${item.productName} for ${food.foodName}`}
                    disabled={busy !== null}
                    onUse={() => take(food, item)}
                  />
                ))}
                {food.paidPerKg != null && (
                  <Fix
                    title="What people paid"
                    detail={`${formatMoney(food.paidPerKg, food.currency)} per kg · ${food.paidByPeople} ${food.paidByPeople === 1 ? "person" : "people"}`}
                    action="Use"
                    label={`Use what people paid for ${food.foodName}`}
                    disabled={busy !== null}
                    onUse={() => save(food, food.paidPerKg!, "Observed")}
                  />
                )}
                {food.similarPerKg != null && (
                  <Fix
                    title={`Same as ${food.similarFoodName}`}
                    detail={`${formatMoney(food.similarPerKg, food.currency)} per kg · saved as a rough estimate`}
                    action="Use"
                    label={`Use the price of ${food.similarFoodName} for ${food.foodName}`}
                    disabled={busy !== null}
                    onUse={() => save(food, food.similarPerKg!, "Estimated")}
                  />
                )}
              </ul>
              {form === "price" && (
                <PriceForm
                  region={region}
                  food={{ id: food.foodId, name: food.foodName }}
                  onDone={refresh}
                  onCancel={() => setOpen(null)}
                />
              )}
              {product && (
                <MatchForm
                  alias={product}
                  food={{ id: food.foodId, name: food.foodName }}
                  onDone={refresh}
                  onCancel={() => setOpen(null)}
                />
              )}
            </li>
          </ViewTransition>
        );
      })}
    </ul>
  );
}

function Fix({
  title,
  detail,
  href,
  action,
  label,
  disabled,
  onUse,
}: {
  title: string;
  detail: string;
  href?: string | null;
  action: string;
  label: string;
  disabled: boolean;
  onUse: () => void;
}) {
  return (
    <li className="flex items-center justify-between gap-3 border-l-2 border-border py-1.5 pl-3">
      <span className="min-w-0 text-sm">
        <span className="block break-words">
          {href ? (
            <a
              href={href}
              target="_blank"
              rel="noreferrer"
              className="tap inline-flex items-center underline-offset-4 hover:underline"
            >
              {title}
            </a>
          ) : (
            title
          )}
        </span>
        <span className="block text-xs text-muted-foreground tabular-nums">
          {detail}
        </span>
      </span>
      <button
        type="button"
        className="btn-secondary btn-sm min-h-11 shrink-0"
        aria-label={label}
        disabled={disabled}
        onClick={onUse}
      >
        {action}
      </button>
    </li>
  );
}
