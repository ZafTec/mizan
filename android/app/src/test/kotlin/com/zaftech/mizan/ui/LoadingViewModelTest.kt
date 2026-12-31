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

    private companion object {
        fun settle() = shadowOf(Looper.getMainLooper()).idle()
    }
}
