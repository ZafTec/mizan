package com.zaftech.mizan.ui.shopping

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ShoppingListSummary
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.dateText
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeParseException

@Composable
fun ShoppingListsScreen(
    state: Loaded<List<ShoppingListSummary>>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onList: (ShoppingListSummary) -> Unit,
    onCreate: (String) -> Unit,
) {
    var naming by rememberSaveable { mutableStateOf(false) }
    LoadedPage(
        stringResource(R.string.shopping_lists),
        state,
        onBack,
        onRefresh,
        bottom = { PrimaryButton(stringResource(R.string.new_list), { naming = true }, Modifier.fillMaxWidth(), enabled = !state.loading) },
    ) { lists ->
        if (lists.isEmpty()) item("none") { MutedText(stringResource(R.string.no_shopping_lists)) }
        items(lists, key = ShoppingListSummary::id) { list ->
            LinkRow(
                list.name ?: stringResource(R.string.shopping_list),
                listOfNotNull(
                    if (list.mealPlanId != null) stringResource(R.string.from_a_plan) else null,
                    dayOf(list.createdAt)?.let { dateText(it, "EEEdMMM") },
                    if (list.householdId != null) stringResource(R.string.household) else null,
                ).joinToString(" · "),
                { onList(list) },
                trailing = (list.totalItems - list.checkedItems).let { pluralStringResource(R.plurals.left_of, it, it, list.totalItems) },
            )
        }
    }
    if (naming) {
        NameDialog("", stringResource(R.string.new_list), stringResource(R.string.create_list), { naming = false }) {
            naming = false
            onCreate(it)
        }
    }
}

@Composable
internal fun NameDialog(name: String, title: String, confirm: String, onDismiss: () -> Unit, onName: (String) -> Unit) {
    var typed by rememberSaveable { mutableStateOf(name) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(title, style = MaterialTheme.typography.titleLarge) },
        text = {
            OutlinedTextField(typed, { typed = it.take(LONGEST_NAME) }, label = { Text(stringResource(R.string.name)) }, singleLine = true)
        },
        confirmButton = { TextButton({ onName(typed.trim()) }, enabled = typed.isNotBlank()) { Text(confirm) } },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
        shape = MaterialTheme.shapes.small,
    )
}

private fun dayOf(time: String): LocalDate? = try {
    Instant.parse(time).atZone(ZoneId.systemDefault()).toLocalDate()
} catch (_: DateTimeParseException) {
    null
}

internal const val LONGEST_NAME = 255
