"use client";

import { useRouter } from "next/navigation";
import {
  useId,
  useState,
  useRef,
  useSyncExternalStore,
  ViewTransition,
} from "react";
import { flushSync } from "react-dom";
import Link from "next/link";
import {
  type ShoppingListItem,
  type ShoppingListDetail,
  getShoppingList,
  toggleShoppingListItem,
  setHaveAtHome,
  clearShoppingListItemPaid,
  addShoppingListItem,
  updateShoppingListItem,
  deleteShoppingListItem,
  clearCheckedItems,
  renameShoppingList,
  deleteShoppingList,
  payShoppingListItem,
  formatAmount,
} from "@/lib/api/shoppingLists";
import { changeList } from "@/components/motion/changeList";
import { appToast } from "@/lib/toast";
import { generateShoppingList } from "@/lib/api/mealPlans";
import { itemCount, formatMoney } from "@/lib/prices/format";
import { useMainButton } from "@/lib/tg/useMainButton";
import { SharedTitle } from "@/components/motion/DirectionalTransition";
import { EmptyState } from "@/components/ui/states";
import { rowMotion } from "@/components/motion/list";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { ItemForm } from "./ShoppingItemForm";
import { RenameForm } from "./RenameForm";
import { ShoppingRow } from "./ShoppingRow";
import { PaidForm, ListMoney } from "./ShoppingMoney";

type Group = { key: string; title: string; items: ShoppingListItem[] };

/** Items by cooking session when the list came from a batch plan, else by category. */
export function groupItems(items: ShoppingListItem[]): Group[] {
  const bySession = items.some((item) => item.prepSessionId);
  const groups = new Map<string, Group>();
  for (const item of [...items].sort((a, b) => a.sortOrder - b.sortOrder)) {
    const key = bySession ? (item.prepSessionId ?? "") : (item.category ?? "");
    const title = bySession
      ? (item.prepSessionTitle ?? "Any time")
      : (item.category ?? "Other");
    const group = groups.get(key) ?? { key, title, items: [] };
    group.items.push(item);
    groups.set(key, group);
  }
  return [...groups.values()];
}

/**
 * One shopping list. Ticks are optimistic and revert only when the API
 * refuses. Every other write reads the list back so counts stay the API's.
 */
function subscribeToNothing() {
  return () => {};
}

