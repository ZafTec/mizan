package com.zaftech.mizan.ui

import android.text.format.DateFormat
import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.DocumentException
import com.zaftech.mizan.PhotoException
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.AssistantUnavailableException
import com.zaftech.mizan.auth.GoogleUnavailableException
import com.zaftech.mizan.auth.NoGoogleAccountException
import com.zaftech.mizan.auth.SignInException
import com.zaftech.mizan.auth.SignedOutException
import com.zaftech.mizan.ui.theme.ledger
import java.io.IOException
import java.math.RoundingMode
import java.text.NumberFormat
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter

val ScreenPadding = 20.dp

private val MinTarget = Modifier.heightIn(min = 48.dp)

@Composable
fun PrimaryButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    Button(onClick, modifier.then(MinTarget), enabled = enabled, shape = MaterialTheme.shapes.small) { Text(text) }
}

@Composable
fun SecondaryButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    OutlinedButton(onClick, modifier.then(MinTarget), enabled = enabled, shape = MaterialTheme.shapes.small) { Text(text) }
}

@Composable
fun QuietButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    TextButton(onClick, modifier.then(MinTarget), enabled, shape = MaterialTheme.shapes.small) { Text(text) }
}

/** A line icon that is a button. A screen reader hears [description]. */
@Composable
fun IconAction(
    @DrawableRes icon: Int,
    description: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
) {
    IconButton(onClick, modifier.size(48.dp), enabled) {
        Icon(painterResource(icon), description, Modifier.size(24.dp))
    }
}

/** Moves an [IconAction] at the end of a row, so that its drawing and not its empty edge lines up with the page. */
fun Modifier.atEdge() = offset(x = 12.dp)

/** Lines up the words of a quiet button with the text above it. */
fun Modifier.atStart() = offset(x = (-12).dp)

/** The shape of a list that is still loading, so that the page does not jump when it arrives. */
@Composable
fun LoadingRows(modifier: Modifier = Modifier) {
    val loading = stringResource(R.string.loading)
    Column(modifier.semantics { contentDescription = loading }) {
        listOf(0.55f, 0.7f, 0.4f).forEach { width ->
            HairRule()
            Column(Modifier.height(64.dp), verticalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterVertically)) {
                Box(Modifier.fillMaxWidth(width).height(12.dp).background(MaterialTheme.ledger.track, MaterialTheme.shapes.small))
                Box(Modifier.fillMaxWidth(width / 2).height(10.dp).background(MaterialTheme.ledger.track, MaterialTheme.shapes.small))
            }
        }
    }
}

@Composable
fun SectionHeader(title: String, modifier: Modifier = Modifier, trailing: @Composable RowScope.() -> Unit = {}) {
    Row(
        modifier.heightIn(min = 48.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(title, Modifier.weight(1f).semantics { heading() }, style = MaterialTheme.typography.titleLarge)
        trailing()
    }
}

@Composable
fun Rule(modifier: Modifier = Modifier) = HorizontalDivider(modifier, color = MaterialTheme.colorScheme.outlineVariant)

@Composable
fun HairRule(modifier: Modifier = Modifier) = HorizontalDivider(modifier, color = MaterialTheme.ledger.hair)

@Composable
fun MutedText(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
}

/** A failure, read out when it appears, with a way to try again where there is one. */
@Composable
fun ErrorNote(
    error: IOException,
    modifier: Modifier = Modifier,
    text: String = errorText(error),
    onRetry: (() -> Unit)? = null,
) {
    Column(modifier.padding(vertical = 8.dp)) {
        Text(
            text,
            Modifier.semantics { liveRegion = LiveRegionMode.Polite },
            color = MaterialTheme.colorScheme.error,
            style = MaterialTheme.typography.bodyMedium,
        )
        if (onRetry != null) SecondaryButton(stringResource(R.string.retry), onRetry, Modifier.padding(top = 8.dp))
    }
}

@Composable
fun errorText(error: IOException): String = when (error) {
    is ApiException -> error.detail ?: stringResource(R.string.error_server, error.status)
    is GoogleUnavailableException -> stringResource(R.string.error_google_unavailable)
    is NoGoogleAccountException -> stringResource(R.string.error_no_google_account)
    is AssistantUnavailableException -> stringResource(R.string.error_assistant)
    is PhotoException -> stringResource(R.string.error_photo)
    is DocumentException -> stringResource(R.string.error_document)
    is SignInException, is SignedOutException -> stringResource(R.string.error_sign_in)
    else -> stringResource(R.string.error_offline)
}

@Composable
fun RemoveDialog(
    title: String,
    body: String,
    onConfirm: () -> Unit,
    onDismiss: () -> Unit,
    confirm: String = stringResource(R.string.remove),
    dismiss: String = stringResource(R.string.cancel),
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(title, style = MaterialTheme.typography.titleLarge) },
        text = { Text(body) },
        confirmButton = {
            TextButton(onConfirm) { Text(confirm, color = MaterialTheme.colorScheme.error) }
        },
        dismissButton = { TextButton(onDismiss) { Text(dismiss) } },
    )
}

