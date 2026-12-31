package com.zaftech.mizan.ui.notices

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeNoticeChoices
import com.zaftech.mizan.api.ChangeNoticeKind
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NoticeChoices
import com.zaftech.mizan.api.NoticeKind
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.SwitchRow
import com.zaftech.mizan.ui.TimeRow
import java.io.IOException
import java.time.LocalTime
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Where a message can go, by the API's names. */
enum class Channel(val key: String, @param:StringRes val text: Int, @param:StringRes val detail: Int) {
    InApp("inApp", R.string.channel_in_app, R.string.channel_in_app_detail),
    Telegram("telegram", R.string.channel_telegram, R.string.channel_telegram_detail),
    Push("push", R.string.channel_push, R.string.channel_push_detail),
    Email("email", R.string.email, R.string.channel_email_detail),
}

private fun NoticeKind.goesTo(channel: Channel) = when (channel) {
    Channel.InApp -> inApp
    Channel.Telegram -> telegram
    Channel.Push -> push
    Channel.Email -> email
}

private fun NoticeKind.with(channel: Channel, on: Boolean) = when (channel) {
    Channel.InApp -> copy(inApp = on)
    Channel.Telegram -> copy(telegram = on)
    Channel.Push -> copy(push = on)
    Channel.Email -> copy(email = on)
}

/** A switch shows its new side at once. Changes are sent one after the other, so none is lost to a quick second tap. */
class NoticeSettingsViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(Loaded<NoticeChoices>())
    val state: StateFlow<Loaded<NoticeChoices>> = _state.asStateFlow()

    private val order = Mutex()
    private var waiting = 0

    fun refresh() = send { api.noticeChoices() }

    fun turn(kind: NoticeKind, channel: Channel, on: Boolean) {
        val change = when (channel) {
            Channel.InApp -> ChangeNoticeKind(kind.kind, inApp = on)
            Channel.Telegram -> ChangeNoticeKind(kind.kind, telegram = on)
            Channel.Push -> ChangeNoticeKind(kind.kind, push = on)
            Channel.Email -> ChangeNoticeKind(kind.kind, email = on)
        }
        show { shown -> shown.copy(kinds = shown.kinds.map { if (it.kind == kind.kind) it.with(channel, on) else it }) }
        send { api.changeNoticeChoices(ChangeNoticeChoices(listOf(change))) }
    }

    /** Null for both is no quiet hours. */
    fun quiet(from: String?, until: String?) {
        show { it.copy(quietHoursStart = from, quietHoursEnd = until) }
        send { api.changeNoticeChoices(ChangeNoticeChoices(quietHoursStart = from, quietHoursEnd = until, clearQuietHours = from == null)) }
    }

    private fun show(edit: (NoticeChoices) -> NoticeChoices) = _state.update { it.copy(value = it.value?.let(edit)) }

    private fun send(task: suspend () -> NoticeChoices) {
        waiting++
        _state.update { it.copy(loading = true, error = null) }
        viewModelScope.launch {
            order.withLock {
                val answer = try {
                    Result.success(task())
                } catch (e: IOException) {
                    // The switches go back to what is saved, when that can be had.
                    _state.update { it.copy(error = e) }
                    try {
                        Result.success(api.noticeChoices())
                    } catch (again: IOException) {
                        Result.failure(again)
                    }
                }
                waiting--
                // An earlier answer does not know of the later taps.
                if (waiting == 0) _state.update { it.copy(value = answer.getOrDefault(it.value), loading = false) }
            }
        }
    }
}

@Composable
fun NoticeSettingsScreen(state: Loaded<NoticeChoices>, model: NoticeSettingsViewModel, onBack: () -> Unit) {
    var channel by rememberSaveable { mutableStateOf(Channel.Push) }
    LoadedPage(stringResource(R.string.notification_settings), state, onBack, model::refresh) { choices ->
        item("channel") {
            Choices(Channel.entries, channel, { stringResource(it.text) }, { channel = it }, Modifier.padding(bottom = 4.dp))
            val telegram = when {
                channel != Channel.Telegram -> null
                !choices.telegramLinked -> R.string.telegram_not_linked
                !choices.telegramEnabled -> R.string.telegram_switched_off
                else -> null
            }
            if (telegram != null) MutedText(stringResource(telegram), Modifier.padding(vertical = 8.dp))
        }
        items(choices.kinds, key = NoticeKind::kind) { kind ->
            SwitchRow(kind.label, kind.description, kind.goesTo(channel), { model.turn(kind, channel, it) })
        }
        item("quiet") { QuietHours(choices, model::quiet) }
    }
}

@Composable
private fun QuietHours(choices: NoticeChoices, onChange: (String?, String?) -> Unit) {
    val from = choices.quietHoursStart
    val until = choices.quietHoursEnd
    Heading(R.string.quiet_hours)
    SwitchRow(stringResource(R.string.quiet_hours_on), stringResource(R.string.quiet_hours_detail, choices.timeZoneId), from != null, {
        if (it) onChange(QUIET_FROM, QUIET_UNTIL) else onChange(null, null)
    })
    if (from != null && until != null) {
        TimeRow(stringResource(R.string.quiet_from), LocalTime.parse(from)) { onChange("$it", until) }
        TimeRow(stringResource(R.string.quiet_until), LocalTime.parse(until)) { onChange(from, "$it") }
    }
    HairRule()
}

private const val QUIET_FROM = "22:00"
private const val QUIET_UNTIL = "07:00"
