package com.zaftech.mizan.auth

import android.app.Activity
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

/** Android's own sheet with the Google accounts on this phone. */
class GoogleAccountSheet(private val activity: Activity) : GooglePicker {
    override suspend fun pick(serverClientId: String, nonce: String): String? {
        val option = GetSignInWithGoogleOption.Builder(serverClientId).setNonce(nonce).build()
        val credential = try {
            CredentialManager.create(activity)
                .getCredential(activity, GetCredentialRequest.Builder().addCredentialOption(option).build())
                .credential
        } catch (_: GetCredentialCancellationException) {
            return null
        } catch (e: GetCredentialInterruptedException) {
            throw SignInException(e.type)
        } catch (_: NoCredentialException) {
            throw NoGoogleAccountException()
        } catch (e: GetCredentialException) {
            // No Google Play services, or one that is too old.
            throw GoogleUnavailableException(e.type)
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
