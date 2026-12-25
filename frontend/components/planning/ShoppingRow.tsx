"use client";

import { Pencil } from "lucide-react";
import {
  formatAmount,
  type ShoppingListDetail,
  type ShoppingListItem,
} from "@/lib/api/shoppingLists";
import { formatMoney } from "@/lib/prices/format";

/** One thing to buy: its tick, its amount, and its price, what was paid, or why it has no price. */
export function ShoppingRow({
  id,
  item,
  list,
  checkingHome,
  onToggle,
  onPay,
  onEdit,
}: {
  id: string;
  item: ShoppingListItem;
  list: Pick<ShoppingListDetail, "canEdit" | "currency" | "totalCost">;
  /** The tick says "have it at home" and not "in the basket". */
  checkingHome: boolean;
  onToggle: () => void;
  onPay: () => void;
  onEdit?: () => void;
}) {
  return (
    <li className="ledger-row" data-testid="shopping-item">
      {/* Fitts: the tick is a 44px target, not the 20px box it draws. */}
      <label
        className={`-my-1 -ml-3 grid size-11 shrink-0 place-items-center ${list.canEdit ? "cursor-pointer" : ""}`}
      >
        <input
          type="checkbox"
          id={id}
          checked={checkingHome ? item.haveAtHome : item.isChecked}
          disabled={!list.canEdit}
          onChange={onToggle}
          aria-label={checkingHome ? `${item.itemName} is at home` : undefined}
          className={`h-5 w-5 ${checkingHome ? "accent-foreground" : "accent-teal"}`}
        />
      </label>
      <label
        htmlFor={id}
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
          <span className="block text-xs font-semibold" data-testid="item-home">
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
          onClick={onPay}
        >
          {item.paidPrice != null ? "Change" : "Paid"}
        </button>
      )}
      {list.canEdit && onEdit && (
        <button
          type="button"
          className="icon-button shrink-0 print:hidden"
          aria-label={`Edit ${item.itemName}`}
          onClick={onEdit}
        >
          <Pencil aria-hidden="true" size={16} strokeWidth={1.7} />
        </button>
      )}
    </li>
  );
}
