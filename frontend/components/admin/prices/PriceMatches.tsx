"use client";

import { startTransition, useState, ViewTransition } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  acceptClearPriceMatches,
  MATCH_STATUSES,
  undoPriceMatch,
  updatePriceAlias,
  type MatchStatus,
  type PriceSourceAlias,
} from "@/lib/api/prices";
import type { FoodChoice } from "@/lib/planning/rules";
import {
  formatMoney,
  formatPriceDate,
  formatSize,
  matchOutcome,
} from "@/lib/prices/format";
import { appToast } from "@/lib/toast";
import MatchForm, { sizeOf } from "./MatchForm";
import { EmptyState } from "@/components/ui/states";

const LABELS: Record<MatchStatus, string> = {
  waiting: "Waiting",
  auto: "Matched by Mizan",
  matched: "Matched by hand",
  ignored: "Ignored",
};
const EMPTY: Record<MatchStatus, string> = {
  waiting: "No product waits for a food.",
  auto: "Mizan has not matched a product by itself yet.",
  matched: "Nobody has matched a product by hand yet.",
  ignored: "No product is ignored.",
};

/**
 * Products a shop listed and the food each one is. Pressing a food matches
 * the product and saves its price at once; matches whose names leave no doubt
 * are made without a person, and every match can be undone.
 */
