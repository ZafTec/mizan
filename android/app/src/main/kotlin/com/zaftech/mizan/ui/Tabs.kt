package com.zaftech.mizan.ui

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.SecondaryTabRow
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRowDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp

/** The parts of a page, one of which shows. All of them are on the screen, so they are few and have short names. */
@Composable
fun <T> Tabs(tabs: List<T>, selected: T, name: @Composable (T) -> String, onSelect: (T) -> Unit, modifier: Modifier = Modifier) {
    val index = tabs.indexOf(selected)
    SecondaryTabRow(
        index,
        modifier,
        containerColor = MaterialTheme.colorScheme.background,
        contentColor = MaterialTheme.colorScheme.onBackground,
        indicator = { TabRowDefaults.SecondaryIndicator(Modifier.tabIndicatorOffset(index), color = MaterialTheme.colorScheme.onBackground) },
        divider = { Rule() },
    ) {
        tabs.forEach { tab ->
            Tab(tab == selected, { onSelect(tab) }, unselectedContentColor = MaterialTheme.colorScheme.onSurfaceVariant) {
                Box(Modifier.heightIn(min = 48.dp).padding(horizontal = 4.dp), Alignment.Center) {
                    Text(name(tab), style = MaterialTheme.typography.labelLarge, maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
            }
        }
    }
}
