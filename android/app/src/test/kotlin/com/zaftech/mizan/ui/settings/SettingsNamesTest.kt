package com.zaftech.mizan.ui.settings

import java.time.Instant
import org.junit.Assert.assertEquals
import org.junit.Test

class SettingsNamesTest {
    @Test fun `a browser is named by the most particular mark`() {
        val cases = mapOf(
            "Mozilla/5.0 (Windows NT 10.0) AppleWebKit/537.36 Chrome/140.0 Safari/537.36" to ("Chrome" to "Windows"),
            "Mozilla/5.0 (Windows NT 10.0) AppleWebKit/537.36 Chrome/140.0 Safari/537.36 Edg/140.0" to ("Edge" to "Windows"),
            "Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 SamsungBrowser/29.0 Chrome/136.0 Mobile Safari/537.36" to
                ("Samsung Internet" to "Android"),
            "Mozilla/5.0 (iPhone; CPU iPhone OS 19_0 like Mac OS X) AppleWebKit/605.1 CriOS/140.0 Mobile Safari/604.1" to
                ("Chrome" to "iPhone"),
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15) AppleWebKit/605.1 Version/19.0 Safari/605.1" to ("Safari" to "macOS"),
            "Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0" to ("Firefox" to "Linux"),
            "curl/8.0" to (null to null),
        )
        assertEquals(cases, cases.mapValues { (agent, _) -> browserIn(agent) to systemIn(agent) })
    }

    @Test fun `a zone is found by its city or its area, and a bare offset is not one`() {
        val zones = zonesAt(Instant.parse("2026-12-31T00:00:00Z"))
        assertEquals(listOf("Africa/Addis_Ababa"), zones.matching(" addis ab").map(Zone::id))
        assertEquals(zones.filter { it.id.startsWith("Europe/") }, zones.matching("europe/"))
        assertEquals(emptyList<Zone>(), zones.filter { "GMT" in it.id || '/' !in it.id || it.city == "ACT" })
        assertEquals("New York", cityOf("America/New_York"))
    }
}
