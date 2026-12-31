package com.zaftech.mizan.ui.theme

import androidx.annotation.StringRes
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.runtime.Composable
import com.zaftech.mizan.R
import com.zaftech.mizan.replaceWith
import java.io.File
import java.io.IOException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

enum class Theme(@param:StringRes val text: Int) {
    Phone(R.string.theme_phone),
    Light(R.string.theme_light),
    Dark(R.string.theme_dark),
    ;

    @Composable
    fun isDark(): Boolean = when (this) {
        Phone -> isSystemInDarkTheme()
        Light -> false
        Dark -> true
    }
}

/** The theme of this phone, whoever is signed in. It is read at once, so that the first page does not flash. */
class ThemeChoice(private val file: File, private val scope: CoroutineScope, private val io: CoroutineDispatcher) {
    private val _theme = MutableStateFlow(read())
    val theme: StateFlow<Theme> = _theme.asStateFlow()

    fun choose(theme: Theme) {
        _theme.value = theme
        scope.launch(io) { file.replaceWith(theme.name) }
    }

    private fun read(): Theme = try {
        if (file.exists()) Theme.entries.firstOrNull { it.name == file.readText() } ?: Theme.Phone else Theme.Phone
    } catch (_: IOException) {
        Theme.Phone
    }
}
