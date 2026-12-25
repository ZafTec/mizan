import Link from "next/link";
import { ChevronRight } from "lucide-react";
import { listShoppingListsServer } from "@/lib/api/shoppingLists.server";
import type { ShoppingListSummary } from "@/lib/api/shoppingLists";
import NewListButton from "@/components/planning/NewListButton";
import { logger } from "@/lib/logger";
import { slugOf } from "@/lib/slug";
import { serverApi } from "@/lib/api.server";
import type { PriceRegion } from "@/lib/api/prices";
import { ErrorNote } from "@/components/ui/states";

const log = logger.createModuleLogger("shopping-lists-page");

export const dynamic = "force-dynamic";
export const metadata = { title: "Shopping lists · Mizan" };

const when = (iso: string) =>
  new Date(iso).toLocaleDateString(undefined, {
    day: "numeric",
    month: "short",
  });

/** The region whose prices cost the lists, by name; null when it cannot be read. */
async function priceRegionName(): Promise<string | null> {
  try {
    const [profile, regions] = await Promise.all([
      serverApi<{ priceRegionCode?: string | null }>("/api/Users/me"),
      serverApi<PriceRegion[]>("/api/Prices/regions"),
    ]);
    const code = profile.priceRegionCode ?? "ET-AA";
    return regions.find((region) => region.code === code)?.name ?? code;
  } catch (error) {
    log.error("Failed to load the price region", {
      error: error instanceof Error ? error.message : String(error),
    });
    return null;
  }
}

export default async function ShoppingListsPage() {
  let lists: ShoppingListSummary[] = [];
  let failed = false;
  const region = await priceRegionName();
  try {
    lists = (await listShoppingListsServer(100)).items.sort((a, b) =>
      b.createdAt.localeCompare(a.createdAt),
    );
  } catch (error) {
    log.error("Failed to load shopping lists", {
      error: error instanceof Error ? error.message : String(error),
    });
    failed = true;
  }
  const open = lists.reduce(
    (sum, list) => sum + (list.totalItems - list.checkedItems),
    0,
  );
  return (
    <div className="log-page space-y-8" data-testid="shopping-lists-page">
      <header className="log-page-header block!">
        <h1>Shopping lists</h1>
        <p className="text-muted-foreground mt-2">
          What your plans need you to buy.
          {region && (
            <>
              {" "}
              Prices come from {region}.{" "}
              <Link href="/profile/settings#day" className="text-link">
                Change region
              </Link>
            </>
          )}
        </p>
      </header>
      {failed ? (
        <ErrorNote className="py-9">Your lists could not be loaded.</ErrorNote>
      ) : (
        <>
          {lists.length > 0 && (
            <section aria-label="List summary" className="facts-strip">
              <div>
                <p className="text-sm text-muted-foreground">Lists</p>
                <p className="tabular-nums nutrition-value">{lists.length}</p>
              </div>
              <div>
                <p className="text-sm text-muted-foreground">Left to buy</p>
                <p className="tabular-nums nutrition-value">{open}</p>
              </div>
              <div>
                <p className="text-sm text-muted-foreground">To check</p>
                <p className="tabular-nums nutrition-value">
                  {lists.reduce((sum, list) => sum + list.needsReviewCount, 0)}
                </p>
              </div>
            </section>
          )}
          {lists.length === 0 ? null : (
            <ul>
              {lists.map((list) => (
                <li key={list.id}>
                  <Link
                    href={`/shopping-lists/${slugOf(list)}`}
                    className="ledger-row transition-colors hover:bg-muted"
                  >
                    <span className="min-w-0 flex-1">
                      <span className="block font-medium">
                        {list.name || "Shopping list"}
                      </span>
                      <span className="mt-0.5 block text-sm text-muted-foreground">
                        {list.mealPlanId
                          ? `From a plan · ${when(list.generatedAt ?? list.createdAt)}`
                          : when(list.createdAt)}
                        {list.householdId ? " · household" : ""}
                      </span>
                    </span>
                    <span className="tabular-nums whitespace-nowrap text-sm text-muted-foreground">
                      <span className="text-base font-semibold text-foreground">
                        {list.totalItems - list.checkedItems}
                      </span>{" "}
                      left of {list.totalItems}
                    </span>
                    <ChevronRight
                      aria-hidden="true"
                      size={17}
                      strokeWidth={1.7}
                      className="text-muted-foreground"
                    />
                  </Link>
                </li>
              ))}
            </ul>
          )}
          {/* The two ways to make a list, said where the person makes one (#327). */}
          <section
            aria-labelledby="new-list-title"
            className="grid gap-6 border-t border-border pt-6 md:grid-cols-2"
          >
            <h2 id="new-list-title" className="sr-only">
              Make a list
            </h2>
            <div className="space-y-3">
              <p className="font-medium">From a meal plan</p>
              <p className="text-sm text-muted-foreground">
                Open a plan and press Make shopping list. Mizan adds up every
                recipe for the plan&apos;s days, in grams, and prices each line.
                Update it from the plan after a change; your ticks stay.
              </p>
              <Link
                href="/meal-plan"
                className="btn-primary min-h-11 w-full sm:w-auto"
              >
                Open meal plans
              </Link>
            </div>
            <div className="space-y-3">
              <p className="font-medium">By hand</p>
              <p className="text-sm text-muted-foreground">
                Start an empty list and type what to buy, like 2 kg chicken. A
                weight gets a price; other amounts stay as you typed them.
              </p>
              <NewListButton />
            </div>
          </section>
        </>
      )}
    </div>
  );
}
