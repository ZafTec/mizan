package com.zaftech.mizan.ui.settings

import android.content.ActivityNotFoundException
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts.CreateDocument
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.Documents
import com.zaftech.mizan.Photos
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Allowance
import com.zaftech.mizan.api.AssistantUsage
import com.zaftech.mizan.api.ChangeAccount
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.MyAccount
import com.zaftech.mizan.api.PriceRegion
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.shopping.NameDialog
import com.zaftech.mizan.ui.storedPicture
import com.zaftech.mizan.ui.theme.Theme
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.timeText
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

data class MySettings(val account: MyAccount, val hasPassword: Boolean, val region: PriceRegion?, val usage: AssistantUsage)

class SettingsViewModel(
    private val api: MizanApi,
    private val photos: Photos,
    private val documents: Documents,
) : LoadingViewModel<MySettings>() {
    private val _picture = MutableStateFlow<ImageBitmap?>(null)

    /** Comes after the page, which does not wait for it. */
    val picture: StateFlow<ImageBitmap?> = _picture.asStateFlow()
    private var drawn: String? = null

    private val _downloaded = MutableStateFlow(false)
    val downloaded: StateFlow<Boolean> = _downloaded.asStateFlow()

    override suspend fun load(): MySettings = coroutineScope {
        val account = async { api.account() }
        val signedIn = async { api.signedIn() }
        val regions = async { api.priceRegions() }
        val usage = async { api.assistantUsage() }
        val mine = account.await()
        show(mine.image)
        val code = mine.priceRegionCode ?: PriceRegion.DEFAULT
        MySettings(mine, signedIn.await().hasPassword, regions.await().find { it.code == code }, usage.await())
    }

    fun rename(name: String) = change { api.changeAccount(ChangeAccount(name = name)) }

    fun setPhoto(address: String) = change {
        api.changeAccount(ChangeAccount(image = api.uploadAvatar(photos.read(address, WIDEST_AVATAR.toFloat()))))
    }

    /** Writes everything the person logged to the new document at [address]. */
    fun download(address: String) {
        _downloaded.value = false
        change {
            documents.fill(address, api::everythingLogged)
            _downloaded.value = true
        }
    }

    private fun show(address: String?) {
        if (address.isNullOrEmpty() || address == drawn) return
        viewModelScope.launch {
            val picture = storedPicture(api, address, WIDEST_AVATAR) ?: return@launch
            drawn = address
            _picture.value = picture
        }
    }

    private companion object {
        const val WIDEST_AVATAR = 512
    }
}

class SettingsActions(
    val onBack: () -> Unit,
    val onTimeZone: () -> Unit,
    val onPriceRegion: () -> Unit,
    val onPermissions: () -> Unit,
    val onNotices: () -> Unit,
    val onReminders: () -> Unit,
    val onApps: () -> Unit,
    val onTelegram: () -> Unit,
    val onTheme: (Theme) -> Unit,
    val onBrowsers: () -> Unit,
    val onPassword: (hasPassword: Boolean) -> Unit,
    val onDelete: () -> Unit,
)

@Composable
fun SettingsScreen(
    state: Loaded<MySettings>,
    picture: ImageBitmap?,
    theme: Theme,
    downloaded: Boolean,
    model: SettingsViewModel,
    actions: SettingsActions,
) {
    var missing by remember { mutableStateOf(false) }
    val start = { launch: () -> Unit ->
        missing = try {
            launch()
            false
        } catch (_: ActivityNotFoundException) {
            true
        }
    }
    val gallery = rememberLauncherForActivityResult(PickVisualMedia()) { photo -> if (photo != null) model.setPhoto(photo.toString()) }
    val document = rememberLauncherForActivityResult(CreateDocument("application/json")) { place ->
        if (place != null) model.download(place.toString())
    }
    val notice = when {
        missing -> stringResource(R.string.no_app_for_it)
        downloaded -> stringResource(R.string.download_saved)
        else -> null
    }
    LoadedPage(stringResource(R.string.settings), state, actions.onBack, model::refresh, notice = notice) { settings ->
        item("account") {
            Person(settings.account, picture, model::rename) {
                start { gallery.launch(PickVisualMediaRequest(PickVisualMedia.ImageOnly)) }
            }
        }
        item("day") {
            Heading(R.string.day_and_prices)
            LinkRow(
                stringResource(R.string.time_zone),
                settings.account.timeZoneId?.let(::cityOf) ?: stringResource(R.string.not_set),
                actions.onTimeZone,
            )
            LinkRow(
                stringResource(R.string.price_region),
                settings.region?.let { stringResource(R.string.region_and_currency, it.name, it.currency) } ?: stringResource(R.string.not_set),
                actions.onPriceRegion,
            )
        }
        item("assistant") {
            Heading(R.string.assistant)
            LinkRow(stringResource(R.string.permissions), stringResource(R.string.permissions_detail), actions.onPermissions)
            Usage(settings.usage)
        }
        item("notices") {
            Heading(R.string.notifications)
            LinkRow(stringResource(R.string.notification_settings), stringResource(R.string.notification_settings_detail), actions.onNotices)
            LinkRow(stringResource(R.string.reminders), stringResource(R.string.reminders_detail), actions.onReminders)
        }
        item("connections") {
            Heading(R.string.connections)
            LinkRow(stringResource(R.string.connected_apps), stringResource(R.string.connected_apps_detail), actions.onApps)
            LinkRow(stringResource(R.string.telegram), stringResource(R.string.telegram_detail), actions.onTelegram)
        }
        item("theme") {
            Heading(R.string.appearance)
            Choices(Theme.entries, theme, { stringResource(it.text) }, actions.onTheme)
        }
        item("security") {
            Heading(R.string.security)
            LinkRow(stringResource(R.string.browsers), stringResource(R.string.browsers_detail), actions.onBrowsers)
            LinkRow(
                stringResource(if (settings.hasPassword) R.string.change_password else R.string.set_password),
                stringResource(R.string.change_password_detail),
                { actions.onPassword(settings.hasPassword) },
            )
        }
        item("data") {
            Heading(R.string.your_data)
            LinkRow(
                stringResource(R.string.download_everything),
                stringResource(R.string.download_everything_detail),
                { start { document.launch("mizan-${LocalDate.now()}.json") } },
                opens = false,
            )
            LinkRow(stringResource(R.string.delete_account), stringResource(R.string.delete_account_detail), actions.onDelete)
            HairRule()
        }
    }
}

