package com.zaftech.mizan.ui

import android.os.Looper
import kotlinx.coroutines.CompletableDeferred
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf

@RunWith(RobolectricTestRunner::class)
class LoadingViewModelTest {
    /** Each answer comes when the test says so. */
    private class Page : LoadingViewModel<String>() {
        val asked = mutableListOf<CompletableDeferred<String>>()

        override suspend fun load() = CompletableDeferred<String>().also(asked::add).await()

        fun follow() = reload()

        fun send(change: CompletableDeferred<Unit>) = change { change.await() }

        fun answer(request: Int, value: String) {
            asked[request].complete(value)
            settle()
        }
    }

    @Test fun `an answer that comes late does not replace what was asked for after it`() {
        val page = Page()
        page.refresh()
        settle()
        page.follow()
        settle()

        page.answer(1, "with the tick")
        page.answer(0, "without the tick")

        assertEquals("with the tick", page.state.value.value)
        assertEquals(false, page.state.value.loading)
    }

    @Test fun `answers in their order each show`() {
        val page = Page()
        page.refresh()
        settle()
        page.follow()
        settle()

        page.answer(0, "without the tick")
        assertEquals("without the tick", page.state.value.value)
        page.answer(1, "with the tick")
        assertEquals("with the tick", page.state.value.value)
    }

    @Test fun `coming back loads the page again, whatever still loads`() {
        val page = Page()
        page.refresh()
        settle()
        page.refresh()
        settle()

        page.answer(0, "before the change")
        assertEquals(null, page.state.value.value)
        assertEquals(true, page.state.value.loading)
        page.answer(1, "after the change")
        assertEquals("after the change", page.state.value.value)
        assertEquals(false, page.state.value.loading)
    }

    @Test fun `a refresh does not interrupt a change, and takes the place of the load after it`() {
        val page = Page()
        val sent = CompletableDeferred<Unit>()
        page.send(sent)
        settle()
        page.refresh()
        settle()
        assertEquals(true, page.state.value.changing)

        sent.complete(Unit)
        settle()
        page.refresh()
        settle()
        assertEquals(2, page.asked.size)
        page.answer(1, "changed")
        assertEquals("changed", page.state.value.value)
    }

    private companion object {
        fun settle() = shadowOf(Looper.getMainLooper()).idle()
    }
}
