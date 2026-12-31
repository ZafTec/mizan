package com.zaftech.mizan.ui.connections

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.CopyAction
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.atEdge

/** An assistant that Mizan can be added to, and what to do in it before signing in. */
private enum class Assistant(val title: String, @param:StringRes val first: Int, @param:StringRes val second: Int, val lines: (String) -> String? = { null }) {
    Claude("Claude", R.string.add_claude_open, R.string.add_claude_paste),
    ChatGpt("ChatGPT", R.string.add_chatgpt_open, R.string.add_chatgpt_paste),
    Gemini("Gemini CLI", R.string.add_gemini_file, R.string.add_gemini_run, { settings("httpUrl", it) }),
    ClaudeCode("Claude Code", R.string.add_code_run, R.string.add_code_choose, { "claude mcp add --transport http mizan $it" }),
    Cursor("Cursor", R.string.add_cursor_file, R.string.add_cursor_choose, { settings("url", it) }),
}

private fun settings(name: String, address: String) = """
    {
      "mcpServers": {
        "mizan": {
          "$name": "$address"
        }
      }
    }
""".trimIndent()

@Composable
fun AddAppScreen(address: String, onBack: () -> Unit) {
    var assistant by rememberSaveable { mutableStateOf(Assistant.Claude) }
    FormPage(stringResource(R.string.add_an_app), onBack) {
        Text(stringResource(R.string.mizan_address), style = MaterialTheme.typography.labelLarge)
        MutedText(stringResource(R.string.mizan_address_detail))
        Code(address)
        HairRule()
        Choices(Assistant.entries, assistant, { it.title }, { assistant = it }, Modifier.padding(vertical = 8.dp))
        listOf(assistant.first, assistant.second, R.string.add_sign_in).forEachIndexed { index, step ->
            Text(stringResource(R.string.numbered_step, index + 1, stringResource(step, assistant.title)), style = MaterialTheme.typography.bodyMedium)
        }
        assistant.lines(address)?.let { Code(it) }
    }
}

@Composable
private fun Code(text: String) = Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
    SelectionContainer(Modifier.weight(1f)) {
        Text(text, fontFamily = FontFamily.Monospace, style = MaterialTheme.typography.bodyMedium)
    }
    CopyAction(text, Modifier.atEdge())
}
