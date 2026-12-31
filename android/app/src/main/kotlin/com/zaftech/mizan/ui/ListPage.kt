package com.zaftech.mizan.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R

/** The one width of a page: its bar, its content and its button stay in line, in the middle of a wide screen. */
fun Modifier.pageWidth(): Modifier = fillMaxWidth().wrapContentWidth().widthIn(max = 640.dp).fillMaxWidth()

/** A screen that opens over another: a way back and a title, a list, and what to do next at the bottom. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ListPage(
    title: String,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    trailing: @Composable () -> Unit = {},
    bottom: @Composable (ColumnScope.() -> Unit)? = null,
    refreshing: Boolean = false,
    onRefresh: (() -> Unit)? = null,
    list: LazyListState = rememberLazyListState(),
    tabs: @Composable () -> Unit = {},
    content: LazyListScope.() -> Unit,
) {
    BarPage(title, onBack, modifier, trailing, bottom, tabs) { insets ->
        val rows = @Composable {
            LazyColumn(
                Modifier.fillMaxSize().pageWidth(),
                list,
                contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
                content = content,
            )
        }
        if (onRefresh == null) {
            Box(Modifier.fillMaxSize().padding(insets)) { rows() }
        } else {
            PullToRefreshBox(
                isRefreshing = refreshing,
                onRefresh = onRefresh,
                modifier = Modifier.fillMaxSize().padding(insets),
            ) { rows() }
        }
    }
}

/** What every page has: the way back and its title above, and what it is for below. */
@Composable
fun BarPage(
    title: String,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    trailing: @Composable () -> Unit = {},
    bottom: @Composable (ColumnScope.() -> Unit)? = null,
    /** [Tabs] under the title, which stay while the page scrolls. */
    tabs: @Composable () -> Unit = {},
    content: @Composable (PaddingValues) -> Unit,
) {
    Scaffold(
        modifier,
        contentWindowInsets = WindowInsets.safeDrawing,
        topBar = {
            Column {
                PageBar(title, onBack, trailing)
                Box(Modifier.pageWidth()) { tabs() }
            }
        },
        bottomBar = {
            if (bottom != null) {
                Column(Modifier.background(MaterialTheme.colorScheme.background).pageWidth()) {
                    Rule()
                    Column(
                        Modifier.fillMaxWidth().navigationBarsPadding().padding(horizontal = ScreenPadding, vertical = 12.dp),
                        content = bottom,
                    )
                }
            }
        },
        content = content,
    )
}

@Composable
fun PageBar(title: String, onBack: () -> Unit, trailing: @Composable () -> Unit = {}) {
    Row(
        Modifier.background(MaterialTheme.colorScheme.background).statusBarsPadding().pageWidth().padding(horizontal = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), onBack)
        SectionHeader(title, Modifier.weight(1f)) { Row { trailing() } }
    }
}

/** Fields to fill in. What saves them is outside the scroll, so it stays above the keyboard. */
@Composable
fun FormPage(
    title: String,
    onBack: () -> Unit,
    bottom: @Composable (ColumnScope.() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit,
) {
    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).pageWidth()) {
            Row(Modifier.padding(start = 8.dp, end = ScreenPadding), verticalAlignment = Alignment.CenterVertically) {
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), onBack)
                SectionHeader(title, Modifier.weight(1f))
            }
            Column(
                Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState())
                    .padding(horizontal = ScreenPadding, vertical = 8.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp),
                content = content,
            )
            if (bottom != null) {
                Rule()
                Column(Modifier.padding(horizontal = ScreenPadding, vertical = 12.dp), content = bottom)
            }
        }
    }
}

/** The page of one [Loaded] answer, with its waiting and its failure. */
@Composable
fun <T> LoadedPage(
    title: String,
    state: Loaded<T>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    modifier: Modifier = Modifier,
    bottom: @Composable (ColumnScope.() -> Unit)? = null,
    trailing: @Composable (T) -> Unit = {},
    tabs: @Composable () -> Unit = {},
    /** What the page has to say about what was just done. */
    notice: String? = null,
    list: LazyListState = rememberLazyListState(),
    content: LazyListScope.(T) -> Unit,
) {
    // They come in above what the person was looking at.
    LaunchedEffect(state.error, notice) { if (state.error != null || notice != null) list.animateScrollToItem(0) }
    CompositionLocalProvider(LocalChanging provides state.changing) {
        ListPage(
            title,
            onBack,
            modifier,
            trailing = { state.value?.let { trailing(it) } },
            bottom = bottom,
            refreshing = state.loading && state.value != null,
            onRefresh = onRefresh,
            list = list,
            tabs = tabs,
        ) {
            state.error?.let { error -> item("error") { ErrorNote(error, onRetry = onRefresh) } }
            if (notice != null) item("notice") { MutedText(notice, Modifier.padding(bottom = 12.dp).semantics { liveRegion = LiveRegionMode.Polite }) }
            val value = state.value
            if (value != null) {
                content(value)
            } else if (state.loading) {
                item("loading") { LoadingRows() }
            }
        }
    }
}
