package com.zaftech.mizan

import com.zaftech.mizan.api.ChangeShoppingItem
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewShoppingItem
import com.zaftech.mizan.api.NewShoppingList
import com.zaftech.mizan.api.PaidForItem
import com.zaftech.mizan.api.ShoppingItem
import com.zaftech.mizan.api.ShoppingList
import com.zaftech.mizan.api.ShoppingListPage
import com.zaftech.mizan.api.ShoppingListSummary
import okhttp3.HttpUrl

/** The shopping lists of the API. What it says about money is fixed, because the app only shows it. */
class FakeShopping {
    @Volatile
    var offline = false

    /** Takes ticks but loses the answers to the next reads of a list. */
    @Volatile
    var lostReads = 0

    /** The item is gone, as when another person of the household removed it. */
    @Volatile
    var refuses: String? = null

    private val lists = linkedMapOf(
        "week" to ShoppingList(
            id = "week",
            name = "This week",
            canEdit = true,
            currency = "ETB",
            totalCost = 480.0,
            costConfidence = "Reported",
            remainingCostToBuy = 480.0,
            expectedTotal = 480.0,
            budget = 600.0,
            budgetCurrency = "ETB",
            budgetLeft = 120.0,
            budgetShare = 0.8,
            items = listOf(
                ShoppingItem("lentils", "Red lentils", category = "Dry goods", sortOrder = 1, amountText = "500 g", cost = 90.0),
                ShoppingItem("onions", "Onions", category = "Vegetables", sortOrder = 2, amountText = "1 kg", cost = 60.0),
            ),
        ),
    )

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/ShoppingLists").takeIf { it != url.encodedPath } ?: return null
        val parts = path.split('/').filter { it.isNotEmpty() }
        if (offline) return 503 to "{}"
        return when {
            parts.isEmpty() && method == "GET" -> 200 to MizanJson.encodeToString(ShoppingListPage(lists.values.map(::summary)))
            parts.isEmpty() && method == "POST" -> {
                val id = "list-${lists.size}"
                lists[id] = ShoppingList(id, MizanJson.decodeFromString<NewShoppingList>(body).name, canEdit = true, currency = "ETB")
                200 to "\"$id\""
            }
            parts[0] == "items" -> item(method, parts, body)
            method == "GET" && lostReads > 0 -> {
                lostReads--
                503 to "{}"
            }
            method == "GET" -> lists[parts[0]]?.let { 200 to MizanJson.encodeToString(it) } ?: (404 to "{}")
            method == "DELETE" -> {
                lists.remove(parts[0])
                200 to "{}"
            }
            method == "POST" && parts[1] == "items" -> {
                val new = MizanJson.decodeFromString<NewShoppingItem>(body)
                val list = lists.getValue(parts[0])
                val item = ShoppingItem("item-${list.items.size}", new.itemName, new.amount, new.unit, sortOrder = 9)
                lists[parts[0]] = list.copy(items = list.items + item)
                200 to "\"${item.id}\""
            }
            method == "POST" && parts[1] == "clear-checked" -> {
                val list = lists.getValue(parts[0])
                lists[parts[0]] = list.copy(items = list.items.filterNot { it.isChecked && it.paidPrice == null })
                200 to """{"removed":1}"""
            }
            else -> null
        }
    }

    private fun item(method: String, parts: List<String>, body: String): Pair<Int, String> {
        val id = parts[1]
        if (id == refuses) return 404 to """{"error":"This item is not on the list any more.","errorCode":"not_found"}"""
        lists.replaceAll { _, list -> list.copy(remainingCostToBuy = list.remainingCostToBuy?.minus(90)) }
        when {
            parts.size == 3 && method == "PUT" -> {
                val paid = MizanJson.decodeFromString<PaidForItem>(body)
                change(id) { it.copy(isChecked = true, haveAtHome = false, paidPrice = paid.price, paidCurrency = "ETB") }
            }
            parts.size == 3 -> change(id) { it.copy(paidPrice = null, paidCurrency = null) }
            method == "PUT" -> {
                val new = MizanJson.decodeFromString<ChangeShoppingItem>(body)
                change(id) {
                    it.copy(
                        itemName = new.itemName ?: it.itemName,
                        isChecked = new.isChecked ?: it.isChecked,
                        haveAtHome = new.haveAtHome ?: it.haveAtHome,
                    )
                }
            }
            else -> lists.replaceAll { _, list -> list.copy(items = list.items.filterNot { it.id == id }) }
        }
        return 200 to "{}"
    }

    private fun change(id: String, change: (ShoppingItem) -> ShoppingItem) =
        lists.replaceAll { _, list -> list.copy(items = list.items.map { if (it.id == id) change(it) else it }) }

    private fun summary(list: ShoppingList) = ShoppingListSummary(
        list.id, list.name, totalItems = list.items.size, checkedItems = list.items.count { it.isChecked }, createdAt = "2026-12-30T08:00:00Z",
    )
}
