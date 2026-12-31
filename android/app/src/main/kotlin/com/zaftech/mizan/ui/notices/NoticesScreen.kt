package com.zaftech.mizan.ui.notices

import androidx.annotation.StringRes
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.Badges
import com.zaftech.mizan.Inbox
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeNoticeChoices
import com.zaftech.mizan.api.ChangeNoticeKind
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Notice
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.achievements.BadgePicture
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.settings.dayOf
import com.zaftech.mizan.ui.timeText
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId

/** [newsOff] once the person turned news and offers off from here. */
data class NoticeList(val rows: List<List<Notice>>, val unread: Int, val hasOlder: Boolean, val newsOff: Boolean)

class NoticesViewModel(private val api: MizanApi, private val inbox: Inbox) : LoadingViewModel<NoticeList>() {
    private var pages = 1
    private var newsOff = false

    override suspend fun load(): NoticeList {
        val read = (1..pages).map { api.notices(it) }
        // One that arrives meanwhile moves the others a page on.
        val items = read.flatMap { it.items }.distinctBy(Notice::id)
        inbox.counted(read.last().unreadCount)
        return NoticeList(inRows(items), read.last().unreadCount, items.size < read.last().totalCount, newsOff)
    }

    fun older() = change { pages++ }

    fun read(notice: Notice) = change { api.readNotice(notice.id) }

    fun readAll() = change { api.readAllNotices() }

    fun turnOffNews() = change {
        val off = ChangeNoticeKind(NEWS, inApp = false, telegram = false, push = false, email = false)
        val _ = api.changeNoticeChoices(ChangeNoticeChoices(listOf(off)))
        newsOff = true
    }
}

@Composable
fun NoticesScreen(
    state: Loaded<NoticeList>,
    badges: Badges,
    model: NoticesViewModel,
    onBack: () -> Unit,
    onSettings: () -> Unit,
    /** Opens [link], which is the notice's own or that of one of its buttons. */
    onOpen: (List<Notice>, link: String) -> Unit,
    tabs: @Composable () -> Unit,
) {
    LoadedPage(
        stringResource(R.string.notifications),
        state,
        onBack,
        model::refresh,
        trailing = { list ->
            if (list.unread > 0) {
                IconAction(R.drawable.ic_check_check, stringResource(R.string.mark_all_read), model::readAll, enabled = !state.loading)
            }
            IconAction(R.drawable.ic_sliders_horizontal, stringResource(R.string.notification_settings), onSettings)
        },
        tabs = tabs,
        notice = if (state.value?.newsOff == true) stringResource(R.string.news_is_off) else null,
    ) { list ->
        if (list.rows.isEmpty()) item("none") { MutedText(stringResource(R.string.no_notifications)) }
        items(list.rows, key = { it.first().id }) { row ->
            val notice = row.first()
            if (notice.type == BADGE) {
                BadgesRow(row, badges) { onOpen(row, if (row.size > 1) ACHIEVEMENTS else notice.linkUrl ?: ACHIEVEMENTS) }
                return@items
            }
            NoticeRow(
                notice,
                badges,
                onClick = {
                    val link = notice.linkUrl
                    if (link != null) onOpen(row, link) else if (notice.readAt == null) model.read(notice)
                },
                onAction = { onOpen(row, it) },
                onNewsOff = if (notice.kind == NEWS && !list.newsOff) model::turnOffNews else null,
            )
        }
        if (list.hasOlder) {
            item("older") {
                HairRule()
                SecondaryButton(stringResource(R.string.older_measurements), model::older, Modifier.padding(top = 12.dp), enabled = !state.loading)
            }
        }
    }
}

