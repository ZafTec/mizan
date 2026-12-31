package com.zaftech.mizan.ui.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.BrowserSession
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText

class BrowsersViewModel(private val api: MizanApi) : LoadingViewModel<List<BrowserSession>>() {
    override suspend fun load() = api.browsers()

    fun signOut(browser: BrowserSession) = change { api.signOutBrowser(browser.id) }
}

@Composable
fun BrowsersScreen(state: Loaded<List<BrowserSession>>, onBack: () -> Unit, onRefresh: () -> Unit, onSignOut: (BrowserSession) -> Unit) {
    var leaving by remember { mutableStateOf<BrowserSession?>(null) }
    LoadedPage(stringResource(R.string.browsers), state, onBack, onRefresh) { browsers ->
        item("lead") {
            MutedText(stringResource(if (browsers.isEmpty()) R.string.no_browsers else R.string.browsers_lead), Modifier.padding(bottom = 12.dp))
        }
        items(browsers, key = BrowserSession::id) { browser -> Browser(browser) { leaving = browser } }
    }
    leaving?.let { browser ->
        RemoveDialog(
            stringResource(R.string.sign_out_of, nameOf(browser)),
            stringResource(R.string.sign_out_browser_body),
            onConfirm = {
                leaving = null
                onSignOut(browser)
            },
            onDismiss = { leaving = null },
            confirm = stringResource(R.string.sign_out),
        )
    }
}

@Composable
private fun Browser(browser: BrowserSession, onSignOut: () -> Unit) = Column {
    HairRule()
    Row(
        Modifier.fillMaxWidth().padding(vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(nameOf(browser), style = MaterialTheme.typography.labelLarge)
            MutedText(stringResource(R.string.last_used, dateText(dayOf(browser.lastSeenAt), "dMMMy")))
            browser.ipAddress?.let { MutedText(it) }
        }
        IconAction(R.drawable.ic_log_out, stringResource(R.string.sign_out_of, nameOf(browser)), onSignOut, Modifier.atEdge())
    }
}

@Composable
private fun nameOf(browser: BrowserSession): String {
    val program = browserIn(browser.userAgent.orEmpty())
    val system = systemIn(browser.userAgent.orEmpty())
    return when {
        program != null && system != null -> stringResource(R.string.browser_on, program, system)
        else -> program ?: system ?: stringResource(R.string.unknown_browser)
    }
}

/** Browsers also name those they descend from, so the most particular name comes first. */
internal fun browserIn(userAgent: String): String? = BROWSERS.firstOrNull { (mark, _) -> mark in userAgent }?.second

internal fun systemIn(userAgent: String): String? = SYSTEMS.firstOrNull { (mark, _) -> mark in userAgent }?.second

private val BROWSERS = listOf(
    "Edg" to "Edge",
    "OPR/" to "Opera",
    "SamsungBrowser" to "Samsung Internet",
    "Firefox/" to "Firefox",
    "FxiOS" to "Firefox",
    "CriOS" to "Chrome",
    "Chrome/" to "Chrome",
    "Safari/" to "Safari",
)

private val SYSTEMS = listOf(
    "Android" to "Android",
    "iPhone" to "iPhone",
    "iPad" to "iPad",
    "Windows" to "Windows",
    "Mac OS X" to "macOS",
    "CrOS" to "ChromeOS",
    "Linux" to "Linux",
)