/** [wrong] says what is wrong with the typed text, if anything is. */
@Composable
fun NumberField(text: String, onChange: (String) -> Unit, label: String, modifier: Modifier = Modifier, wrong: String? = null) {
    OutlinedTextField(
        text,
        onChange,
        modifier,
        label = { Text(label) },
        isError = wrong != null,
        supportingText = wrong?.let { { Text(it) } },
        singleLine = true,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal, imeAction = ImeAction.Next),
    )
}

@Composable
fun Heading(@StringRes name: Int) = Column {
    Rule(Modifier.padding(top = 24.dp))
    SectionHeader(stringResource(name))
}

@Composable
fun optional(@StringRes label: Int): String = stringResource(R.string.optional_field, stringResource(label))

/** A field for words, as wide as the page. */
@Composable
fun Words(
    text: String,
    onChange: (String) -> Unit,
    label: String,
    modifier: Modifier = Modifier,
    singleLine: Boolean = false,
    hint: String? = null,
    keyboard: KeyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
) = OutlinedTextField(
    text,
    onChange,
    modifier.fillMaxWidth(),
    label = { Text(label) },
    supportingText = hint?.let { { Text(it) } },
    singleLine = singleLine,
    keyboardOptions = keyboard,
)

/** Picks a day. The picker counts in days of UTC, whatever the phone's time zone. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DateDialog(date: LocalDate, onDismiss: () -> Unit, onDate: (LocalDate) -> Unit) {
    val picker = rememberDatePickerState(date.atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli())
    DatePickerDialog(
        onDismissRequest = onDismiss,
        confirmButton = {
            QuietButton(stringResource(R.string.choose), {
                onDismiss()
                picker.selectedDateMillis?.let { onDate(Instant.ofEpochMilli(it).atZone(ZoneOffset.UTC).toLocalDate()) }
            })
        },
        dismissButton = { QuietButton(stringResource(R.string.cancel), onDismiss) },
    ) { DatePicker(picker) }
}

/** One choice of a few, in a row that scrolls when it is too long. */
@Composable
fun <T> Choices(options: List<T>, selected: T?, name: @Composable (T) -> String, onSelect: (T) -> Unit, modifier: Modifier = Modifier) =
    Chips(options, { it == selected }, name, onSelect, modifier)

/** Options in a row that scrolls when it is too long, any number of which are [chosen]. */
@Composable
fun <T> Chips(
    options: List<T>,
    chosen: (T) -> Boolean,
    name: @Composable (T) -> String,
    onSelect: (T) -> Unit,
    modifier: Modifier = Modifier,
) {
    Row(Modifier.horizontalScroll(rememberScrollState()).then(modifier), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        options.forEach { option ->
            FilterChip(
                selected = chosen(option),
                onClick = { onSelect(option) },
                label = { Text(name(option)) },
                shape = MaterialTheme.shapes.small,
                colors = FilterChipDefaults.filterChipColors(
                    selectedContainerColor = MaterialTheme.colorScheme.primary,
                    selectedLabelColor = MaterialTheme.colorScheme.onPrimary,
                ),
            )
        }
    }
}

