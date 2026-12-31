package com.zaftech.mizan.ui.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Icon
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
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeAccount
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PriceRegion
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.Words
import java.time.Instant
import java.time.ZoneId
import java.time.ZoneOffset
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

/** A place whose clocks run together. */
data class Zone(val id: String, val offset: ZoneOffset) {
    val city = cityOf(id)
    val area = id.substringBefore('/')
}

/** `America/Argentina/Buenos_Aires` is Buenos Aires. */
fun cityOf(zone: String): String = zone.substringAfterLast('/').replace('_', ' ')

private val AREAS = setOf("Africa", "America", "Antarctica", "Arctic", "Asia", "Atlantic", "Australia", "Europe", "Indian", "Pacific")

/** The places by name. Zones that are only an offset, an abbreviation or a country's old name are left out. */
fun zonesAt(now: Instant): List<Zone> = ZoneId.getAvailableZoneIds()
    .filter { it.substringBefore('/') in AREAS && it.substringAfterLast('/', "").any(Char::isLowerCase) }
    .map { Zone(it, ZoneId.of(it).rules.getOffset(now)) }
    .sortedBy(Zone::city)

fun List<Zone>.matching(words: String): List<Zone> {
    val sought = words.trim()
    return if (sought.isEmpty()) this else filter { it.id.replace('_', ' ').contains(sought, ignoreCase = true) }
}

/** The id of the zone that the account's days are counted in, or empty. */
class TimeZoneViewModel(private val api: MizanApi) : LoadingViewModel<String>() {
    override suspend fun load() = api.account().timeZoneId.orEmpty()

    fun choose(zone: String) = finish(Next.Close) { api.changeAccount(ChangeAccount(timeZoneId = zone)) }
}

@Composable
fun TimeZoneScreen(state: Loaded<String>, onBack: () -> Unit, onRefresh: () -> Unit, onChoose: (String) -> Unit) {
    var sought by rememberSaveable { mutableStateOf("") }
    val zones = remember { zonesAt(Instant.now()) }
    val found = remember(sought) { zones.matching(sought) }
    val here = remember { ZoneId.systemDefault().id }
    LoadedPage(stringResource(R.string.time_zone), state, onBack, onRefresh) { chosen ->
        item("search") {
            MutedText(stringResource(R.string.time_zone_lead), Modifier.padding(bottom = 8.dp))
            Words(
                sought,
                { sought = it },
                stringResource(R.string.search_city),
                Modifier.padding(bottom = 8.dp),
                singleLine = true,
                keyboard = KeyboardOptions(imeAction = ImeAction.Search),
            )
        }
        if (sought.isBlank() && here != chosen) {
            item("here") { Option(cityOf(here), stringResource(R.string.zone_of_phone), false) { onChoose(here) } }
        }
        if (found.isEmpty()) item("none") { MutedText(stringResource(R.string.no_such_city), Modifier.padding(vertical = 8.dp)) }
        items(found, key = Zone::id) { zone ->
            Option(zone.city, stringResource(R.string.zone_detail, zone.area, zone.offset.text), zone.id == chosen) { onChoose(zone.id) }
        }
    }
}

private val ZoneOffset.text get() = if (totalSeconds == 0) "UTC" else "UTC$id"

data class Regions(val all: List<PriceRegion>, val chosen: String)

class PriceRegionViewModel(private val api: MizanApi) : LoadingViewModel<Regions>() {
    override suspend fun load() = coroutineScope {
        val account = async { api.account() }
        Regions(api.priceRegions(), account.await().priceRegionCode ?: PriceRegion.DEFAULT)
    }

    fun choose(region: PriceRegion) = finish(Next.Close) { api.changeAccount(ChangeAccount(priceRegionCode = region.code)) }
}

@Composable
fun PriceRegionScreen(state: Loaded<Regions>, onBack: () -> Unit, onRefresh: () -> Unit, onChoose: (PriceRegion) -> Unit) {
    LoadedPage(stringResource(R.string.price_region), state, onBack, onRefresh) { regions ->
        item("lead") { MutedText(stringResource(R.string.price_region_lead), Modifier.padding(bottom = 12.dp)) }
        items(regions.all, key = PriceRegion::code) { region ->
            Option(region.name, region.currency, region.code == regions.chosen) { onChoose(region) }
        }
    }
}

/** One of several, with a tick on the one that is chosen. */
@Composable
private fun Option(name: String, detail: String, chosen: Boolean, onChoose: () -> Unit) {
    Column(Modifier.fillMaxWidth().selectable(chosen, role = Role.RadioButton, onClick = onChoose)) {
        HairRule()
        Row(
            Modifier.heightIn(min = 48.dp).padding(vertical = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(name, style = MaterialTheme.typography.labelLarge)
                MutedText(detail)
            }
            if (chosen) Icon(painterResource(R.drawable.ic_check), null, Modifier.size(20.dp), tint = MaterialTheme.colorScheme.primary)
        }
    }
}
