package com.zaftech.mizan.ui.signin

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton

@Composable
fun SignInScreen(state: SignInState, onGoogle: () -> Unit, onEmail: () -> Unit, onPrivacy: () -> Unit) {
    Column(
        Modifier.fillMaxSize().safeDrawingPadding().verticalScroll(rememberScrollState()).padding(ScreenPadding),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Column(Modifier.widthIn(max = 420.dp).fillMaxWidth()) {
            Text(
                stringResource(R.string.app_name),
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.headlineLarge,
            )
            Text(
                stringResource(R.string.sign_in_lead),
                Modifier.padding(top = 8.dp, bottom = 32.dp),
                style = MaterialTheme.typography.bodyLarge,
            )
            GoogleButton(
                stringResource(if (state.busy) R.string.signing_in else R.string.continue_with_google),
                onGoogle,
                Modifier.fillMaxWidth(),
                enabled = !state.busy,
            )
            SecondaryButton(
                stringResource(R.string.use_email),
                onEmail,
                Modifier.padding(top = 12.dp).fillMaxWidth(),
                enabled = !state.busy,
            )
            MutedText(stringResource(R.string.use_email_note), Modifier.padding(top = 12.dp))
            if (state.noBrowser) MutedText(stringResource(R.string.no_browser), Modifier.padding(top = 12.dp))
            state.error?.let { ErrorNote(it, Modifier.padding(top = 8.dp)) }
            // Lines its text up with the rest; the button keeps its padding.
            QuietButton(stringResource(R.string.privacy_policy), onPrivacy, Modifier.padding(top = 12.dp).offset(x = (-12).dp))
        }
    }
}
