package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.size
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.withTransform
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.ui.theme.ledger

private enum class Part { Chest, Shoulders, Arms, Core, Back, Glutes, Thighs, Hamstrings, Calves }

/** The parts that light up for a muscle group of the catalogue. Balance, or a name of one's own, lights none. */
private val Worked = mapOf(
    "Chest" to setOf(Part.Chest),
    "Back" to setOf(Part.Back),
    "Shoulders" to setOf(Part.Shoulders),
    "Arms" to setOf(Part.Arms),
    "Core" to setOf(Part.Core),
    "Legs" to setOf(Part.Thighs, Part.Hamstrings, Part.Glutes, Part.Calves),
    "Glutes" to setOf(Part.Glutes),
    "Hips" to setOf(Part.Glutes),
    "Hamstrings" to setOf(Part.Hamstrings),
    "Calves" to setOf(Part.Calves),
    "Full Body" to Part.entries.toSet(),
    "Cardio" to Part.entries.toSet(),
)

private class Shape(val part: Part?, val path: Path)

private fun List<Pair<Part?, String>>.shapes() = map { (part, data) -> Shape(part, PathParser().parsePathString(data).toPath()) }

// One half of the body, 100 wide and 218 high; the other half mirrors it.
private val Front = listOf(
    null to "M50 3C56 3 59.5 7.5 59.5 14C59.5 20 55.5 26.5 50 26.5Z",
    null to "M50 27.5C52 27.5 54 26.5 55.5 25L56 32C57 34.5 60 36 64 37.5L50 40Z",
    Part.Chest to "M51 42L64 39.5C69 41 72 45 72.5 50C72 57 67 62 60 62.5C56 62.7 52.5 61 51 58.5Z",
    Part.Shoulders to "M66 38.5C74 37.5 81 41.5 82.5 49C83 53 82.5 56 81.5 58.5C78 56.5 75 53 74 49.5C73 45 70 41 66 38.5Z",
    Part.Arms to "M74.5 54C77 57 79.5 59.5 82 60.5C84.5 66 86 73 85.5 80C84 83.5 80.5 84 78.5 81.5C75.5 74 73.5 64 74.5 54Z",
    Part.Arms to "M79 84.5C81.5 86 84.5 85.5 86.5 83C90 89 92.5 98 93 108L88.5 109.5C84 102 80 94 79 84.5Z",
    null to "M88.5 111L93.5 109.7C96 113 96.5 118 95 123C93 126 90 124.5 89 121Z",
    Part.Core to "M51 62C54 64 57 64.5 60 64.3L60.5 72.5L51 73Z",
    Part.Core to "M51 74.5L60.5 74L60.5 83.5L51 84Z",
    Part.Core to "M51 85.5L60.5 85C60.5 94 57 104 51 110Z",
    Part.Core to "M62 64C66 63 69.5 60.5 72 57.5C72 66 70 74 70 82C70 88 71 92 72 96C68 98 64 101 60.5 104C62.5 97 62 88 62 80Z",
    Part.Thighs to "M72.5 98C76 108 77 122 74.5 136C73.5 143 72 149 70.5 153C67.5 151 66 148 65.5 144C65 130 62 117 58.5 108.5C62.5 104 67.5 100.5 72.5 98Z",
    Part.Thighs to "M57 110C60.5 119 63.5 131 64 144C63.5 149 61.5 152 59 152.5C55 142 51.5 127 51 114Z",
    null to "M59.5 154.5C62 154 64 152 65 150C66.5 152.5 68.5 154.5 70.3 155C70.5 159 70 162 69 164.5C66 166.5 62.5 166.5 60.5 164.5C59.5 161.5 59.2 158 59.5 154.5Z",
    Part.Calves to "M60.5 167C63 168.5 66.5 168.5 69.3 167C72.5 175 72 187 68.5 200L63 200C60.5 189 59 177 60.5 167Z",
    null to "M63 202L68.5 202C70 206 73 210 75 213C74 216 68 216.5 64 215C62 211 62 206 63 202Z",
).shapes()

