package com.zaftech.mizan.workouts

/** The bars found in a gym, in kg. */
val Bars = listOf(20.0, 15.0, 10.0, 7.5)

private val PlateGrams = listOf(25_000, 20_000, 15_000, 10_000, 5_000, 2_500, 1_250)

/** What to hang on each side of a bar, the heaviest first, and the kg that no pair of plates makes up. */
data class Loading(val side: List<Double>, val missingKg: Double)

/** Null when the bar alone is heavier than [totalKg]. */
fun loading(totalKg: Double, barKg: Double): Loading? {
    // Whole grams: 1.25 kg adds up, but a tenth of a kg does not.
    var left = Math.round((totalKg - barKg) * 1000).toInt()
    if (left < 0) return null
    val side = buildList {
        for (plate in PlateGrams) {
            while (left >= plate * 2) {
                add(plate / 1000.0)
                left -= plate * 2
            }
        }
    }
    return Loading(side, left / 1000.0)
}
