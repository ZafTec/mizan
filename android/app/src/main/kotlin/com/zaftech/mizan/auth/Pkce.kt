package com.zaftech.mizan.auth

import java.security.MessageDigest
import java.security.SecureRandom
import java.util.Base64

private val random = SecureRandom()
private val base64Url = Base64.getUrlEncoder().withoutPadding()

/** 32 random bytes, URL safe: the PKCE verifier and the OAuth state. */
internal fun randomToken(): String =
    base64Url.encodeToString(ByteArray(32).also(random::nextBytes))

/** The S256 challenge for a verifier (RFC 7636). */
internal fun pkceChallenge(verifier: String): String =
    base64Url.encodeToString(MessageDigest.getInstance("SHA-256").digest(verifier.toByteArray(Charsets.US_ASCII)))