export default function ShoppingListView({
  list: initialList,
  embedded = false,
}: {
  list: ShoppingListDetail;
  /**
   * Inside the Telegram Mini App: no way back to the lists, no print or
   * delete, and the plan link opens the plan in the Mini App.
   */
  embedded?: boolean;
}) {
  const router = useRouter();
  const id = useId();
  const [list, setList] = useState(initialList);
  const [renaming, setRenaming] = useState(false);
  // A new empty list opens with the add form ready, so the first thing the
  // page offers is the thing to do (#327).
  const [adding, setAdding] = useState(
    initialList.items.length === 0 && !!initialList.canEdit,
  );
  const [editingId, setEditingId] = useState<string | null>(null);
  const [payingId, setPayingId] = useState<string | null>(null);
  // While on, a tick says "have it at home" and not "in the basket".
  const [checkingHome, setCheckingHome] = useState(false);
  const homeDone = useRef<HTMLButtonElement>(null);
  const homeStart = useRef<HTMLButtonElement>(null);
  const checkHome = (on: boolean) => {
    flushSync(() => setCheckingHome(on));
    // The pressed button is gone, so focus goes to the one that takes it back.
    (on ? homeDone : homeStart).current?.focus({ preventScroll: true });
  };
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [confirmClear, setConfirmClear] = useState(false);
  const [busy, setBusy] = useState(false);
  // Ticks before hydration would be lost; the page says when it listens.
  const hydrated = useSyncExternalStore(
    subscribeToNothing,
    () => true,
    () => false,
  );
  const title = list.name || "Shopping list";
  const atHome = list.items.filter(
    (item) => item.haveAtHome && !item.isChecked,
  );
  const toBuy = list.items.filter(
    (item) => !item.isChecked && (checkingHome || !item.haveAtHome),
  );
  const inBasket = list.items.filter((item) => item.isChecked);
  const checked = inBasket.length;
  // A paid item stays when the basket is cleared, because the budget counts it.
  const clearable = inBasket.filter((item) => item.paidPrice == null).length;
  const total = list.items.length - atHome.length;
  const left = total - checked;

  // Added, removed and cleared items arrive and leave as a list change.
  const reload = async () => {
    const next = await getShoppingList(list.id);
    changeList(() => {
      setList(next);
      router.refresh();
    });
  };

  // What is left to spend moves with every tick, so the money is read back in
  // the background; the tick itself never waits for it.
  const refreshMoney = async () => {
    const { items: _, ...money } = await getShoppingList(list.id);
    setList((current) => ({ ...current, ...money }));
  };

  const mark = async (
    item: ShoppingListItem,
    change: Partial<Pick<ShoppingListItem, "isChecked" | "haveAtHome">>,
    send: () => Promise<void>,
  ) => {
    const apply = (
      values: Partial<Pick<ShoppingListItem, "isChecked" | "haveAtHome">>,
    ) =>
      setList((current) => ({
        ...current,
        items: current.items.map((candidate) =>
          candidate.id === item.id ? { ...candidate, ...values } : candidate,
        ),
      }));
    // A ticked item moves to the basket at the end of the list at once (#228).
    apply(change);
    try {
      await send();
    } catch (error) {
      apply({ isChecked: item.isChecked, haveAtHome: item.haveAtHome });
      appToast.error(error, "Could not update the item");
      return;
    }
    if (list.totalCost != null || list.budget != null)
      await refreshMoney().catch(() => {});
  };

  const toggle = (item: ShoppingListItem) => {
    const next = !item.isChecked;
    return mark(item, { isChecked: next }, () =>
      toggleShoppingListItem(item.id, next),
    );
  };

  const toggleAtHome = (item: ShoppingListItem) => {
    const next = !item.haveAtHome;
    return mark(item, { haveAtHome: next }, () => setHaveAtHome(item.id, next));
  };

  const clearPaid = async (item: ShoppingListItem) => {
    await clearShoppingListItemPaid(item.id);
    setPayingId(null);
    await reload();
  };

  // The API turns a typed amount and unit into what it stores (#224).
  const body = (value: { name: string; amount: string; unit: string }) => ({
    itemName: value.name.trim(),
    amount: value.amount ? Number(value.amount) : null,
    unit: value.unit.trim() || null,
  });

  const add = async (value: { name: string; amount: string; unit: string }) => {
    await addShoppingListItem(list.id, { ...body(value), grams: null });
    appToast.success(`${value.name.trim()} added`);
    setAdding(false);
    await reload();
  };

  const edit = async (
    item: ShoppingListItem,
    value: { name: string; amount: string; unit: string },
  ) => {
    await updateShoppingListItem(item.id, {
      ...body(value),
      unit: value.unit.trim() || (value.amount ? "" : null),
      needsReview: false,
    });
    appToast.success("Item saved");
    setEditingId(null);
    await reload();
  };

  const remove = async (item: ShoppingListItem) => {
    await deleteShoppingListItem(item.id);
    appToast.success(`${item.itemName} removed`);
    setEditingId(null);
    await reload();
  };

  const clearChecked = async () => {
    setBusy(true);
    try {
      const result = await clearCheckedItems(list.id);
      appToast.success(
        `${result.removed} ${result.removed === 1 ? "item" : "items"} cleared`,
      );
      await reload();
    } finally {
      setBusy(false);
    }
  };

  const updateFromPlan = async () => {
    if (!list.mealPlanId) return;
    setBusy(true);
    try {
      const result = await generateShoppingList(list.mealPlanId, {
        replaceListId: list.id,
      });
      appToast.success(`List updated: ${itemCount(result.itemCount)}`);
      await reload();
    } catch (error) {
      appToast.error(error, "Could not update the list");
    } finally {
      setBusy(false);
    }
  };

  // In Telegram, clearing the basket sits on the main button too.
  useMainButton(
    embedded && list.canEdit && clearable > 0
      ? { text: "Clear basket", busy, onClick: () => setConfirmClear(true) }
      : null,
  );

  const rename = async (name: string) => {
    await renameShoppingList(list.id, name);
    setRenaming(false);
    await reload();
  };

  const removeList = async () => {
    await deleteShoppingList(list.id);
    appToast.success(`${title} deleted`);
    router.push("/shopping-lists");
    router.refresh();
  };

  const itemForm = (item: ShoppingListItem) => ({
    name: item.itemName,
    amount:
      item.grams != null
        ? String(item.grams)
        : item.amount != null
          ? String(item.amount)
          : "",
    unit: item.grams != null ? "g" : (item.unit ?? ""),
  });

  const row = (item: ShoppingListItem) =>
    editingId === item.id ? (
      <li>
        <ItemForm
          title={`Edit ${item.itemName}`}
          initial={itemForm(item)}
          onSubmit={(value) => edit(item, value)}
          onCancel={() => setEditingId(null)}
          onRemove={() => remove(item)}
        />
      </li>
    ) : payingId === item.id ? (
      <li>
        <PaidForm
          item={item}
          currency={list.currency}
          onSubmit={async (value) => {
            const paid = await payShoppingListItem(item.id, value);
            appToast.success(
              `Paid ${formatMoney(paid.price, paid.currency)} for ${item.itemName}`,
              paid.message ?? "Your next plans use this price.",
            );
            setPayingId(null);
            await reload();
          }}
          onClear={item.paidPrice != null ? () => clearPaid(item) : undefined}
          onCancel={() => setPayingId(null)}
        />
      </li>
    ) : (
      <ShoppingRow
        id={`${id}-${item.id}`}
        item={item}
        list={list}
        checkingHome={checkingHome && !item.isChecked}
        onToggle={() =>
          void (checkingHome && !item.isChecked
            ? toggleAtHome(item)
            : toggle(item))
        }
        onPay={() => setPayingId(item.id)}
        onEdit={checkingHome ? undefined : () => setEditingId(item.id)}
      />
    );

  return (
    <div
      className="log-page space-y-8"
      data-testid="shopping-list-page"
      data-hydrated={hydrated || undefined}
    >
      <header className="log-page-header block!">
        {!embedded && (
          <p className="text-sm print:hidden">
            <Link href="/shopping-lists" className="text-link">
              Shopping lists
            </Link>
          </p>
        )}
        {renaming ? (
          <RenameForm
            name={list.name ?? ""}
            onSave={rename}
            onCancel={() => setRenaming(false)}
          />
        ) : (
          <SharedTitle name={`list-title-${list.id}`}>
            <h1 className="mt-1">{title}</h1>
          </SharedTitle>
        )}
        <p className="text-muted-foreground mt-2">
          {list.mealPlanName && list.mealPlanId ? (
            <>
              From{" "}
              <Link
                href={
                  embedded
                    ? `/tg/plan?plan=${list.mealPlanSlug || list.mealPlanId}`
                    : `/meal-plan/${list.mealPlanSlug || list.mealPlanId}`
                }
                className="text-link"
              >
                {list.mealPlanName}
              </Link>
              {" · "}
            </>
          ) : null}
          <span className="tabular-nums" data-testid="items-left">
            {left} left of {total}
          </span>
          {atHome.length > 0 && <> · {atHome.length} at home</>}
          {list.needsReviewCount > 0 && (
            <> · {list.needsReviewCount} to check</>
          )}
        </p>
        {list.planChangedSince && list.canEdit && (
          <div
            role="status"
            className="mt-4 flex flex-wrap items-center gap-3 border-l-2 border-warning pl-3 text-sm print:hidden"
            data-testid="plan-changed"
          >
            <span className="min-w-0 flex-1">
              The plan changed after this list was made.
            </span>
            <button
              type="button"
              className="btn-secondary btn-sm min-h-11"
              disabled={busy}
              onClick={() => void updateFromPlan()}
            >
              Update from the plan
            </button>
          </div>
        )}
        {list.canEdit && (toBuy.length > 0 || !embedded) && (
          <div className="mt-4 flex flex-wrap items-center gap-2 print:hidden">
            {toBuy.length > 0 && !checkingHome && (
              <button
                ref={homeStart}
                type="button"
                className="btn-secondary btn-sm min-h-11"
                onClick={() => checkHome(true)}
              >
                Tick what is at home
              </button>
            )}
            {!embedded && (
              <>
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  onClick={() => setRenaming(true)}
                >
                  Rename
                </button>
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  onClick={() => window.print()}
                >
                  Print
                </button>
                <button
                  type="button"
                  className="btn-ghost-destructive btn-sm min-h-11"
                  onClick={() => setConfirmDelete(true)}
                >
                  Delete list
                </button>
              </>
            )}
          </div>
        )}
      </header>

      <ListMoney list={list} onChanged={reload} />

      {total > 0 && !checkingHome && (
        <div
          className="sticky top-0 z-10 -mx-1 border-y border-border bg-background px-1 py-2.5 print:hidden"
          data-testid="check-progress"
        >
          {/* The count changes in place; only the bar moves. */}
          <p
            className="mb-1.5 text-xs font-semibold tabular-nums"
            id={`${id}-progress`}
            aria-live="polite"
          >
            {checked} of {total} checked
          </p>
          <div
            role="progressbar"
            aria-labelledby={`${id}-progress`}
            aria-valuemin={0}
            aria-valuemax={total}
            aria-valuenow={checked}
            className="h-1.5 overflow-hidden rounded-[1px] bg-muted"
          >
            <div
              className="h-full origin-left bg-teal transition-transform duration-slow ease-out"
              style={{ transform: `scaleX(${checked / total})` }}
            />
          </div>
        </div>
      )}

      {checkingHome && (
        <div
          className="sticky top-0 z-10 -mx-1 flex items-center justify-between gap-4 border-y-2 border-foreground bg-muted px-3 py-2.5 print:hidden"
          data-testid="home-mode"
        >
          <p role="status" className="text-sm">
            <span className="block font-semibold">Ticking what is at home</span>
            <span className="text-muted-foreground">
              It stays on the list and costs nothing.
            </span>
          </p>
          <button
            ref={homeDone}
            type="button"
            className="btn-primary btn-sm min-h-11 shrink-0"
            onClick={() => checkHome(false)}
          >
            Done
          </button>
        </div>
      )}

      {list.items.length === 0 && !adding ? (
        <EmptyState>
          Nothing on this list yet.
          {list.canEdit &&
            " Add what to buy, like 2 kg chicken. A weight gets a price."}
        </EmptyState>
      ) : left === 0 && !checkingHome && list.items.length > 0 ? (
        <div data-testid="all-in-basket">
          <EmptyState>
            {checked > 0
              ? "Everything is in the basket."
              : "Everything is at home."}
          </EmptyState>
        </div>
      ) : (
        groupItems(toBuy).map((group, index, groups) => (
          <section key={group.key} aria-label={group.title}>
            {(groups.length > 1 || group.key !== "") && (
              <header className="log-section-header">
                <h2>{group.title}</h2>
                <span className="tabular-nums text-sm text-muted-foreground">
                  {checkingHome
                    ? `${group.items.filter((item) => item.haveAtHome).length} of ${group.items.length} at home`
                    : `${group.items.length} left`}
                </span>
              </header>
            )}
            {groups.length === 1 && group.key === "" && index === 0 && (
              <h2 className="sr-only">To buy</h2>
            )}
            <ul>
              {group.items.map((item) => (
                <ViewTransition key={item.id} {...rowMotion}>
                  {row(item)}
                </ViewTransition>
              ))}
            </ul>
          </section>
        ))
      )}

      {list.canEdit &&
        (adding ? (
          <ItemForm
            title="New item"
            initial={{ name: "", amount: "", unit: "" }}
            onSubmit={add}
            onCancel={() => setAdding(false)}
          />
        ) : (
          <button
            type="button"
            className="btn-secondary min-h-11 w-full sm:w-auto print:hidden"
            onClick={() => setAdding(true)}
          >
            Add item
          </button>
        ))}

      {atHome.length > 0 && !checkingHome && (
        <details className="print:hidden" data-testid="at-home">
          <summary className="log-section-header cursor-pointer list-none">
            <h2>At home</h2>
            <span className="tabular-nums text-sm text-muted-foreground">
              {itemCount(atHome.length)}
            </span>
          </summary>
          <ul>
            {atHome.map((item) => (
              <ViewTransition key={item.id} {...rowMotion}>
                <li className="ledger-row">
                  <span className="min-w-0 flex-1 break-words">
                    {item.itemName}
                  </span>
                  <span className="tabular-nums whitespace-nowrap text-sm text-muted-foreground">
                    {formatAmount(item)}
                  </span>
                  {list.canEdit && (
                    <button
                      type="button"
                      className="btn-ghost btn-sm min-h-11"
                      aria-label={`Buy ${item.itemName} after all`}
                      onClick={() => void toggleAtHome(item)}
                    >
                      Buy it
                    </button>
                  )}
                </li>
              </ViewTransition>
            ))}
          </ul>
        </details>
      )}

      {checked > 0 && (
        <details
          className="print:hidden"
          data-testid="basket"
          open={left === 0}
        >
          <summary className="log-section-header cursor-pointer list-none">
            <h2>In the basket</h2>
            <span className="tabular-nums text-sm text-muted-foreground">
              {itemCount(checked)}
            </span>
          </summary>
          <ul>
            {inBasket.map((item) => (
              <ViewTransition key={item.id} {...rowMotion}>
                {row(item)}
              </ViewTransition>
            ))}
          </ul>
          {list.canEdit && clearable > 0 && (
            <button
              type="button"
              className="btn-ghost btn-sm mt-3 min-h-11"
              disabled={busy}
              onClick={() => setConfirmClear(true)}
            >
              Clear the basket
            </button>
          )}
        </details>
      )}

      <ConfirmDialog
        open={confirmDelete}
        onClose={() => setConfirmDelete(false)}
        onConfirm={removeList}
        title={`Delete ${title}?`}
        description="The list and every item on it are removed. This cannot be undone."
        confirmLabel="Delete list"
        pendingLabel="Deleting…"
        errorFallback="Could not delete the list"
      />
      <ConfirmDialog
        open={confirmClear}
        onClose={() => setConfirmClear(false)}
        onConfirm={clearChecked}
        title="Clear the basket?"
        description={`The ${clearable} ticked ${clearable === 1 ? "item is" : "items are"} removed from this list.${clearable < checked ? " What you entered a price for stays." : ""}`}
        confirmLabel="Clear the basket"
        pendingLabel="Clearing…"
        errorFallback="Could not clear the list"
      />
    </div>
  );
}
