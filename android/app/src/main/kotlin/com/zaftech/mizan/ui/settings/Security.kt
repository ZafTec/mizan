package com.zaftech.mizan.ui.settings

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangePassword
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.plans.EditPage
import com.zaftech.mizan.ui.plans.Missing
import com.zaftech.mizan.ui.signin.PasswordField

data class PasswordForm(val current: String = "", val new: String = "")

enum class PasswordMissing(@param:StringRes override val text: Int) : Missing {
    Current(R.string.password_needs_current),
    Length(R.string.password_too_short),
}

/** Who has always signed in with Google has no password to prove, and sets a first one. */
class PasswordViewModel(
    private val api: MizanApi,
    val hasPassword: Boolean,
    private val beforeSignOut: suspend () -> Unit,
) : EditViewModel<PasswordForm>(PasswordForm()) {
    fun missing(form: PasswordForm) = when {
        hasPassword && form.current.isEmpty() -> PasswordMissing.Current
        form.new.length < SHORTEST_PASSWORD -> PasswordMissing.Length
        else -> null
    }

    fun save() {
        val form = state.value.form
        if (missing(form) != null) return
        save {
            beforeSignOut()
            api.changePassword(ChangePassword(form.current.takeIf { hasPassword }, form.new))
            "changed"
        }
    }

    private companion object {
        const val SHORTEST_PASSWORD = 10
    }
}

@Composable
fun PasswordScreen(model: PasswordViewModel, onBack: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    val title = stringResource(if (model.hasPassword) R.string.change_password else R.string.set_password)
    EditPage(title, state, model.missing(state.form), title, onBack, model::save) {
        MutedText(stringResource(if (model.hasPassword) R.string.change_password_lead else R.string.set_password_lead))
        if (model.hasPassword) {
            PasswordField(
                state.form.current,
                { typed -> model.change { it.copy(current = typed) } },
                ContentType.Password,
                onDone = {},
                label = stringResource(R.string.current_password),
            )
        }
        PasswordField(
            state.form.new,
            { typed -> model.change { it.copy(new = typed) } },
            ContentType.NewPassword,
            onDone = model::save,
            hint = stringResource(R.string.password_hint),
            label = stringResource(R.string.new_password),
        )
    }
}

/** Holds what the person typed to show that they mean it. */
class DeleteAccountViewModel(private val api: MizanApi) : EditViewModel<String>("") {
    fun delete() {
        if (!means(state.value.form)) return
        save {
            api.deleteAccount()
            "deleted"
        }
    }

    companion object {
        const val WORD = "DELETE"

        fun means(typed: String) = typed.trim().equals(WORD, ignoreCase = true)
    }
}

@Composable
fun DeleteAccountScreen(model: DeleteAccountViewModel, onBack: () -> Unit, onDetails: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    FormPage(
        stringResource(R.string.delete_account),
        onBack,
        bottom = {
            state.error?.let { ErrorNote(it) }
            PrimaryButton(
                stringResource(if (state.busy) R.string.deleting else R.string.delete_permanently),
                model::delete,
                Modifier.fillMaxWidth(),
                enabled = DeleteAccountViewModel.means(state.form) && !state.busy,
            )
        },
    ) {
        MutedText(stringResource(R.string.delete_account_lead))
        QuietButton(stringResource(R.string.what_is_erased), onDetails, Modifier.atStart())
        Words(
            state.form,
            { typed -> model.change { typed } },
            stringResource(R.string.type_to_confirm, DeleteAccountViewModel.WORD),
            singleLine = true,
            keyboard = KeyboardOptions(KeyboardCapitalization.Characters, autoCorrectEnabled = false, imeAction = ImeAction.Done),
        )
    }
}