@Composable
private fun Person(account: MyAccount, picture: ImageBitmap?, onName: (String) -> Unit, onPhoto: () -> Unit) {
    var renaming by rememberSaveable { mutableStateOf(false) }
    val name = account.name?.takeIf(String::isNotBlank)
    Row(
        Modifier.fillMaxWidth().padding(vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(16.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Avatar(name ?: account.email, picture)
        Column(Modifier.weight(1f).semantics(mergeDescendants = true) {}) {
            Text(name ?: stringResource(R.string.no_name), style = MaterialTheme.typography.titleLarge)
            MutedText(account.email)
            MutedText(stringResource(R.string.here_since, dateText(dayOf(account.createdAt), "MMMMy")))
        }
        Column {
            IconAction(R.drawable.ic_pencil, stringResource(R.string.change_name), { renaming = true }, Modifier.atEdge())
            IconAction(R.drawable.ic_camera, stringResource(R.string.change_photo), onPhoto, Modifier.atEdge())
        }
    }
    if (renaming) {
        NameDialog(name.orEmpty(), stringResource(R.string.change_name), stringResource(R.string.save), { renaming = false }) {
            renaming = false
            if (it != name) onName(it)
        }
    }
}

/** The person's photo, or the first letter of who they are. */
@Composable
private fun Avatar(who: String, picture: ImageBitmap?) = Box(
    Modifier.size(64.dp).clip(CircleShape).background(MaterialTheme.ledger.track),
    contentAlignment = Alignment.Center,
) {
    if (picture == null) {
        Text(who.take(1).uppercase(), Modifier.clearAndSetSemantics {}, style = MaterialTheme.typography.titleLarge)
    } else {
        Image(picture, stringResource(R.string.your_photo), Modifier.size(64.dp), contentScale = ContentScale.Crop)
    }
}

@Composable
private fun Usage(usage: AssistantUsage) {
    Used(R.string.usage_questions, usage.today.requestsUsed, usage.today.requestLimit)
    Used(R.string.usage_tokens, usage.today.tokensUsed, usage.today.tokenLimit)
    Used(R.string.usage_estimates, usage.estimates.requestsUsed, usage.estimates.requestLimit)
    Used(R.string.usage_plans, usage.planning.requestsUsed, usage.planning.requestLimit)
    MutedText(stringResource(R.string.usage_resets, timeText(usage.today.reset)), Modifier.padding(vertical = 4.dp))
}

private val Allowance.reset get() = Instant.parse(resetsAt).atZone(ZoneId.systemDefault()).toLocalTime()

@Composable
private fun Used(name: Int, used: Int, limit: Int) = Column {
    HairRule()
    Row(
        Modifier.fillMaxWidth().padding(top = 10.dp, bottom = 6.dp).semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Text(stringResource(name), Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        Text(stringResource(R.string.used_of, figure(used), figure(limit)), style = MaterialTheme.typography.labelLarge)
    }
    Bar(used.toDouble(), limit.toDouble(), MaterialTheme.colorScheme.primary, Modifier.padding(bottom = 10.dp))
}

internal fun dayOf(time: String): LocalDate = Instant.parse(time).atZone(ZoneId.systemDefault()).toLocalDate()
