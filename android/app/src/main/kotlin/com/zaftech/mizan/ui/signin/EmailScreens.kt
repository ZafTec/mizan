package com.zaftech.mizan.ui.signin

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Checkbox
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.pageWidth

@Composable
fun EmailSignInScreen(
    state: SignInState,
    model: SignInViewModel,
    onBack: () -> Unit,
    onRegister: () -> Unit,
    onForgot: () -> Unit,
) = Page(
    stringResource(R.string.sign_in),
    onBack,
    state,
    stringResource(if (state.busy) R.string.signing_in else R.string.sign_in),
    model::signIn,
    enabled = state.canSignIn,
) {
    EmailField(state.email, model::setEmail)
    PasswordField(state.password, model::setPassword, ContentType.Password, onDone = model::signIn)
    if (state.isUnconfirmed || state.sent) Resend(state, model::resendConfirmation)
    Column {
        PageLink(stringResource(R.string.forgot_password), onForgot)
        PageLink(stringResource(R.string.create_account), onRegister)
    }
}

@Composable
fun RegisterScreen(
    state: SignInState,
    model: SignInViewModel,
    onBack: () -> Unit,
    onSignIn: () -> Unit,
    onTerms: () -> Unit,
    onPrivacy: () -> Unit,
) = Page(
    stringResource(R.string.create_account),
    onBack,
    state,
    stringResource(if (state.busy) R.string.creating_account else R.string.create_account),
    model::register,
    enabled = state.canRegister,
) {
    EmailField(state.email, model::setEmail)
    PasswordField(
        state.password,
        model::setPassword,
        ContentType.NewPassword,
        onDone = model::register,
        hint = stringResource(R.string.password_hint),
    )
    Row(
        Modifier.fillMaxWidth().heightIn(min = 48.dp).toggleable(state.agreed, role = Role.Checkbox, onValueChange = model::setAgreed),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Checkbox(state.agreed, onCheckedChange = null)
        Text(stringResource(R.string.agree_to_terms))
    }
    Column {
        PageLink(stringResource(R.string.terms_of_service), onTerms)
        PageLink(stringResource(R.string.privacy_policy), onPrivacy)
        PageLink(stringResource(R.string.have_account), onSignIn)
    }
}

@Composable
fun ConfirmEmailScreen(state: SignInState, model: SignInViewModel, onBack: () -> Unit, onSignIn: () -> Unit) = Page(
    stringResource(R.string.confirm_email),
    onBack,
    state,
    stringResource(if (state.busy) R.string.signing_in else R.string.confirmed_sign_in),
    // The password is gone when Android ended the app meanwhile.
    if (state.password.isEmpty()) onSignIn else model::signIn,
    enabled = !state.busy,
) {
    Text(stringResource(R.string.confirm_email_lead, state.email))
    MutedText(stringResource(R.string.look_in_spam))
    Resend(state, model::resendConfirmation)
}

@Composable
fun ForgotPasswordScreen(state: SignInState, model: SignInViewModel, onBack: () -> Unit) = Page(
    stringResource(R.string.reset_password),
    onBack,
    state,
    stringResource(
        when {
            state.sent -> R.string.back_to_sign_in
            state.busy -> R.string.sending
            else -> R.string.send_reset_link
        },
    ),
    if (state.sent) onBack else model::requestPasswordReset,
    enabled = state.canSend,
) {
    MutedText(stringResource(R.string.reset_password_lead))
    EmailField(state.email, model::setEmail, ImeAction.Done, model::requestPasswordReset)
    if (state.sent) News(stringResource(R.string.reset_link_sent, state.email))
}

/** A form with one action, which stays above the keyboard. */
@Composable
private fun Page(
    title: String,
    onBack: () -> Unit,
    state: SignInState,
    action: String,
    onAction: () -> Unit,
    enabled: Boolean,
    content: @Composable ColumnScope.() -> Unit,
) {
    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).pageWidth()) {
            Row(Modifier.padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), onBack)
                SectionHeader(title, Modifier.weight(1f))
            }
            Column(
                Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding, vertical = 8.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp),
                content = content,
            )
            Rule()
            Column(Modifier.padding(horizontal = ScreenPadding, vertical = 12.dp)) {
                state.error?.let { ErrorNote(it) }
                PrimaryButton(action, onAction, Modifier.fillMaxWidth(), enabled)
            }
        }
    }
}

@Composable
private fun EmailField(email: String, onEmail: (String) -> Unit, ime: ImeAction = ImeAction.Next, onDone: () -> Unit = {}) {
    OutlinedTextField(
        email,
        onEmail,
        Modifier.fillMaxWidth().semantics { contentType = ContentType.Username + ContentType.EmailAddress },
        label = { Text(stringResource(R.string.email)) },
        singleLine = true,
        keyboardOptions = KeyboardOptions(autoCorrectEnabled = false, keyboardType = KeyboardType.Email, imeAction = ime),
        keyboardActions = KeyboardActions(onDone = { onDone() }),
    )
}

@Composable
internal fun PasswordField(
    password: String,
    onPassword: (String) -> Unit,
    kind: ContentType,
    onDone: () -> Unit,
    hint: String? = null,
    label: String = stringResource(R.string.password),
) {
    var shown by remember { mutableStateOf(false) }
    OutlinedTextField(
        password,
        onPassword,
        Modifier.fillMaxWidth().semantics { contentType = kind },
        label = { Text(label) },
        supportingText = hint?.let { { Text(it) } },
        trailingIcon = {
            IconAction(
                if (shown) R.drawable.ic_eye_off else R.drawable.ic_eye,
                stringResource(if (shown) R.string.hide_password else R.string.show_password),
                { shown = !shown },
            )
        },
        singleLine = true,
        visualTransformation = if (shown) VisualTransformation.None else PasswordVisualTransformation(),
        keyboardOptions = KeyboardOptions(autoCorrectEnabled = false, keyboardType = KeyboardType.Password, imeAction = ImeAction.Done),
        keyboardActions = KeyboardActions(onDone = { onDone() }),
    )
}

@Composable
private fun Resend(state: SignInState, onResend: () -> Unit) {
    if (state.sent) {
        News(stringResource(R.string.confirmation_sent))
    } else {
        SecondaryButton(stringResource(R.string.resend_confirmation), onResend, enabled = state.canSend)
    }
}

/** Read out when it appears. */
@Composable
private fun News(text: String) = Text(text, Modifier.semantics { liveRegion = LiveRegionMode.Polite })

/** Its text lines up with the rest; the button keeps its padding. */
@Composable
internal fun PageLink(text: String, onClick: () -> Unit) = QuietButton(text, onClick, Modifier.offset(x = (-12).dp))
