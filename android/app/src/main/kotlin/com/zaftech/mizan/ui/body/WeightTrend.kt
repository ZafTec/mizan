package com.zaftech.mizan.ui.body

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
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.measured
import java.time.LocalDate

data class Weighed(val day: LocalDate, val kg: Double)

/**
 * The weight over time, between its highest and lowest value. Days stand as far apart as they were, so
 * a gap in the record shows as one. [weights] are oldest first, at least two, one a day.
 */
@Composable
fun WeightTrend(weights: List<Weighed>, modifier: Modifier = Modifier) {
    val first = weights.first()
    val last = weights.last()
    val highest = weights.maxOf { it.kg }
    val lowest = weights.minOf { it.kg }
    val ink = MaterialTheme.colorScheme.onBackground
    val description = stringResource(
        R.string.weight_trend,
        stringResource(R.string.kg, measured(first.kg)), dateText(first.day, "dMMMy"),
        stringResource(R.string.kg, measured(last.kg)), dateText(last.day, "dMMMy"),
    )

    Column(modifier.fillMaxWidth().clearAndSetSemantics { contentDescription = description }) {
        MutedText(stringResource(R.string.kg, measured(highest)))
        HairRule()
        Canvas(Modifier.fillMaxWidth().height(120.dp).padding(horizontal = 4.dp, vertical = 8.dp)) {
            val days = (last.day.toEpochDay() - first.day.toEpochDay()).toFloat()
            val points = weights.map { (day, kg) ->
                Offset(
                    x = (day.toEpochDay() - first.day.toEpochDay()) / days * size.width,
                    y = if (highest > lowest) ((highest - kg) / (highest - lowest)).toFloat() * size.height else size.height / 2,
                )
            }
            val line = Path().apply {
                moveTo(points.first().x, points.first().y)
                points.drop(1).forEach { lineTo(it.x, it.y) }
            }
            drawPath(line, ink, style = Stroke(2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
            drawCircle(ink, 4.dp.toPx(), points.last())
        }
        HairRule()
        if (highest > lowest) MutedText(stringResource(R.string.kg, measured(lowest)))
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.SpaceBetween) {
            MutedText(dateText(first.day, "dMMMy"))
            MutedText(dateText(last.day, "dMMMy"))
        }
    }
}
