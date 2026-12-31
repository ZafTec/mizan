package com.zaftech.mizan.ui.theme

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.sp

/** Roles of DESIGN.md that Material has no name for. */
@Immutable
data class LedgerColors(
    val teal: Color,
    val carbs: Color,
    val fat: Color,
    val hair: Color,
    /** The part of a bar or a body drawing that is not filled. */
    val track: Color,
)

private val LocalLedgerColors = staticCompositionLocalOf<LedgerColors> { error("MizanTheme is missing") }

val MaterialTheme.ledger: LedgerColors
    @Composable get() = LocalLedgerColors.current

// The OKLCH tokens in DESIGN.md's front matter, converted to sRGB.
private val Light = lightColorScheme(
    background = Color(0xFFFBFAF7),
    onBackground = Color(0xFF1A1815),
    surface = Color(0xFFFBFAF7),
    onSurface = Color(0xFF1A1815),
    surfaceVariant = Color(0xFFF4F2EC),
    onSurfaceVariant = Color(0xFF55514A),
    surfaceContainer = Color(0xFFFBFAF7),
    surfaceContainerHigh = Color(0xFFFBFAF7),
    surfaceContainerHighest = Color(0xFFF4F2EC),
    primary = Color(0xFF1A1815),
    onPrimary = Color(0xFFFBFAF7),
    primaryContainer = Color(0xFF1A1815),
    onPrimaryContainer = Color(0xFFFBFAF7),
    tertiaryContainer = Color(0xFF1A1815),
    onTertiaryContainer = Color(0xFFFBFAF7),
    secondaryContainer = Color(0xFFEDE9E0),
    onSecondaryContainer = Color(0xFF3A3730),
    error = Color(0xFFA33A2B),
    outline = Color(0xFFD6D1C6),
    outlineVariant = Color(0xFFE3DFD6),
    scrim = Color(0xFF11100D),
)

private val Dark = darkColorScheme(
    background = Color(0xFF11100D),
    onBackground = Color(0xFFF2F0EB),
    surface = Color(0xFF11100D),
    onSurface = Color(0xFFF2F0EB),
    surfaceVariant = Color(0xFF191714),
    onSurfaceVariant = Color(0xFFB8B2A4),
    surfaceContainer = Color(0xFF1A1815),
    surfaceContainerHigh = Color(0xFF1A1815),
    surfaceContainerHighest = Color(0xFF191714),
    primary = Color(0xFFF2F0EB),
    onPrimary = Color(0xFF11100D),
    primaryContainer = Color(0xFFF2F0EB),
    onPrimaryContainer = Color(0xFF11100D),
    tertiaryContainer = Color(0xFFF2F0EB),
    onTertiaryContainer = Color(0xFF11100D),
    secondaryContainer = Color(0xFF1A1815),
    onSecondaryContainer = Color(0xFFF2F0EB),
    error = Color(0xFFE88171),
    outline = Color(0xFF55514A),
    outlineVariant = Color(0xFF312D27),
    scrim = Color(0xFF000000),
)

private val LightLedger = LedgerColors(
    teal = Color(0xFF1E6F68),
    carbs = Color(0xFF8A5E17),
    fat = Color(0xFFAA5132),
    hair = Color(0xFFEDE9E0),
    track = Color(0xFFEDE9E0),
)

private val DarkLedger = LedgerColors(
    teal = Color(0xFF63C9BE),
    carbs = Color(0xFFD6A253),
    fat = Color(0xFFDE8960),
    hair = Color(0xFF25221E),
    track = Color(0xFF55514A),
)

private const val TABULAR = "tnum"

private val Type = Typography(
    headlineLarge = TextStyle(
        fontSize = 34.sp, lineHeight = 39.sp, fontWeight = FontWeight.SemiBold,
        letterSpacing = (-0.022).em, fontFeatureSettings = TABULAR,
    ),
    titleLarge = TextStyle(fontSize = 20.sp, lineHeight = 26.sp, fontWeight = FontWeight.SemiBold, fontFeatureSettings = TABULAR),
    // Material's text fields use bodyLarge.
    bodyLarge = TextStyle(fontSize = 16.sp, lineHeight = 24.sp, fontFeatureSettings = TABULAR),
    bodyMedium = TextStyle(fontSize = 14.sp, lineHeight = 20.sp, fontFeatureSettings = TABULAR),
    labelLarge = TextStyle(fontSize = 14.sp, lineHeight = 20.sp, fontWeight = FontWeight.Medium, fontFeatureSettings = TABULAR),
)

private val Corner = RoundedCornerShape(3.dp)
private val Corners = Shapes(extraSmall = Corner, small = Corner, medium = Corner, large = Corner, extraLarge = Corner)

/** Whether the theme that shows is the dark one, which need not be the phone's. */
val LocalDark = staticCompositionLocalOf { false }

@Composable
fun MizanTheme(dark: Boolean = isSystemInDarkTheme(), content: @Composable () -> Unit) {
    CompositionLocalProvider(LocalLedgerColors provides if (dark) DarkLedger else LightLedger, LocalDark provides dark) {
        MaterialTheme(colorScheme = if (dark) Dark else Light, typography = Type, shapes = Corners, content = content)
    }
}