export default function PriceMatches({
  aliases,
  status,
  search,
}: {
  aliases: PriceSourceAlias[];
  status: MatchStatus;
  search: string;
}) {
  const router = useRouter();
  const [busy, setBusy] = useState<string | null>(null);
  const [form, setForm] = useState<{ id: string; food?: FoodChoice } | null>(
    null,
  );

  // Only the product that was changed closes its form: one opened on another
  // product while the change was being saved stays as it is.
  const refresh = (changed: string) => {
    setForm((open) => (open?.id === changed ? null : open));
    startTransition(() => router.refresh());
  };

  const run = async (
    key: string,
    fallback: string,
    work: () => Promise<void>,
  ) => {
    setBusy(key);
    try {
      await work();
      refresh(key);
    } catch (error) {
      appToast.error(error, fallback);
    } finally {
      setBusy(null);
    }
  };

  const undo = (alias: PriceSourceAlias) =>
    run(alias.id, "Could not undo the match", async () => {
      await undoPriceMatch(alias.id);
      appToast.success(`${alias.productName} waits for a food again`);
    });

  const match = (alias: PriceSourceAlias, food: FoodChoice) =>
    run(alias.id, "Could not match the product", async () => {
      const result = await updatePriceAlias(alias.id, {
        foodId: food.id,
        ...sizeOf(alias),
        ignored: false,
      });
      appToast.undoable(
        matchOutcome(result.price, alias.productName, food.name),
        () => void undo(alias),
      );
    });

  const ignore = (alias: PriceSourceAlias) =>
    run(alias.id, "Could not ignore the product", async () => {
      await updatePriceAlias(alias.id, {
        foodId: null,
        quantity: null,
        unit: null,
        ignored: true,
      });
      appToast.undoable(`${alias.productName} ignored`, () => void undo(alias));
    });

  const acceptClear = () =>
    run("clear", "Could not match the products", async () => {
      const result = await acceptClearPriceMatches();
      appToast.success(
        result.matched === 0
          ? "No waiting product has a clear match"
          : `${result.matched} matched, ${result.pricesSaved} ${result.pricesSaved === 1 ? "price" : "prices"} saved, ${result.stillWaiting} still waiting`,
      );
    });

  return (
    <section aria-label="Products to match">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <nav aria-label="Match status" className="flex flex-wrap gap-1">
          {MATCH_STATUSES.map((value) => (
            <Link
              key={value}
              href={`/admin/prices?view=match${value === "waiting" ? "" : `&status=${value}`}`}
              scroll={false}
              aria-current={value === status ? "page" : undefined}
              className="inline-flex min-h-11 items-center rounded-[3px] border border-border px-3 text-sm text-muted-foreground transition-colors duration-instant hover:text-foreground aria-[current=page]:border-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground"
            >
              {LABELS[value]}
            </Link>
          ))}
        </nav>
        {status === "waiting" && aliases.length > 0 && (
          <button
            type="button"
            className="btn-primary btn-sm min-h-11"
            disabled={busy !== null}
            onClick={acceptClear}
          >
            {busy === "clear" ? "Matching…" : "Accept the clear matches"}
          </button>
        )}
      </div>

      <form action="/admin/prices" className="directory-search mt-4 mb-0!">
        <input type="hidden" name="view" value="match" />
        <input type="hidden" name="status" value={status} />
        <input
          type="search"
          name="search"
          aria-label="Search products"
          placeholder="Search products"
          defaultValue={search}
        />
      </form>

      {aliases.length === 0 ? (
        <EmptyState>
          {search ? `No product here matches “${search}”.` : EMPTY[status]}
        </EmptyState>
      ) : (
        <ul className="mt-4 border-t border-foreground">
          {/* Only the row that leaves fades. A row that takes part in a view
              transition cannot be pressed until it ends, so the others don't. */}
          {aliases.map((alias) => (
            <ViewTransition key={alias.id} exit="row-exit" default="none">
              <li
                aria-label={alias.productName}
                className="border-b border-border py-3"
              >
                <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
                  <span className="min-w-0 flex-1 basis-64">
                    <span className="block font-medium break-words">
                      {alias.lastSeenUrl ? (
                        <a
                          href={alias.lastSeenUrl}
                          target="_blank"
                          rel="noreferrer"
                          className="tap inline-flex items-center underline-offset-4 hover:underline"
                        >
                          {alias.productName}
                        </a>
                      ) : (
                        alias.productName
                      )}
                    </span>
                    <span className="mt-0.5 block text-xs text-muted-foreground tabular-nums">
                      {[
                        alias.sourceName,
                        alias.lastSeenPrice != null
                          ? formatMoney(alias.lastSeenPrice, alias.currency)
                          : null,
                        formatSize(sizeOf(alias).quantity, sizeOf(alias).unit),
                        alias.lastSeenAt
                          ? `seen ${formatPriceDate(alias.lastSeenAt)}`
                          : null,
                      ]
                        .filter(Boolean)
                        .join(" · ")}
                    </span>
                    {alias.foodName && (
                      <span className="mt-1 block text-sm">
                        {alias.foodName}
                        <span className="text-muted-foreground">
                          {alias.priceSaved
                            ? " · price saved"
                            : " · no price saved yet"}
                        </span>
                      </span>
                    )}
                  </span>
                  <span className="flex flex-wrap items-center gap-1.5">
                    {status === "waiting" ? (
                      <>
                        {alias.candidates.map((food) => (
                          <button
                            key={food.foodId}
                            type="button"
                            className="btn-secondary btn-sm min-h-11 max-w-full text-left whitespace-normal"
                            aria-label={`Use ${food.foodName} for ${alias.productName}`}
                            disabled={busy !== null}
                            onClick={() =>
                              match(alias, {
                                id: food.foodId,
                                name: food.foodName,
                              })
                            }
                          >
                            Use {food.foodName}
                          </button>
                        ))}
                        <button
                          type="button"
                          className="btn-ghost btn-sm min-h-11"
                          aria-label={`${alias.candidates.length > 0 ? "Another food" : "Choose a food"} for ${alias.productName}`}
                          aria-expanded={form?.id === alias.id}
                          onClick={() =>
                            setForm(
                              form?.id === alias.id ? null : { id: alias.id },
                            )
                          }
                        >
                          {alias.candidates.length > 0
                            ? "Another food"
                            : "Choose a food"}
                        </button>
                        <button
                          type="button"
                          className="btn-ghost btn-sm min-h-11"
                          aria-label={`Not a food: ${alias.productName}`}
                          disabled={busy !== null}
                          onClick={() => ignore(alias)}
                        >
                          Not a food
                        </button>
                      </>
                    ) : (
                      <>
                        {alias.foodId && (
                          <button
                            type="button"
                            className="btn-ghost btn-sm min-h-11"
                            aria-label={`Change ${alias.productName}`}
                            onClick={() =>
                              setForm({
                                id: alias.id,
                                food: {
                                  id: alias.foodId!,
                                  name: alias.foodName ?? "Food",
                                },
                              })
                            }
                          >
                            {alias.priceSaved ? "Change" : "Set the size"}
                          </button>
                        )}
                        <button
                          type="button"
                          className="btn-secondary btn-sm min-h-11"
                          aria-label={`Undo ${alias.productName}`}
                          disabled={busy !== null}
                          onClick={() => undo(alias)}
                        >
                          Undo
                        </button>
                      </>
                    )}
                  </span>
                </div>
                {form?.id === alias.id && (
                  <MatchForm
                    alias={alias}
                    food={form.food}
                    onDone={() => refresh(alias.id)}
                    onCancel={() => setForm(null)}
                  />
                )}
              </li>
            </ViewTransition>
          ))}
        </ul>
      )}
    </section>
  );
}
