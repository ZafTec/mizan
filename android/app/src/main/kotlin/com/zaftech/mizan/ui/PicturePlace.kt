package com.zaftech.mizan.ui

import androidx.compose.animation.Crossfade
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.theme.ledger

/** A picture that a page shows at a fixed size, from before it arrives. */
sealed interface PagePicture {
    data object Loading : PagePicture

    /** There is an address, but no picture behind it, or no connection. */
    data object Missing : PagePicture

    data class Here(val image: ImageBitmap) : PagePicture
}

/** Keeps its size in every state, so that nothing under it moves. */
@Composable
fun PicturePlace(picture: PagePicture, modifier: Modifier = Modifier) {
    val loading = stringResource(R.string.loading)
    Crossfade(
        picture,
        modifier.fillMaxWidth().aspectRatio(16f / 9f).clip(MaterialTheme.shapes.small).background(MaterialTheme.ledger.hair),
        tween(160),
    ) {
        when (it) {
            PagePicture.Loading -> Box(Modifier.fillMaxSize().shimmer().semantics { contentDescription = loading })
            PagePicture.Missing -> Box(Modifier.fillMaxSize(), Alignment.Center) {
                Icon(painterResource(R.drawable.ic_image), null, tint = MaterialTheme.colorScheme.outline)
            }
            is PagePicture.Here -> Image(it.image, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        }
    }
}

/** A soft band that passes from left to right. It rests out of sight when the phone's animations are off. */
@Composable
private fun Modifier.shimmer(): Modifier {
    val band = MaterialTheme.colorScheme.outlineVariant
    val passed by rememberInfiniteTransition(label = "shimmer").animateFloat(
        0f, 1f, infiniteRepeatable(tween(1400, easing = LinearEasing)), label = "passed",
    )
    return drawBehind {
        val half = size.width / 2
        val middle = -half + passed * (size.width + 2 * half)
        drawRect(Brush.linearGradient(listOf(Color.Transparent, band, Color.Transparent), Offset(middle - half, 0f), Offset(middle + half, 0f)))
    }
}
