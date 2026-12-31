package com.zaftech.mizan.ui.chat

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChatMessage
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.CopyAction
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.MutedText
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

private const val LONGEST_REASON = 500

/** A report about one answer, while the person writes and sends it. */
data class Report(val answer: String, val reason: String = "", val busy: Boolean = false, val error: IOException? = null)

/** [sent] are the answers that were reported here. */
data class Reports(val open: Report? = null, val sent: Set<String> = emptySet())

/** Reports about answers of the assistant, wherever it gives them. */
class AnswerReports(private val api: MizanApi, private val scope: CoroutineScope) {
    private val _state = MutableStateFlow(Reports())
    val state: StateFlow<Reports> = _state.asStateFlow()

    fun start(answer: String) = _state.update { it.copy(open = Report(answer)) }

    fun write(reason: String) = _state.update { it.copy(open = it.open?.copy(reason = reason.take(LONGEST_REASON))) }

    fun drop() = _state.update { it.copy(open = null) }

    fun send() {
        val report = _state.value.open ?: return
        if (report.busy) return
        val sending = report.copy(busy = true, error = null)
        _state.update { it.copy(open = sending) }
        scope.launch {
            try {
                api.reportAnswer(report.answer, report.reason.trim().ifEmpty { null })
                // The person may have closed this report meanwhile, and opened another.
                _state.update { Reports(it.open.takeIf { now -> now != sending }, it.sent + report.answer) }
            } catch (e: IOException) {
                _state.update { if (it.open == sending) it.copy(open = report.copy(error = e)) else it }
            }
        }
    }
}

/** What a person can do with an answer: copy it, or report it. */
@Composable
fun AnswerActions(answer: ChatMessage, reports: AnswerReports) {
    val state by reports.state.collectAsStateWithLifecycle()
    Row(verticalAlignment = Alignment.CenterVertically) {
        // Its drawing lines up with the reply's text.
        CopyAction(answer.content, Modifier.offset(x = (-14).dp))
        if (answer.id in state.sent) {
            MutedText(stringResource(R.string.report_sent), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
        } else {
            IconButton({ reports.start(answer.id) }, Modifier.offset(x = (-14).dp).size(48.dp)) {
                Icon(
                    painterResource(R.drawable.ic_flag),
                    stringResource(R.string.report_answer),
                    Modifier.size(20.dp),
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
    }
}

/** For an answer that is wrong, harmful or offensive. It says what is sent before anything is. */
@Composable
fun ReportDialog(reports: AnswerReports) {
    val state by reports.state.collectAsStateWithLifecycle()
    val report = state.open ?: return
    AlertDialog(
        onDismissRequest = reports::drop,
        title = { Text(stringResource(R.string.report_answer), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(stringResource(R.string.report_answer_what))
                OutlinedTextField(
                    report.reason,
                    reports::write,
                    Modifier.fillMaxWidth(),
                    enabled = !report.busy,
                    label = { Text(stringResource(R.string.report_answer_why)) },
                    maxLines = 4,
                )
                report.error?.let { ErrorNote(it) }
            }
        },
        confirmButton = {
            TextButton(reports::send, enabled = !report.busy) {
                Text(stringResource(if (report.busy) R.string.sending_report else R.string.send_report))
            }
        },
        dismissButton = { TextButton(reports::drop) { Text(stringResource(R.string.cancel)) } },
    )
}
