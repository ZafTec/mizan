package com.zaftech.mizan.ui

import androidx.compose.animation.ContentTransform
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.togetherWith

/** One page is gone before the next appears, so two texts never lie over each other. The back swipe drives it too. */
fun pageFade(): ContentTransform =
    fadeIn(tween(HALF_MS, delayMillis = HALF_MS, easing = LinearEasing)) togetherWith fadeOut(tween(HALF_MS, easing = LinearEasing))

private const val HALF_MS = 80
