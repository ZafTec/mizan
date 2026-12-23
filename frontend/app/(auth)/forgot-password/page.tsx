"use client";

import Link from "next/link";
import { useState } from "react";
import { forgotPassword } from "@/lib/auth-client";
import { AUTH_LINK, AuthCard, AuthNotice } from "../_components/AuthCard";
import { EmailField } from "../_components/EmailField";
import { SubmitButton } from "../_components/SubmitButton";
import { cleanEmail } from "../_components/auth-input";

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [sentTo, setSentTo] = useState<string | null>(null);

  async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setLoading(true);
    setError("");
    const address = cleanEmail(email);

    try {
      await forgotPassword(address);
      setSentTo(address);
    } catch {
      setError("The link could not be sent. Please try again.");
    } finally {
      setLoading(false);
    }
  }

  const backToSignIn = (
    <Link href="/login" className={AUTH_LINK}>
      Back to sign in
    </Link>
  );

  if (sentTo) {
    return (
      <AuthCard
        title="Check your email"
        lead={
          <>
            If <span className="font-medium text-foreground">{sentTo}</span> has
            an account, a link to set a new password is on its way. It works for
            one hour.
          </>
        }
        footer={backToSignIn}
      >
        <p className="text-sm text-muted-foreground">
          Nothing after a few minutes? Look in your spam folder, or{" "}
          <button
            type="button"
            onClick={() => setSentTo(null)}
            className="inline-flex min-h-11 items-center font-medium text-chart-1 underline-offset-4 hover:underline"
          >
            try another address
          </button>
          .
        </p>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title="Reset your password"
      lead="We'll email you a link to set a new one."
      footer={backToSignIn}
    >
      <form
        data-testid="forgot-password-form"
        onSubmit={handleSubmit}
        className="space-y-5"
      >
        <EmailField value={email} onValueChange={setEmail} />

        {error ? (
          <AuthNotice tone="error" testId="error-message">
            {error}
          </AuthNotice>
        ) : null}

        <SubmitButton pending={loading} pendingLabel="Sending link…">
          Send reset link
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
