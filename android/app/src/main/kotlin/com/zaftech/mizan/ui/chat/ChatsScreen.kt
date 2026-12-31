package com.zaftech.mizan.ui.chat

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChatThread
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dayName
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId

class ChatsViewModel(private val api: MizanApi) : LoadingViewModel<List<ChatThread>>() {
    override suspend fun load() = api.chatThreads()

    fun rename(chat: ChatThread, title: String) = change { api.renameChatThread(chat.id, title) }

    fun delete(chat: ChatThread) = change { api.deleteChatThread(chat.id) }
}

class ChatsActions(
    val onBack: () -> Unit,
    val onRefresh: () -> Unit,
    val onNew: () -> Unit,
    val onOpen: (ChatThread) -> Unit,
    val onRename: (ChatThread, String) -> Unit,
    val onDelete: (ChatThread) -> Unit,
    val onPermissions: () -> Unit,
)

/** Past conversations, and what the assistant may use in all of them. */
@Composable
fun ChatsScreen(state: Loaded<List<ChatThread>>, actions: ChatsActions) {
    var renaming by remember { mutableStateOf<ChatThread?>(null) }
    var deleting by remember { mutableStateOf<ChatThread?>(null) }

    LoadedPage(
        stringResource(R.string.chats),
        state,
        actions.onBack,
        actions.onRefresh,
        bottom = { PrimaryButton(stringResource(R.string.new_chat), actions.onNew, Modifier.fillMaxWidth()) },
    ) { chats ->
        item("permissions") {
            LinkRow(stringResource(R.string.permissions), stringResource(R.string.permissions_detail), actions.onPermissions)
            HairRule(Modifier.padding(bottom = 16.dp))
        }
        if (chats.isEmpty()) item("none") { MutedText(stringResource(R.string.no_chats)) }
        items(chats, key = { it.id }) { chat ->
            ChatRow(chat, { actions.onOpen(chat) }, onRename = { renaming = chat }, onDelete = { deleting = chat })
        }
    }

    renaming?.let { chat ->
        RenameDialog(chat.title, onDismiss = { renaming = null }) { title ->
            renaming = null
            actions.onRename(chat, title)
        }
    }
    deleting?.let { chat ->
        RemoveDialog(
            stringResource(R.string.delete_chat_title),
            stringResource(R.string.delete_chat_body, chat.title),
            onConfirm = {
                deleting = null
                actions.onDelete(chat)
            },
            onDismiss = { deleting = null },
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
private fun ChatRow(chat: ChatThread, onOpen: () -> Unit, onRename: () -> Unit, onDelete: () -> Unit) {
    var open by remember { mutableStateOf(false) }
    Column {
        HairRule()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f).clickable(onClick = onOpen).heightIn(min = 48.dp).padding(vertical = 8.dp)) {
                Text(chat.title, style = MaterialTheme.typography.labelLarge)
                MutedText(dayName(Instant.parse(chat.updatedAt).atZone(ZoneId.systemDefault()).toLocalDate(), LocalDate.now()))
            }
            Box {
                IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.options_for, chat.title), { open = true }, Modifier.atEdge())
                DropdownMenu(open, { open = false }) {
                    DropdownMenuItem({ Text(stringResource(R.string.rename)) }, {
                        open = false
                        onRename()
                    })
                    DropdownMenuItem({ Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) }, {
                        open = false
                        onDelete()
                    })
                }
            }
        }
    }
}

@Composable
private fun RenameDialog(title: String, onDismiss: () -> Unit, onRename: (String) -> Unit) {
    var name by remember { mutableStateOf(title) }
    val tooLong = name.trim().length > LONGEST_NAME
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.rename_chat), style = MaterialTheme.typography.titleLarge) },
        text = {
            OutlinedTextField(
                name,
                { name = it },
                label = { Text(stringResource(R.string.name)) },
                isError = tooLong,
                supportingText = if (tooLong) ({ Text(stringResource(R.string.name_too_long)) }) else null,
                singleLine = true,
            )
        },
        confirmButton = {
            TextButton({ onRename(name.trim()) }, enabled = name.isNotBlank() && !tooLong) { Text(stringResource(R.string.rename)) }
        },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

private const val LONGEST_NAME = 80