private val Back = listOf(
    null to "M50 3C56 3 59.5 7.5 59.5 14C59.5 20 55.5 26.5 50 26.5Z",
    Part.Back to "M50 27.5C52 27.5 54 26.5 55.5 25L56 32C58 35 62 36.5 65 38C61.5 42 58 47 56 54C54.5 60 52.5 66 50.6 70L50 70Z",
    Part.Shoulders to "M66 38.5C74 37.5 81 41.5 82.5 49C83 53 82.5 56 81.5 58.5C78 56.5 75 53 74 49.5C73 45 70 41 66 38.5Z",
    Part.Arms to "M74.5 54C77 57 79.5 59.5 82 60.5C84.5 66 86 73 85.5 80C84 83.5 80.5 84 78.5 81.5C75.5 74 73.5 64 74.5 54Z",
    Part.Arms to "M79 84.5C81.5 86 84.5 85.5 86.5 83C90 89 92.5 98 93 108L88.5 109.5C84 102 80 94 79 84.5Z",
    null to "M88.5 111L93.5 109.7C96 113 96.5 118 95 123C93 126 90 124.5 89 121Z",
    Part.Back to "M67 41C70 43 72.5 47 73.3 52C73.3 62 71 72 68.5 80C64 82 58 84 52 90C51.5 82 51.5 76 52.5 70C56 64 57.5 56 60 50C62 46 64.5 43 67 41Z",
    Part.Back to "M68.5 82.5C69 88 70 92 71.5 96C65 95 57 97 51 102L51 94C56 87.5 62 84.5 68.5 82.5Z",
    Part.Glutes to "M51 104.5C57 99 65 97 72 98.5C75.5 105 76 113 73.5 119C67 123.5 57 123.5 51 118.5Z",
    Part.Hamstrings to "M74 121.5C75.5 131 74 143 71 153L65.5 153.5C65 143 64 133 62.5 124.5C67 124.8 71 123.7 74 121.5Z",
    Part.Hamstrings to "M60.5 124.3C62.5 133 63.7 143 63.8 154L59.5 154.5C55.5 144 52 132 51.3 121C54 123 57 124 60.5 124.3Z",
    Part.Calves to "M59.5 157C63 158 67 157.5 70.5 155.5C74.5 165 74 179 69.5 190C67.5 187 66 184 65.3 181C64 185 63 187 62 189C58.5 178 57.5 167 59.5 157Z",
    null to "M62.3 191.5C63.5 189 64.6 187 65.3 185.5C66.3 188 67.8 190.5 69 192L68.5 201L63 201Z",
    null to "M63 203L68.5 203C70 207 70.5 211 69.5 214.5L62.5 214.5C61.8 211 62 207 63 203Z",
).shapes()

private const val WIDTH = 100f
private const val HEIGHT = 218f

/** Front and back of a body, with what an exercise works in the colour of progress. The words beside it name the muscle. */
@Composable
fun MuscleFigure(muscleGroup: String?, modifier: Modifier = Modifier) {
    val worked = Worked[muscleGroup].orEmpty()
    Row(modifier, Arrangement.spacedBy(16.dp)) {
        listOf(Front, Back).forEach { side ->
            BodySide(side, worked, 0f, HEIGHT, Modifier.fillMaxHeight().aspectRatio(WIDTH / HEIGHT))
        }
    }
}

/** The worked muscle close by, for a row. */
@Composable
fun MuscleThumbnail(muscleGroup: String?, size: Dp = 48.dp) {
    val worked = Worked[muscleGroup].orEmpty()
    val behind = worked.isNotEmpty() && Front.none { it.part in worked } || Part.Back in worked && worked.size == 1
    val low = worked.isNotEmpty() && worked.all { it >= Part.Glutes }
    val whole = worked.isEmpty() || worked.size > LEG_PARTS
    when {
        whole -> BodySide(Front, worked, 0f, HEIGHT, Modifier.size(size))
        low -> BodySide(if (behind) Back else Front, worked, HEIGHT - WINDOW, WINDOW, Modifier.size(size))
        else -> BodySide(if (behind) Back else Front, worked, WINDOW_TOP, WINDOW, Modifier.size(size))
    }
}

private const val LEG_PARTS = 4
private const val WINDOW = 118f
private const val WINDOW_TOP = 12f

@Composable
private fun BodySide(shapes: List<Shape>, worked: Set<Part>, top: Float, height: Float, modifier: Modifier) {
    val lit = MaterialTheme.ledger.teal
    val rest = MaterialTheme.ledger.track
    Canvas(modifier) {
        val unit = size.height / height
        clipRect {
            withTransform({
                translate((size.width - WIDTH * unit) / 2, -top * unit)
                scale(unit, unit, Offset.Zero)
            }) {
                val half = { shapes.forEach { drawPath(it.path, if (it.part in worked) lit else rest) } }
                half()
                scale(-1f, 1f, Offset(WIDTH / 2, 0f)) { half() }
            }
        }
    }
}