@Composable
private fun NoticeRow(
    notice: Notice,
    badges: Badges,
    onClick: () -> Unit,
    onAction: (String) -> Unit,
    onNewsOff: (() -> Unit)?,
) {
    Column {
        HairRule()
        Row(verticalAlignment = Alignment.Top) {
            Said(notice.title, notice.createdAt, notice.readAt == null, notice.imageUrl, badges, onClick, Modifier.weight(1f)) {
                notice.body?.takeIf { it.isNotBlank() }?.let { Text(it, Modifier.padding(top = 2.dp)) }
                notice.facts.forEach { MutedText(stringResource(R.string.fact, it.label, it.value)) }
            }
            if (onNewsOff != null) {
                Options(notice.title, Modifier.atEdge()) { option -> option(R.string.turn_off_news, onNewsOff) }
            }
        }
        // A button that only repeats the row says nothing new.
        val more = notice.actions.filter { it.path != notice.linkUrl }
        if (more.isNotEmpty()) {
            FlowRow(Modifier.atStart(), Arrangement.spacedBy(4.dp)) {
                more.forEach { action -> QuietButton(action.label, { onAction(action.path) }) }
            }
        }
    }
}

/** A badge in two lines, or all of one day's. */
@Composable
private fun BadgesRow(earned: List<Notice>, badges: Badges, onClick: () -> Unit) {
    val names = earned.map { it.title.removePrefix(BADGE_TITLE) }
    val first = earned.first()
    val title = if (earned.size > 1) pluralStringResource(R.plurals.badges_in_a_day, earned.size, earned.size) else names.single()
    val points = first.facts.find { it.label == POINTS }?.value
    val detail = if (earned.size > 1) names.joinToString() else listOfNotNull(first.body?.ifBlank { null }, points).joinToString(" · ")
    Column {
        HairRule()
        Said(title, first.createdAt, earned.any { it.readAt == null }, first.imageUrl, badges, onClick) {
            MutedText(detail, Modifier.padding(top = 2.dp))
        }
    }
}

@Composable
private fun Said(
    title: String,
    createdAt: String,
    unread: Boolean,
    picture: String?,
    badges: Badges,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    detail: @Composable () -> Unit,
) {
    val said = stringResource(if (unread) R.string.unread else R.string.read)
    Row(
        modifier.clickable(onClick = onClick).semantics { stateDescription = said }.padding(vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        if (picture != null) BadgePicture(picture, badges, 40.dp)
        Column(Modifier.weight(1f)) {
            Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp)) {
                // On the first line of a title that takes more than one.
                if (unread) UnreadDot(Modifier.alignBy { it.measuredHeight })
                Text(title, Modifier.weight(1f).alignByBaseline(), style = MaterialTheme.typography.labelLarge)
                MutedText(sentAt(createdAt), Modifier.alignByBaseline())
            }
            detail()
        }
    }
}

/** Opens the notifications, and says whether something is new. */
@Composable
fun Bell(unread: Int, onClick: () -> Unit) = Box {
    val name = if (unread == 0) stringResource(R.string.notifications) else pluralStringResource(R.plurals.notifications_unread, unread, unread)
    IconAction(R.drawable.ic_bell, name, onClick)
    if (unread > 0) UnreadDot(Modifier.align(Alignment.TopEnd).padding(top = 10.dp, end = 10.dp))
}

/** The two parts of the notifications page. */
enum class NoticeTab(@get:StringRes val title: Int) { Received(R.string.received), Reminders(R.string.reminders) }

@Composable
private fun UnreadDot(modifier: Modifier = Modifier) =
    Box(modifier.requiredSize(8.dp).background(MaterialTheme.colorScheme.primary, CircleShape))

/** The time for one of today, and the day for one from before. */
@Composable
private fun sentAt(createdAt: String): String {
    val sent = Instant.parse(createdAt).atZone(ZoneId.systemDefault())
    return if (sent.toLocalDate() == LocalDate.now()) timeText(sent.toLocalTime()) else dateText(sent.toLocalDate(), "dMMM")
}

/** The badges of one day share the row of the newest. */
private fun inRows(items: List<Notice>): List<List<Notice>> =
    items.groupBy { if (it.type == BADGE) "badges ${dayOf(it.createdAt)}" else it.id }.values.toList()

private const val NEWS = "marketing"
private const val BADGE = "achievement_unlocked"
private const val BADGE_TITLE = "Achievement unlocked: "
private const val POINTS = "Points"
private const val ACHIEVEMENTS = "/achievements"
