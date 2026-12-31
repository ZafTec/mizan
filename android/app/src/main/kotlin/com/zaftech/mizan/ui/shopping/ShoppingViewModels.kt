package com.zaftech.mizan.ui.shopping

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.Mark
import com.zaftech.mizan.ShoppingTicks
import com.zaftech.mizan.api.ChangeShoppingItem
import com.zaftech.mizan.api.ChangeShoppingList
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NewShoppingItem
import com.zaftech.mizan.api.PaidForItem
import com.zaftech.mizan.api.ShoppingBudget
import com.zaftech.mizan.api.ShoppingItem
import com.zaftech.mizan.api.ShoppingList
import com.zaftech.mizan.api.ShoppingListSummary
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.flow.filter
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

class ShoppingListsViewModel(private val api: MizanApi, ticks: ShoppingTicks) : LoadingViewModel<List<ShoppingListSummary>>() {
    private val key = IdempotencyKey<String>()

    private val _made = MutableStateFlow<String?>(null)

    /** The new list, until its page is open. */
    val made: StateFlow<String?> = _made.asStateFlow()

    init {
        // A tick that waited for a connection changes what is left after the person came back here.
        viewModelScope.launch {
            ticks.state.map { it.waiting.isEmpty() }.distinctUntilChanged().drop(1).filter { it }.collect { reload() }
        }
    }

    override suspend fun load() = api.shoppingLists()

    fun create(name: String) = change {
        val id = api.createShoppingList(name, key.of(name))
        key.done()
        _made.value = id
    }

    fun opened() {
        _made.value = null
    }
}

class ShoppingListViewModel(
    private val api: MizanApi,
    private val ticks: ShoppingTicks,
    private val id: String,
) : LoadingViewModel<ShoppingList>() {
    private val planKey = IdempotencyKey<String>()

    init {
        // The prices follow what is ticked, and a refused tick means that the list here is old.
        viewModelScope.launch {
            ticks.state.collect { if (it.waiting.isEmpty() && (it.sent.isNotEmpty() || it.refused != null)) reload() }
        }
    }

    override suspend fun load(): ShoppingList {
        val sent = ticks.state.value.sent
        return api.shoppingList(id).also { ticks.seen(sent) }
    }

    fun tick(item: ShoppingItem) = ticks.mark(item.id, Mark(isChecked = !item.isChecked))

    fun toggleAtHome(item: ShoppingItem) = ticks.mark(item.id, Mark(haveAtHome = !item.haveAtHome))

    fun rename(name: String) = change { api.changeShoppingList(id, ChangeShoppingList(name = name)) }

    fun setBudget(budget: ShoppingBudget) = change { api.changeShoppingList(id, ChangeShoppingList(budget = budget)) }

    fun remove(item: ShoppingItem) = change { api.deleteShoppingItem(item.id) }

    fun clearBasket() = change { api.clearBasket(id) }

    fun updateFromPlan(mealPlanId: String) = change {
        api.updateListFromPlan(mealPlanId, id, planKey.of(mealPlanId))
        planKey.done()
    }

    fun delete() = finish(Next.Close) { api.deleteShoppingList(id) }

    /** The refusal was about this list, so it does not show on the next. */
    override fun onCleared() = ticks.forgetRefusal()
}

data class ItemForm(
    val name: String = "",
    val amount: String = "",
    val unit: String = "",
    val busy: Boolean = false,
    val error: IOException? = null,
    /** The item that was just added; the form is then ready for the next. */
    val added: String? = null,
    val saved: Boolean = false,
) {
    val wrongAmount get() = amount.isNotBlank() && typedAmount(amount) == null
    val canSave get() = name.isNotBlank() && !wrongAmount && !busy
}

/** Without an [item] it adds to the list, one after the other. */
class ShoppingItemViewModel(private val api: MizanApi, private val listId: String, private val item: ShoppingItem?) : ViewModel() {
    private val _state = MutableStateFlow(
        when {
            item == null -> ItemForm()
            item.grams != null -> ItemForm(item.itemName, typed(item.grams), "g")
            else -> ItemForm(item.itemName, typed(item.amount), item.unit.orEmpty())
        },
    )
    val state: StateFlow<ItemForm> = _state.asStateFlow()

    private val key = IdempotencyKey<NewShoppingItem>()

    fun change(form: ItemForm) = _state.update { form }

    fun save() {
        val form = _state.value
        if (!form.canSave) return
        _state.update { it.copy(busy = true, error = null, added = null) }
        viewModelScope.launch {
            try {
                val name = form.name.trim()
                val amount = typedAmount(form.amount)
                val unit = form.unit.trim()
                if (item == null) {
                    val new = NewShoppingItem(name, amount, unit.ifEmpty { null })
                    api.addShoppingItem(listId, new, key.of(new))
                    key.done()
                    _state.update { ItemForm(added = name) }
                } else {
                    // An amount without a unit is a count, so an old unit goes.
                    val newUnit = if (unit.isEmpty() && amount == null) null else unit
                    api.changeShoppingItem(item.id, ChangeShoppingItem(name, amount, newUnit, needsReview = false))
                    _state.update { it.copy(saved = true) }
                }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}

data class PaidForm(
    val price: String,
    /** The person bought another amount than the list says. */
    val other: Boolean = false,
    val quantity: String = "",
    val unit: String = "kg",
    val busy: Boolean = false,
    val error: IOException? = null,
    val saved: Boolean = false,
) {
    /** Null while an amount is missing. */
    fun paid(): PaidForItem? {
        val price = typedAmount(price) ?: return null
        if (!other) return PaidForItem(price)
        return PaidForItem(price, typedAmount(quantity) ?: return null, unit)
    }
}

class PaidViewModel(private val api: MizanApi, private val item: ShoppingItem) : ViewModel() {
    private val _state = MutableStateFlow(PaidForm(typed(item.paidPrice)))
    val state: StateFlow<PaidForm> = _state.asStateFlow()

    fun change(form: PaidForm) = _state.update { form }

    fun save() {
        val paid = _state.value.paid() ?: return
        send { api.payShoppingItem(item.id, paid) }
    }

    fun clear() = send { api.clearShoppingItemPaid(item.id) }

    private fun send(task: suspend () -> Unit) {
        if (_state.value.busy) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                task()
                _state.update { it.copy(saved = true) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}
