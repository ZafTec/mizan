package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.workouts.Bars
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.SetKind
import com.zaftech.mizan.workouts.currentSet
import com.zaftech.mizan.workouts.loading
import java.text.NumberFormat

/** From the hardest down, because the hard sets are the ones worth noting. */
private val Efforts = (20 downTo 2).map { it / 2.0 }

/** What a set was for and how hard it was. */
@Composable
fun SetDialog(number: Int, set: DraftSet, onSet: ((DraftSet) -> DraftSet) -> Unit, onRemove: () -> Unit, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = MaterialTheme.shapes.small,
        title = { Text(stringResource(R.string.set_number, number)) },
        text = {
            Column {
                Choice(stringResource(R.string.kind), SetKind.entries, set.kind, { kindName(it) }) { kind -> onSet { it.copy(kind = kind) } }
                if (set.isWarmUp) MutedText(stringResource(R.string.warm_up_hint))
                Choice(stringResource(R.string.effort), Efforts, set.rpe, { measured(it) }) { rpe ->
                    onSet { it.copy(rpe = rpe.takeIf { _ -> it.rpe != rpe }) }
                }
                MutedText(stringResource(R.string.effort_hint))
                QuietButton(stringResource(R.string.remove_set), onRemove, Modifier.padding(top = 8.dp).offset(x = (-12).dp))
            }
        },
        confirmButton = { QuietButton(stringResource(R.string.done), onDismiss) },
    )
}

@Composable
private fun kindName(kind: SetKind) = stringResource(
    when (kind) {
        SetKind.Working -> R.string.set_working
        SetKind.WarmUp -> R.string.set_warm_up
        SetKind.Drop -> R.string.set_drop
        SetKind.Failure -> R.string.set_failure
    },
)

/** What to hang on the bar for the set that comes next. */
@Composable
fun PlatesDialog(exercise: DraftExercise, onBar: (Double) -> Unit, onDismiss: () -> Unit) {
    val total = exercise.currentSet?.weightKg ?: 0.0
    val bar = exercise.barKg ?: Bars.first()
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = MaterialTheme.shapes.small,
        title = { Text(stringResource(R.string.plates_for, plate(total))) },
        text = {
            Column {
                val loading = loading(total, bar)
                Text(
                    when {
                        loading == null -> stringResource(R.string.plates_too_light)
                        loading.side.isEmpty() -> stringResource(R.string.plates_none)
                        else -> loading.side.map { plate(it) }.joinToString(" + ")
                    },
                    style = MaterialTheme.typography.titleLarge,
                )
                if (loading != null && loading.side.isNotEmpty()) MutedText(stringResource(R.string.plates_side))
                if (loading != null && loading.missingKg > 0) MutedText(stringResource(R.string.plates_missing, plate(loading.missingKg)))
                Choice(stringResource(R.string.bar_kg), Bars, bar, { plate(it) }, onBar)
            }
        },
        confirmButton = { QuietButton(stringResource(R.string.done), onDismiss) },
    )
}

/** Plates come in quarters of a kg. */
private fun plate(kg: Double): String = NumberFormat.getNumberInstance().apply { maximumFractionDigits = 2 }.format(kg)
