package com.zaftech.mizan.ui.body

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.measured

enum class MeasureUnit(@param:StringRes val value: Int, @param:StringRes val field: Int) {
    Kilograms(R.string.kg, R.string.field_kg),
    Centimetres(R.string.cm, R.string.field_cm),
    Percent(R.string.percent, R.string.field_percent),
}

/** What can be measured, in the order the web app lists it. */
enum class Metric(@param:StringRes val label: Int, val unit: MeasureUnit, val of: (Measurement) -> Double?) {
    Weight(R.string.weight, MeasureUnit.Kilograms, Measurement::weightKg),
    BodyFat(R.string.body_fat, MeasureUnit.Percent, Measurement::bodyFatPercentage),
    MuscleMass(R.string.muscle_mass, MeasureUnit.Kilograms, Measurement::muscleMassKg),
    Waist(R.string.waist, MeasureUnit.Centimetres, Measurement::waistCm),
    Hips(R.string.hips, MeasureUnit.Centimetres, Measurement::hipsCm),
    Chest(R.string.chest, MeasureUnit.Centimetres, Measurement::chestCm),
    LeftArm(R.string.left_arm, MeasureUnit.Centimetres, Measurement::leftArmCm),
    RightArm(R.string.right_arm, MeasureUnit.Centimetres, Measurement::rightArmCm),
    LeftThigh(R.string.left_thigh, MeasureUnit.Centimetres, Measurement::leftThighCm),
    RightThigh(R.string.right_thigh, MeasureUnit.Centimetres, Measurement::rightThighCm),
}

/** Everything but the weight, which stands on its own beside the date. */
@Composable
fun MeasurementDetails(measurement: Measurement, modifier: Modifier = Modifier) {
    val others = Metric.entries.filter { it != Metric.Weight }.mapNotNull { metric ->
        metric.of(measurement)?.let { value ->
            stringResource(R.string.named_value, stringResource(metric.label), stringResource(metric.unit.value, measured(value)))
        }
    }
    Column(modifier) {
        if (others.isNotEmpty()) MutedText(others.joinToString(" · "))
        measurement.notes?.let { MutedText(it, Modifier.padding(top = 2.dp)) }
    }
}
