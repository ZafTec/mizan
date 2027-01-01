package com.zaftech.mizan.auth

import android.app.Activity
import android.util.Log
import androidx.credentials.CredentialManager
import androidx.credentials.CustomCredential
import androidx.credentials.GetCredentialRequest
import androidx.credentials.exceptions.GetCredentialCancellationException
import androidx.credentials.exceptions.GetCredentialException
import androidx.credentials.exceptions.GetCredentialInterruptedException
import androidx.credentials.exceptions.NoCredentialException
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential
import com.google.android.libraries.identity.googleid.GoogleIdTokenParsingException
import java.io.IOException

/** Android's own sheet with the Google accounts on this phone. */
class GoogleAccountSheet(private val activity: Activity) : GooglePicker {
    override suspend fun pick(serverClientId: String, nonce: String): String? {
        val option = GetSignInWithGoogleOption.Builder(serverClientId).setNonce(nonce).build()
        val credential = try {
            CredentialManager.create(activity)
                .getCredential(activity, GetCredentialRequest.Builder().addCredentialOption(option).build())
                .credential
        } catch (e: GetCredentialException) {
            // Google's own words are the only trace of a wrong OAuth client. They stay on the phone.
            Log.w("Mizan", "Google sign-in stopped: ${e.type}: ${e.message}")
            throw signInFailure(e) ?: return null
        }
        if (credential !is CustomCredential || credential.type != GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) {
            throw SignInException("Unexpected credential")
        }
        return try {
            GoogleIdTokenCredential.createFrom(credential.data).idToken
        } catch (_: GoogleIdTokenParsingException) {
            throw SignInException("Unreadable credential")
        }
    }
}

/** What to tell the person about [e], or null when they closed the sheet themselves. */
internal fun signInFailure(e: GetCredentialException): IOException? = when (e) {
    // Google Play services also reports "cancelled" for an app it does not accept, and then gives another reason.
    is GetCredentialCancellationException ->
        if (e.message?.contains("cancel", ignoreCase = true) != false) null else GoogleUnavailableException(e.type)
    is GetCredentialInterruptedException -> SignInException(e.type)
    is NoCredentialException -> NoGoogleAccountException()
    // No Google Play services, or one that is too old.
    else -> GoogleUnavailableException(e.type)
}
