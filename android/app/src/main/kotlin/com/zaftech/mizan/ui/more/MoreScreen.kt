package com.zaftech.mizan.ui.more

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.Tabs
import com.zaftech.mizan.ui.notices.Bell
import com.zaftech.mizan.ui.pageWidth

/** Everything that Today does not open by itself: a tab for each kind, and a search over all of it. */
@Composable
fun MoreScreen(unread: Int, trainer: Boolean, onBack: () -> Unit, onOpen: (MorePage) -> Unit) {
    var tab by rememberSaveable { mutableStateOf(MoreTab.Food) }
    var query by rememberSaveable { mutableStateOf("") }
    val searching = query.isNotBlank()
    val pages = if (trainer) MorePage.entries else MorePage.entries - MorePage.Clients
    val searched = pages.map { Searched(it, stringResource(it.title), stringResource(it.words)) }
    val shown = if (searching) search(query, searched) else pages.filter { it.tab == tab }
    BackHandler(searching) { query = "" }

    BarPage(
        stringResource(R.string.more),
        onBack,
        trailing = {
            IconAction(R.drawable.ic_message_circle, stringResource(R.string.ask_mizan), { onOpen(MorePage.Ask) })
            Bell(unread, { onOpen(MorePage.Notices) })
        },
    ) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).imePadding().pageWidth()) {
            OutlinedTextField(
                query,
                { query = it },
                Modifier.fillMaxWidth().padding(horizontal = ScreenPadding, vertical = 4.dp),
                placeholder = { Text(stringResource(R.string.find_page)) },
                leadingIcon = { Icon(painterResource(R.drawable.ic_search), null, Modifier.size(20.dp)) },
                trailingIcon = if (query.isEmpty()) null else {
                    { IconAction(R.drawable.ic_x, stringResource(R.string.clear_search), { query = "" }) }
                },
                singleLine = true,
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Go),
                keyboardActions = KeyboardActions(onGo = { if (searching) shown.firstOrNull()?.let(onOpen) }),
            )
            if (!searching) Tabs(MoreTab.entries, tab, { stringResource(it.title) }, { tab = it })
            // Another tab, or another search, starts at its top.
            key(if (searching) query else tab) {
                LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(ScreenPadding, if (searching) 8.dp else 0.dp, ScreenPadding, 8.dp)) {
                    if (shown.isEmpty()) {
                        item("none") {
                            MutedText(
                                stringResource(R.string.no_page_found),
                                Modifier.padding(vertical = 12.dp).semantics { liveRegion = LiveRegionMode.Polite },
                            )
                        }
                    }
                    items(shown, key = MorePage::name) { page ->
                        LinkRow(
                            stringResource(page.title),
                            page.detail?.let { stringResource(it) }.orEmpty(),
                            { onOpen(page) },
                            opens = page != MorePage.SignOut,
                        )
                    }
                }
            }
        }
    }
}
