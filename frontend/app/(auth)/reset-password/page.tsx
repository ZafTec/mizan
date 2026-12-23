"use client";

import Link from "next/link";
import { useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { resetPassword, type AuthError } from "@/lib/auth-client";
import { AUTH_LINK, AuthCard, AuthNotice } from "../_components/AuthCard";
import { PasswordField } from "../_components/PasswordField";
import { SubmitButton } from "../_components/SubmitButton";
import { MIN_PASSWORD_LENGTH } from "../_components/auth-input";

export default function ResetPasswordPage() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [mismatch, setMismatch] = useState(false);
  const [success, setSuccess] = useState(false);
  const token = searchParams.get("token");
  const errorParam = searchParams.get("error");
  const tokenError =
    errorParam === "INVALID_TOKEN"
      ? "This link has expired or was already used. Reset links work once, for one hour."
      : !token
        ? "This page needs the link from the reset email. Ask for a new one below."
        : "";

  async function handleSubmit(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError("");
    setMismatch(false);

    if (password.length < MIN_PASSWORD_LENGTH) {
      setError(`Use at least ${MIN_PASSWORD_LENGTH} characters.`);
      return;
    }
    if (password !== confirmPassword) {
      setMismatch(true);
      return;
    }
    if (!token) return;

    setLoading(true);
    try {
      await resetPassword(token, password);
      setSuccess(true);
      setTimeout(() => router.push("/login"), 2000);
    } catch (caught) {
      setError(
        (caught as AuthError).message ||
          "The password could not be changed. Please try again.",
      );
    } finally {
      setLoading(false);
    }
  }

  if (tokenError) {
    return (
      <AuthCard
        title="This link doesn't work"
        lead={tokenError}
        footer={
          <Link href="/login" className={AUTH_LINK}>
            Back to sign in
          </Link>
        }
      >
        <Link href="/forgot-password" className="btn-primary min-h-12 w-full">
          Send a new reset link
        </Link>
      </AuthCard>
    );
  }

  if (success) {
    return (
      <AuthCard
        title="Password changed"
        lead="Your new password is set. Taking you to sign in…"
      >
        <AuthNotice tone="success">
          Every other device was signed out. Sign in again there with the new
          password.
        </AuthNotice>
        <Link href="/login" className="btn-primary mt-5 min-h-12 w-full">
          Sign in now
        </Link>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title="Set a new password"
      lead="Choose one you don't use anywhere else."
      footer={
        <Link href="/login" className={AUTH_LINK}>
          Back to sign in
        </Link>
      }
    >
      <form
        data-testid="reset-password-form"
        onSubmit={handleSubmit}
        className="space-y-5"
      >
        <PasswordField
          required
          id="password"
          name="password"
          label="New password"
          autoComplete="new-password"
          minLength={MIN_PASSWORD_LENGTH}
          showStrength
          hint={`At least ${MIN_PASSWORD_LENGTH} characters.`}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />

        <PasswordField
          required
          id="confirmPassword"
          name="confirmPassword"
          label="Confirm new password"
          autoComplete="new-password"
          value={confirmPassword}
          onChange={(e) => setConfirmPassword(e.target.value)}
          error={mismatch ? "The two passwords don't match." : undefined}
        />

        {error ? (
          <AuthNotice tone="error" testId="error-message">
            {error}
          </AuthNotice>
        ) : null}

        <SubmitButton pending={loading} pendingLabel="Saving password…">
          Save new password
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
