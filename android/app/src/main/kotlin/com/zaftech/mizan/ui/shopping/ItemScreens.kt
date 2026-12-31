package com.zaftech.mizan.ui.shopping

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ShoppingItem
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.foods.PriceUnits

@Composable
fun ShoppingItemScreen(form: ItemForm, isNew: Boolean, onBack: () -> Unit, onChange: (ItemForm) -> Unit, onSave: () -> Unit) {
    val name = remember { FocusRequester() }
    // Ready to type, also for the next one.
    LaunchedEffect(form.added) { if (isNew) name.requestFocus() }
    FormPage(
        stringResource(if (isNew) R.string.add_item else R.string.change_item),
        onBack,
        bottom = {
            form.error?.let { ErrorNote(it) }
            form.added?.let {
                MutedText(stringResource(R.string.item_added, it), Modifier.padding(bottom = 8.dp).semantics { liveRegion = LiveRegionMode.Polite })
            }
            PrimaryButton(stringResource(if (isNew) R.string.add_item else R.string.save_changes), onSave, Modifier.fillMaxWidth(), enabled = form.canSave)
        },
    ) {
        OutlinedTextField(
            form.name,
            { onChange(form.copy(name = it.take(LONGEST_NAME))) },
            Modifier.fillMaxWidth().focusRequester(name),
            label = { Text(stringResource(R.string.name)) },
            singleLine = true,
            keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences, imeAction = ImeAction.Next),
        )
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            NumberField(
                form.amount,
                { onChange(form.copy(amount = it)) },
                stringResource(R.string.amount),
                Modifier.weight(1f),
                wrong = if (form.wrongAmount) stringResource(R.string.amount_above_zero) else null,
            )
            OutlinedTextField(
                form.unit,
                { onChange(form.copy(unit = it.take(LONGEST_UNIT))) },
                Modifier.weight(1f),
                label = { Text(stringResource(R.string.unit)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.None, imeAction = ImeAction.Done),
                keyboardActions = KeyboardActions(onDone = { onSave() }),
            )
        }
        MutedText(stringResource(R.string.weight_gets_price))
    }
}

@Composable
fun PaidScreen(
    item: ShoppingItem,
    currency: String,
    form: PaidForm,
    onBack: () -> Unit,
    onChange: (PaidForm) -> Unit,
    onSave: () -> Unit,
    onClear: () -> Unit,
) {
    FormPage(
        stringResource(R.string.paid_for, item.itemName),
        onBack,
        bottom = {
            form.error?.let { ErrorNote(it) }
            PrimaryButton(stringResource(R.string.save_price), onSave, Modifier.fillMaxWidth(), enabled = form.paid() != null && !form.busy)
        },
    ) {
        NumberField(form.price, { onChange(form.copy(price = it)) }, stringResource(R.string.you_paid, currency), Modifier.fillMaxWidth())
        Choices(
            listOf(false, true),
            form.other,
            { stringResource(if (it) R.string.another_amount else R.string.listed_amount) },
            { onChange(form.copy(other = it)) },
        )
        if (form.other) {
            NumberField(form.quantity, { onChange(form.copy(quantity = it)) }, stringResource(R.string.quantity), Modifier.fillMaxWidth())
            Choices(PriceUnits, form.unit, { it }, { onChange(form.copy(unit = it)) }, Modifier.padding(vertical = 4.dp))
        }
        if (item.paidPrice != null) QuietButton(stringResource(R.string.take_back_price), onClear)
    }
}

private const val LONGEST_UNIT = 50
