import { clientApi } from "@/lib/api.client";
import type { components } from "@/types/api.generated";

/**
 * Browser calls for shopping lists and their items. Types come from the
 * generated OpenAPI document. Every write carries an Idempotency-Key, so a
 * retry in a shop aisle with poor signal replays the first answer instead of
 * adding an item twice.
 */
type Schemas = components["schemas"];

function idempotent(): Record<string, string> {
  return { "Idempotency-Key": crypto.randomUUID() };
}

export type ShoppingListSummary = Schemas["ShoppingListSummaryDto"];
export type ShoppingListDetail = Schemas["ShoppingListDetailDto"];
export type ShoppingListItem = Schemas["ShoppingListItemDto"];
export type ShoppingListPage = Schemas["ShoppingListSummaryDtoPagedResult"];
export type AddShoppingListItemRequest = Schemas["AddShoppingListItemRequest"];
export type UpdateShoppingListItemRequest =
  Schemas["UpdateShoppingListItemRequest"];
export type ClearCheckedResult = Schemas["ClearCheckedResult"];
export type ShoppingBudgetRequest = Schemas["ShoppingBudgetRequest"];
export type ShoppingItemPaidResult = Schemas["ShoppingItemPaidResult"];
export type PayShoppingListItemRequest = Schemas["PayShoppingListItemRequest"];

export const listShoppingLists = (pageSize = 50) =>
  clientApi<ShoppingListPage>(`/api/ShoppingLists?PageSize=${pageSize}`);

export const getShoppingList = (id: string) =>
  clientApi<ShoppingListDetail>(`/api/ShoppingLists/${encodeURIComponent(id)}`);

/** Answers with the new list's id. */
export const createShoppingList = (
  body: Schemas["CreateShoppingListRequest"],
) =>
  clientApi<string>("/api/ShoppingLists", {
    method: "POST",
    body,
    headers: idempotent(),
  });

export const renameShoppingList = (id: string, name: string) =>
  clientApi<void>(`/api/ShoppingLists/${id}`, {
    method: "PUT",
    body: { name } satisfies Schemas["UpdateShoppingListRequest"],
    headers: idempotent(),
  });

/** The list's own budget: an amount, the plan's again (`fromPlan`), or none. */
export const setShoppingListBudget = (
  id: string,
  budget: ShoppingBudgetRequest,
) =>
  clientApi<void>(`/api/ShoppingLists/${id}`, {
    method: "PUT",
    body: { budget } satisfies Schemas["UpdateShoppingListRequest"],
    headers: idempotent(),
  });

export const deleteShoppingList = (id: string) =>
  clientApi<void>(`/api/ShoppingLists/${id}`, {
    method: "DELETE",
    headers: idempotent(),
  });

/** Answers with the new item's id. */
export const addShoppingListItem = (
  listId: string,
  body: AddShoppingListItemRequest,
) =>
  clientApi<string>(`/api/ShoppingLists/${listId}/items`, {
    method: "POST",
    body,
    headers: idempotent(),
  });

export const updateShoppingListItem = (
  itemId: string,
  body: UpdateShoppingListItemRequest,
) =>
  clientApi<void>(`/api/ShoppingLists/items/${itemId}`, {
    method: "PUT",
    body,
    headers: idempotent(),
  });

export const deleteShoppingListItem = (itemId: string) =>
  clientApi<void>(`/api/ShoppingLists/items/${itemId}`, {
    method: "DELETE",
    headers: idempotent(),
  });

export const toggleShoppingListItem = (itemId: string, isChecked: boolean) =>
  clientApi<void>(`/api/ShoppingLists/items/${itemId}/toggle`, {
    method: "PATCH",
    body: { isChecked } satisfies Schemas["ToggleShoppingListItemRequest"],
    headers: idempotent(),
  });

/** An item the kitchen already has: it stays on the list and costs nothing. */
export const setHaveAtHome = (itemId: string, haveAtHome: boolean) =>
  clientApi<void>(`/api/ShoppingLists/items/${itemId}`, {
    method: "PUT",
    body: { haveAtHome } satisfies Partial<UpdateShoppingListItemRequest>,
    headers: idempotent(),
  });

/** What was paid; ticks the item and prices its food for the person's next plans. */
export const payShoppingListItem = (
  itemId: string,
  body: PayShoppingListItemRequest,
) =>
  clientApi<ShoppingItemPaidResult>(`/api/ShoppingLists/items/${itemId}/paid`, {
    method: "PUT",
    body,
    headers: idempotent(),
  });

export const clearShoppingListItemPaid = (itemId: string) =>
  clientApi<void>(`/api/ShoppingLists/items/${itemId}/paid`, {
    method: "DELETE",
    headers: idempotent(),
  });

export const clearCheckedItems = (listId: string) =>
  clientApi<ClearCheckedResult>(`/api/ShoppingLists/${listId}/clear-checked`, {
    method: "POST",
    headers: idempotent(),
  });

/**
 * The amount as the API wrote it ("850 g", "1.4 kg", "12 oz" in a US region),
 * or the raw figures for an answer from before the API wrote one.
 */
export function formatAmount(item: ShoppingListItem): string {
  if (item.amountText) return item.amountText;
  if (item.grams != null) return `${Math.round(item.grams)} g`;
  if (item.amount != null)
    return `${item.amount.toLocaleString()}${item.unit ? ` ${item.unit}` : ""}`;
  return item.unit ?? "";
}
