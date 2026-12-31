package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.junit4.ComposeTestRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode

/** Opens [page] from its [tab] of More, as a person on Today does. */
fun ComposeTestRule.openFromMore(tab: String, page: String) {
    onNodeWithContentDescription("More").performClick()
    openTab(tab)
    val row = hasText(page) and hasClickAction()
    onNode(hasScrollToNodeAction()).performScrollToNode(row)
    onNode(row).performClick()
}

@OptIn(ExperimentalTestApi::class)
fun ComposeTestRule.openTab(tab: String) {
    val named = hasText(tab) and isSelectable()
    waitUntilAtLeastOneExists(named, 10_000L)
    onNode(named).performClick()
}