/** A name with a line under it, that does something. The chevron is for one that [opens] a page. */
@Composable
fun LinkRow(
    name: String,
    detail: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    trailing: String? = null,
    opens: Boolean = true,
) {
    Column(modifier.fillMaxWidth().clickable(onClick = onClick)) {
        HairRule()
        Row(
            Modifier.heightIn(min = 48.dp).padding(vertical = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(name, style = MaterialTheme.typography.labelLarge)
                if (detail.isNotEmpty()) MutedText(detail)
            }
            if (trailing != null) Text(trailing, style = MaterialTheme.typography.labelLarge)
            if (opens) {
                Icon(
                    painterResource(R.drawable.ic_chevron_right),
                    null,
                    Modifier.size(20.dp),
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
    }
}

/** How far a figure is towards its target. The text beside it says the same, so it has no label. */
@Composable
fun Bar(value: Double, target: Double, color: Color, modifier: Modifier = Modifier, height: Dp = 4.dp) {
    val share = if (target > 0) (value / target).coerceIn(0.0, 1.0).toFloat() else 0f
    Box(modifier.fillMaxWidth().height(height).background(MaterialTheme.ledger.track)) {
        Box(Modifier.fillMaxWidth(share).fillMaxHeight().background(color))
    }
}

/** Whether the page saves a change. A menu waits for it: what it offers would be lost. */
val LocalChanging = compositionLocalOf { false }

/** The rest of what can be done with [name], behind three dots. */
@Composable
fun Options(
    name: String,
    modifier: Modifier = Modifier,
    content: @Composable (option: @Composable (Int, () -> Unit) -> Unit) -> Unit,
) {
    var open by remember { mutableStateOf(false) }
    Box(modifier) {
        IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.options_for, name), { open = true }, enabled = !LocalChanging.current)
        DropdownMenu(open, { open = false }) {
            content { text, onClick ->
                DropdownMenuItem({ Text(stringResource(text)) }, {
                    open = false
                    onClick()
                })
            }
        }
    }
}

/** Grams of one macro, against its target when it has one. */
@Composable
fun Macro(name: String, grams: Double, target: Double?, color: Color, modifier: Modifier) {
    Column(modifier.semantics(mergeDescendants = true) {}) {
        MutedText(name)
        Text(
            if (target != null) {
                stringResource(R.string.grams_of_target, figure(grams), figure(target))
            } else {
                stringResource(R.string.grams, figure(grams))
            },
            style = MaterialTheme.typography.labelLarge,
        )
        if (target != null) Bar(grams, target, color, Modifier.padding(top = 6.dp))
    }
}

/** A figure for reading: whole, with the locale's separators. */
fun figure(value: Number): String = NumberFormat.getIntegerInstance().format(value)

/** A measured figure, to one decimal place where it has one. */
fun measured(value: Double): String =
    NumberFormat.getNumberInstance().apply {
        maximumFractionDigits = 1
        roundingMode = RoundingMode.HALF_UP
    }.format(value)

/** "ETB 1,250.50", as the website writes it. */
fun money(amount: Double, currency: String): String =
    currency + " " + NumberFormat.getNumberInstance().apply {
        minimumFractionDigits = 2
        maximumFractionDigits = 2
    }.format(amount)

/** A typed amount, or null while it is not one. A comma is a decimal mark on many keyboards. */
fun typedAmount(text: String): Double? =
    text.trim().replace(',', '.').toDoubleOrNull()?.takeIf { it > 0 && it.isFinite() }

/** The date in the person's own order. [parts] names what to show, such as "EEEdMMM". */
@Composable
fun dateText(date: LocalDate, parts: String): String {
    val locale = LocalConfiguration.current.locales[0]
    return remember(date, parts, locale) {
        date.format(DateTimeFormatter.ofPattern(DateFormat.getBestDateTimePattern(locale, parts), locale))
    }
}

@Composable
fun dayName(date: LocalDate, today: LocalDate): String = when (date) {
    today -> stringResource(R.string.today)
    today.minusDays(1) -> stringResource(R.string.yesterday)
    today.plusDays(1) -> stringResource(R.string.tomorrow)
    else -> dateText(date, "EEEdMMM")
}

@Composable
fun mealName(mealType: String): String = when (mealType.uppercase()) {
    "BREAKFAST" -> stringResource(R.string.breakfast)
    "LUNCH" -> stringResource(R.string.lunch)
    "DINNER" -> stringResource(R.string.dinner)
    "SNACK" -> stringResource(R.string.snack)
    "DRINK" -> stringResource(R.string.drink)
    else -> stringResource(R.string.meal)
}
