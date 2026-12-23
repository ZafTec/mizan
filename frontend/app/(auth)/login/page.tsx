"use client";

import Link from "next/link";
import { useState, useSyncExternalStore } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import {
  resendVerification,
  signIn,
  startExternalSignIn,
  type AuthError,
} from "@/lib/auth-client";
import { safeRedirectPath } from "@/lib/safe-redirect";
import { AUTH_LINK, AuthCard, AuthNotice } from "../_components/AuthCard";
import { EmailField } from "../_components/EmailField";
import {
  OAuthButtons,
  OrRule,
  type OAuthProvider,
} from "../_components/OAuthButtons";
import { PasswordField } from "../_components/PasswordField";
import { SubmitButton } from "../_components/SubmitButton";
import { cleanEmail, signInContext } from "../_components/auth-input";

const LAST_METHOD_KEY = "mizan:last-login-method";

function rememberMethod(method: string) {
  try {
    localStorage.setItem(LAST_METHOD_KEY, method);
  } catch {
    // Nothing to remember with. The hint is a nicety.
  }
}

function subscribeToNothing() {
  return () => {};
}

function readLastMethod(): string | null {
  try {
    return localStorage.getItem(LAST_METHOD_KEY);
  } catch {
    // Private mode or blocked storage: no hint, no problem.
    return null;
  }
}

type ResendState = "idle" | "sending" | "sent";

export default function Page() {
  const router = useRouter();
  const searchParams = useSearchParams();
  // An expired session sends people here with ?redirect= (lib/api.client.ts).
  const callbackUrl =
    searchParams.get("callbackUrl") ?? searchParams.get("redirect");
  const context =
    searchParams.get("error") === "session_expired"
      ? "Your session ended. Sign in again to carry on where you were."
      : signInContext(callbackUrl);
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [loading, setLoading] = useState(false);
  const [socialLoading, setSocialLoading] = useState<OAuthProvider | null>(
    null,
  );
  const [error, setError] = useState("");
  const [unverified, setUnverified] = useState(false);
  const [resend, setResend] = useState<ResendState>("idle");
  // The server snapshot is null, so the markup matches SSR and the hint
  // appears once the page hydrates.
  const lastMethod = useSyncExternalStore(
    subscribeToNothing,
    readLastMethod,
    () => null,
  );

  async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setLoading(true);
    setError("");
    setUnverified(false);
    setResend("idle");

    try {
      await signIn(cleanEmail(email), password);
      rememberMethod("email");
      // The button keeps saying "Signing in" until the next page is there.
      router.push(safeRedirectPath(callbackUrl));
      router.refresh();
    } catch (caught) {
      const authError = caught as AuthError;
      // The backend tells an unconfirmed address from a wrong password, so
      // the screen offers the fix instead of blaming the password.
      if (authError.code === "email_not_verified") setUnverified(true);
      setError(authError.message || "Sign in failed. Please try again.");
      setLoading(false);
    }
  }

  async function handleResend() {
    setResend("sending");
    try {
      await resendVerification(cleanEmail(email));
      setResend("sent");
    } catch {
      setResend("idle");
      setError("Could not send the confirmation email. Try again shortly.");
    }
  }

  function handleSocialSignIn(provider: OAuthProvider) {
    setSocialLoading(provider);
    setError("");
    rememberMethod(provider);
    startExternalSignIn(provider, safeRedirectPath(callbackUrl));
  }

  return (
    <AuthCard
      title="Sign in"
      lead="Pick up your log where you left it."
      context={context}
      footer={
        <>
          New to Mizan?{" "}
          <Link href="/register" className={AUTH_LINK}>
            Create an account
          </Link>
        </>
      }
    >
      <OAuthButtons
        pending={socialLoading}
        lastMethod={lastMethod}
        onSelect={handleSocialSignIn}
      />

      <OrRule>or with your email</OrRule>

      <form
        data-testid="login-form"
        className="space-y-5"
        onSubmit={handleSubmit}
      >
        <EmailField
          value={email}
          onValueChange={setEmail}
          testId="login-email"
        />

        <PasswordField
          required
          id="password"
          name="password"
          label="Password"
          autoComplete="current-password"
          data-testid="login-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          aside={
            <Link
              href="/forgot-password"
              className="-my-3 inline-flex min-h-11 items-center text-sm font-medium text-chart-1 underline-offset-4 hover:underline"
            >
              Forgot password?
            </Link>
          }
        />

        {lastMethod === "email" ? (
          <p className="text-xs text-muted-foreground">
            You last signed in with your email on this device.
          </p>
        ) : null}

        {error ? (
          <AuthNotice
            tone={resend === "sent" ? "success" : "error"}
            testId="error-message"
            action={
              unverified && email && resend !== "sent" ? (
                <button
                  type="button"
                  onClick={handleResend}
                  disabled={resend === "sending"}
                  className="inline-flex min-h-11 shrink-0 items-center px-1 font-medium text-chart-1 underline-offset-4 hover:underline disabled:opacity-50"
                >
                  {resend === "sending" ? "Sending…" : "Send the link again"}
                </button>
              ) : null
            }
          >
            {resend === "sent"
              ? `A new confirmation link is on its way to ${cleanEmail(email)}. Open it, then sign in.`
              : error}
          </AuthNotice>
        ) : null}

        <SubmitButton
          pending={loading}
          pendingLabel="Signing in…"
          testId="login-submit"
        >
          Sign in
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
