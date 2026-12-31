package com.zaftech.mizan.ui

import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import java.math.BigDecimal
import java.math.RoundingMode
import kotlin.math.abs

/**
 * A small box for one number. Nothing typed is null; [planned] shows faintly until then. A key that would
 * not leave a number up to [max] does nothing.
 */
// The number is the caller's and changes from outside too, so the field that keeps its own text does not fit.
@Suppress("DEPRECATION")
@Composable
fun NumberCell(
    value: Double?,
    onChange: (Double?) -> Unit,
    description: String,
    modifier: Modifier = Modifier,
    planned: Double? = null,
    whole: Boolean = false,
    max: Double = 1000.0,
    large: Boolean = false,
) {
    var text by rememberSaveable { mutableStateOf(typed(value)) }
    // Changed by something other than these keys, such as a button beside the box.
    if (abs((typedFigure(text) ?: 0.0) - (value ?: 0.0)) >= 0.01) text = typed(value)
    val ink = MaterialTheme.colorScheme.onSurface
    // A large one stands between its two buttons, which already say that it can change.
    val style = if (large) MaterialTheme.typography.headlineLarge else MaterialTheme.typography.bodyLarge
    val frame = if (large) Modifier else Modifier.border(1.dp, MaterialTheme.colorScheme.outline, MaterialTheme.shapes.small)
    BasicTextField(
        text,
        { next ->
            val number = typedFigure(next)
            val fits = next.isBlank() || (number != null && number <= max && !(whole && next.any { it in ".," }))
            if (fits) {
                text = next.trim()
                onChange(number)
            }
        },
        modifier.semantics { contentDescription = description },
        singleLine = true,
        textStyle = style.copy(color = ink, textAlign = TextAlign.Center),
        cursorBrush = SolidColor(ink),
        keyboardOptions = KeyboardOptions(
            keyboardType = if (whole) KeyboardType.Number else KeyboardType.Decimal,
            imeAction = ImeAction.Next,
        ),
        decorationBox = { field ->
            Box(
                frame
                    .heightIn(min = 48.dp)
                    .padding(horizontal = 8.dp),
                contentAlignment = Alignment.Center,
            ) {
                if (text.isEmpty()) {
                    Text(
                        typed(planned).ifEmpty { "0" },
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        style = style,
                    )
                }
                field()
            }
        },
    )
}

/** A [NumberCell] under its name. */
@Composable
fun NamedNumber(
    name: String,
    value: Double?,
    onChange: (Double?) -> Unit,
    description: String,
    modifier: Modifier = Modifier,
    planned: Double? = null,
    whole: Boolean = false,
    max: Double = 1000.0,
) {
    Column(modifier) {
        MutedText(name, Modifier.padding(bottom = 4.dp))
        NumberCell(value, onChange, description, Modifier.fillMaxWidth(), planned, whole = whole, max = max)
    }
}

/** A typed figure, or null while it is not one. Zero is one, unlike in [typedAmount]. */
internal fun typedFigure(text: String): Double? =
    text.trim().takeIf { it.all { char -> char.isDigit() || char in ".," } }?.replace(',', '.')?.toDoubleOrNull()?.takeIf { it >= 0 && it.isFinite() }

/** As a person would type it, to two places. */
internal fun typed(value: Double?): String =
    value?.let { BigDecimal(it).setScale(2, RoundingMode.HALF_UP).stripTrailingZeros().toPlainString() }.orEmpty()
