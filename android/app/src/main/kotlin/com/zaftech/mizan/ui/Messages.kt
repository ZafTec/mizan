package com.zaftech.mizan.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.theme.ledger

/** What the person said, or with [from] what someone else said to them. [extra] shows above the words. */
@Composable
fun Bubble(text: String, from: String? = null, extra: @Composable () -> Unit = {}) {
    val sender = from ?: stringResource(R.string.you)
    Column(
        Modifier.fillMaxWidth().then(if (from == null) Modifier.padding(start = 48.dp) else Modifier.padding(end = 48.dp)),
        horizontalAlignment = if (from == null) Alignment.End else Alignment.Start,
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        extra()
        if (text.isNotBlank()) {
            Text(
                text,
                Modifier.semantics { stateDescription = sender }
                    .background(
                        if (from == null) MaterialTheme.ledger.teal else MaterialTheme.colorScheme.surfaceVariant,
                        MaterialTheme.shapes.small,
                    )
                    .padding(horizontal = 12.dp, vertical = 8.dp),
                color = if (from == null) MaterialTheme.colorScheme.background else MaterialTheme.colorScheme.onSurface,
            )
        }
    }
}

/** Where the person writes, and the button that sends it. */
@Composable
fun MessageField(text: String, onChange: (String) -> Unit, prompt: String, canSend: Boolean, onSend: () -> Unit) {
    val send = stringResource(R.string.send)
    Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        OutlinedTextField(text, onChange, Modifier.weight(1f), placeholder = { Text(prompt) }, maxLines = 5)
        Box(Modifier.heightIn(min = 56.dp), contentAlignment = Alignment.Center) {
            FilledIconButton(
                onSend,
                Modifier.size(48.dp),
                enabled = canSend,
                shape = CircleShape,
                colors = IconButtonDefaults.filledIconButtonColors(
                    containerColor = MaterialTheme.ledger.teal,
                    contentColor = MaterialTheme.colorScheme.background,
                ),
            ) { Icon(painterResource(R.drawable.ic_arrow_up), send, Modifier.size(24.dp)) }
        }
    }
}
