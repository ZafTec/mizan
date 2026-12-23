"use client";

import {
  useEffect,
  useId,
  useRef,
  useState,
  useSyncExternalStore,
  ViewTransition,
} from "react";
import { flushSync } from "react-dom";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Pencil } from "lucide-react";
import { generateShoppingList } from "@/lib/api/mealPlans";
import {
  addShoppingListItem,
  clearCheckedItems,
  clearShoppingListItemPaid,
  deleteShoppingList,
  deleteShoppingListItem,
  formatAmount,
  getShoppingList,
  payShoppingListItem,
  renameShoppingList,
  setHaveAtHome,
  toggleShoppingListItem,
  updateShoppingListItem,
  type ShoppingListDetail,
  type ShoppingListItem,
} from "@/lib/api/shoppingLists";
import { formatMoney, itemCount } from "@/lib/prices/format";
import { appToast, getErrorMessage } from "@/lib/toast";
import { useMainButton } from "@/lib/tg/useMainButton";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { SharedTitle } from "@/components/motion/DirectionalTransition";
import { rowMotion } from "@/components/motion/list";
import { changeList } from "@/components/motion/changeList";

import { ListMoney, PaidForm } from "./ShoppingMoney";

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

function ItemForm({
  initial,
  title,
  onSubmit,
  onCancel,
  onRemove,
}: {
  initial: { name: string; amount: string; unit: string };
  title: string;
  onSubmit: (value: {
    name: string;
    amount: string;
    unit: string;
  }) => Promise<void>;
  onCancel: () => void;
  /** Editing an item: removing it is part of the form, not a button on every row (#227). */
  onRemove?: () => Promise<void>;
}) {
  const id = useId();
  const [value, setValue] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  return (
    <form
      aria-label={title}
      className="flex flex-wrap items-end gap-3 border-b border-border py-4"
      onSubmit={async (event) => {
        event.preventDefault();
        if (!value.name.trim()) {
          setError("Name the item.");
          return;
        }
        if (value.amount && !(Number(value.amount) > 0)) {
          setError("Amount must be above zero.");
          return;
        }
        setBusy(true);
        setError(null);
        try {
          await onSubmit(value);
        } catch (caught) {
          setError(getErrorMessage(caught, "Could not save the item"));
          setBusy(false);
        }
      }}
    >
      <div className="min-w-0 flex-1 basis-40">
        <label htmlFor={`${id}-name`} className="label">
          Item
        </label>
        <input
          id={`${id}-name`}
          type="text"
          className="input w-full"
          value={value.name}
          onChange={(event) => setValue({ ...value, name: event.target.value })}
          placeholder="Tomatoes"
        />
      </div>
      <div className="w-24">
        <label htmlFor={`${id}-amount`} className="label">
          Amount
        </label>
        <input
          id={`${id}-amount`}
          type="number"
          inputMode="decimal"
          min={0}
          step="any"
          className="input tabular-nums w-full"
          value={value.amount}
          onChange={(event) =>
            setValue({ ...value, amount: event.target.value })
          }
        />
      </div>
      <div className="w-24">
        <label htmlFor={`${id}-unit`} className="label">
          Unit
        </label>
        <input
          id={`${id}-unit`}
          type="text"
          className="input w-full"
          value={value.unit}
          onChange={(event) => setValue({ ...value, unit: event.target.value })}
          placeholder="g, kg, lb, pieces"
        />
      </div>
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save item
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
        {onRemove && (
          <button
            type="button"
            className="btn-ghost-destructive btn-sm min-h-11"
            disabled={busy}
            onClick={async () => {
              setBusy(true);
              try {
                await onRemove();
              } catch (caught) {
                setError(getErrorMessage(caught, "Could not remove the item"));
                setBusy(false);
              }
            }}
          >
            Remove
          </button>
        )}
      </div>
      {error && (
        <p role="alert" className="input-error basis-full text-sm">
          {error}
        </p>
      )}
    </form>
  );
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
  const [name, setName] = useState(initialList.name ?? "");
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

  const rename = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    setBusy(true);
    try {
      await renameShoppingList(list.id, name.trim());
      setRenaming(false);
      await reload();
    } catch (error) {
      appToast.error(error, "Could not rename the list");
    } finally {
      setBusy(false);
    }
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
      <li className="ledger-row" data-testid="shopping-item">
        {/* Fitts: the tick is a 44px target, not the 20px box it draws. */}
        <label
          className={`-my-1 -ml-3 grid size-11 shrink-0 place-items-center ${list.canEdit ? "cursor-pointer" : ""}`}
        >
          <input
            type="checkbox"
            id={`${id}-${item.id}`}
            checked={
              checkingHome && !item.isChecked ? item.haveAtHome : item.isChecked
            }
            disabled={!list.canEdit}
            onChange={() =>
              void (checkingHome && !item.isChecked
                ? toggleAtHome(item)
                : toggle(item))
            }
            aria-label={
              checkingHome && !item.isChecked
                ? `${item.itemName} is at home`
                : undefined
            }
            className={`h-5 w-5 ${checkingHome && !item.isChecked ? "accent-foreground" : "accent-brand-700"}`}
          />
        </label>
        <label
          htmlFor={`${id}-${item.id}`}
          className={`min-w-0 flex-1 cursor-pointer break-words transition-colors duration-fast ease-out ${item.isChecked ? "text-muted-foreground line-through" : ""}`}
        >
          {item.itemName}
          {!item.isChecked && item.reviewReason && (
            <span
              className="mt-0.5 block text-xs text-muted-foreground no-underline"
              data-testid="item-note"
            >
              {item.reviewReason}
            </span>
          )}
        </label>
        <span
          className={`tabular-nums whitespace-nowrap text-right text-sm transition-colors duration-fast ease-out ${item.isChecked ? "text-muted-foreground" : ""}`}
        >
          {formatAmount(item)}
          {item.paidPrice != null ? (
            <span className="block text-xs" data-testid="item-paid">
              paid{" "}
              {formatMoney(item.paidPrice, item.paidCurrency ?? list.currency)}
            </span>
          ) : item.haveAtHome ? (
            <span
              className="block text-xs font-semibold"
              data-testid="item-home"
            >
              At home
            </span>
          ) : item.cost != null ? (
            <span
              className="block text-xs text-muted-foreground"
              data-testid="item-cost"
            >
              {item.costBasis === "pack" &&
              item.packs != null &&
              item.costToBuy != null ? (
                <>
                  {item.packs} {item.packs === 1 ? "pack" : "packs"},{" "}
                  {formatMoney(item.costToBuy, list.currency)}
                  <span className="sr-only">
                    , {formatMoney(item.cost, list.currency)} of it used
                  </span>
                </>
              ) : (
                formatMoney(item.cost, list.currency)
              )}
            </span>
          ) : (
            list.totalCost != null &&
            item.unpricedReason && (
              <span
                className="block text-xs text-muted-foreground"
                title={item.unpricedReason}
              >
                No price
              </span>
            )
          )}
        </span>
        {list.canEdit && item.isChecked && (
          <button
            type="button"
            className="btn-ghost btn-sm min-h-11 shrink-0 px-2! print:hidden"
            aria-label={
              item.paidPrice != null
                ? `Change what you paid for ${item.itemName}`
                : `Enter what you paid for ${item.itemName}`
            }
            onClick={() => setPayingId(item.id)}
          >
            {item.paidPrice != null ? "Change" : "Paid"}
          </button>
        )}
        {list.canEdit && !checkingHome && (
          <button
            type="button"
            className="icon-button shrink-0 print:hidden"
            aria-label={`Edit ${item.itemName}`}
            onClick={() => setEditingId(item.id)}
          >
            <Pencil aria-hidden="true" size={16} strokeWidth={1.7} />
          </button>
        )}
      </li>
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
          <form onSubmit={rename} className="mt-1 flex flex-wrap gap-2">
            <label htmlFor={`${id}-rename`} className="sr-only">
              List name
            </label>
            <input
              id={`${id}-rename`}
              type="text"
              className="input min-w-0 flex-1"
              value={name}
              onChange={(event) => setName(event.target.value)}
              autoFocus
            />
            <button
              type="submit"
              className="btn-primary btn-sm"
              disabled={busy}
            >
              Save name
            </button>
            <button
              type="button"
              className="btn-ghost btn-sm"
              onClick={() => {
                setRenaming(false);
                setName(list.name ?? "");
              }}
            >
              Cancel
            </button>
          </form>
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
            className="mt-4 flex flex-wrap items-center gap-3 border-l-2 border-tuscan-sun-700 pl-3 text-sm print:hidden dark:border-tuscan-sun-400"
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
              className="h-full origin-left bg-chart-1 transition-transform duration-slow ease-out"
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
        <p className="log-empty">
          Nothing on this list yet.
          {list.canEdit &&
            " Add what to buy, like 2 kg chicken. A weight gets a price."}
        </p>
      ) : left === 0 && !checkingHome && list.items.length > 0 ? (
        <p className="log-empty" data-testid="all-in-basket">
          {checked > 0
            ? "Everything is in the basket."
            : "Everything is at home."}
        </p>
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
