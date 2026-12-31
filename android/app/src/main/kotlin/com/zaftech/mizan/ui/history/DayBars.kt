package com.zaftech.mizan.ui.history

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.dateText
import java.time.LocalDate

/**
 * A bar for each day from [start] to [end], and a dashed line at the [target]. A day without a bar has
 * nothing logged. The figures are in the text beside it, which [description] says for a screen reader.
 */
@Composable
fun DayBars(
    values: Map<LocalDate, Double>,
    start: LocalDate,
    end: LocalDate,
    target: Double?,
    color: Color,
    description: String,
    modifier: Modifier = Modifier,
) {
    val ink = MaterialTheme.colorScheme.onBackground
    Column(modifier.fillMaxWidth().clearAndSetSemantics { contentDescription = description }) {
        Canvas(Modifier.fillMaxWidth().height(96.dp)) {
            val most = maxOf(values.values.maxOrNull() ?: 0.0, target ?: 0.0).takeIf { it > 0 } ?: return@Canvas
            val step = size.width / (end.toEpochDay() - start.toEpochDay() + 1)
            val gap = minOf(step * 0.25f, 4.dp.toPx())
            values.forEach { (day, value) ->
                val tall = (value / most).toFloat() * size.height
                drawRect(
                    color,
                    Offset((day.toEpochDay() - start.toEpochDay()) * step + gap / 2, size.height - tall),
                    Size(step - gap, tall),
                )
            }
            if (target != null) {
                val y = size.height * (1 - target / most).toFloat()
                val dash = PathEffect.dashPathEffect(floatArrayOf(4.dp.toPx(), 4.dp.toPx()))
                drawLine(ink, Offset(0f, y), Offset(size.width, y), 1.dp.toPx(), pathEffect = dash)
            }
        }
        HairRule()
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.SpaceBetween) {
            MutedText(dateText(start, "dMMM"))
            MutedText(dateText(end, "dMMM"))
        }
    }
}
