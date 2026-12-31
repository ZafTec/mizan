package com.zaftech.mizan.ui.connections

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.repeatOnLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeAccount
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.TelegramLink
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SwitchRow
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

data class TelegramChat(val link: TelegramLink, val notifies: Boolean)

/** The chat that the person was sent to, whose Start button connects it. */
data class SentTo(val link: String, val opened: Boolean = false)

class TelegramViewModel(private val api: MizanApi) : LoadingViewModel<TelegramChat>() {
    private val _sent = MutableStateFlow<SentTo?>(null)
    val sent: StateFlow<SentTo?> = _sent.asStateFlow()

    override suspend fun load(): TelegramChat = coroutineScope {
        val link = async { api.telegram() }
        val account = async { api.account() }
        TelegramChat(link.await(), account.await().notifyByTelegram)
    }

    /** Each time with a new link, as one works only once and not for long. */
    fun connect() = change { _sent.value = SentTo(api.inviteTelegram().deepLink) }

    fun opened() = _sent.update { it?.copy(opened = true) }

    /** Whether Start was pressed meanwhile. */
    fun look() = reload()

    fun notify(on: Boolean) = change { api.changeAccount(ChangeAccount(notifyByTelegram = on)) }

    fun disconnect() = change {
        api.disconnectTelegram()
        _sent.value = null
    }
}

@Composable
fun TelegramScreen(state: Loaded<TelegramChat>, model: TelegramViewModel, onBack: () -> Unit) {
    val sent by model.sent.collectAsStateWithLifecycle()
    var leaving by remember { mutableStateOf(false) }
    var missing by remember { mutableStateOf(false) }
    val link = state.value?.link
    val connects = link?.botConfigured == true && !link.linked

    val telegram = LocalUriHandler.current
    LaunchedEffect(sent) {
        val chat = sent?.takeUnless(SentTo::opened) ?: return@LaunchedEffect
        model.opened()
        missing = try {
            // Opens the Telegram app where there is one, and its website otherwise.
            telegram.openUri(chat.link)
            false
        } catch (_: IllegalArgumentException) {
            true
        }
    }
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    LaunchedEffect(lifecycle, connects && sent != null) {
        if (connects && sent != null) {
            // Telegram may be open next to the app, or on another device.
            lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
                repeat(LOOKS) {
                    delay(LOOK_EVERY)
                    model.look()
                }
            }
        }
    }

    LoadedPage(
        stringResource(R.string.telegram),
        state,
        onBack,
        model::refresh,
        bottom = if (connects) {
            { PrimaryButton(stringResource(R.string.open_telegram), model::connect, Modifier.fillMaxWidth(), enabled = !state.loading) }
        } else {
            null
        },
        notice = if (missing) stringResource(R.string.no_app_for_it) else null,
    ) { chat ->
        item("lead") { MutedText(stringResource(R.string.telegram_lead), Modifier.padding(bottom = 12.dp)) }
        if (!chat.link.botConfigured) {
            item("none") { Text(stringResource(R.string.telegram_unavailable)) }
        } else if (chat.link.linked) {
            item("chat") {
                Text(
                    chat.link.telegramUsername?.let { stringResource(R.string.telegram_connected_as, it) } ?: stringResource(R.string.telegram_connected),
                    Modifier.padding(bottom = 12.dp),
                    style = MaterialTheme.typography.titleMedium,
                )
                SwitchRow(stringResource(R.string.telegram_notices), stringResource(R.string.telegram_notices_detail), chat.notifies, model::notify)
                LinkRow(stringResource(R.string.disconnect), stringResource(R.string.disconnect_telegram_detail), { leaving = true }, opens = false)
                HairRule()
            }
        } else if (sent != null) {
            item("waiting") { Text(stringResource(R.string.telegram_waiting)) }
        }
    }
    if (leaving) {
        RemoveDialog(
            stringResource(R.string.disconnect_named, stringResource(R.string.telegram)),
            stringResource(R.string.disconnect_telegram_body),
            onConfirm = {
                leaving = false
                model.disconnect()
            },
            onDismiss = { leaving = false },
            confirm = stringResource(R.string.disconnect),
        )
    }
}

private const val LOOK_EVERY = 3_000L

/** For as long as a link to the chat works, which is five minutes. */
private const val LOOKS = 100
