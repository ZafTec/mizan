"use client";

import { EMPTY_FORM_STATE, getFieldError } from "@/helper/FormErrorHandler";
import { addUser } from "@/data/user";
import { useActionState, useEffect, useState } from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { AUTH_LINK, AuthCard, AuthNotice } from "../_components/AuthCard";
import { EmailField } from "../_components/EmailField";
import { PasswordField } from "../_components/PasswordField";
import { SubmitButton } from "../_components/SubmitButton";
import { MIN_PASSWORD_LENGTH, planContext } from "../_components/auth-input";

export default function Page() {
  const router = useRouter();
  const plan = useSearchParams().get("plan");
  const [formState, action, isPending] = useActionState(
    addUser,
    EMPTY_FORM_STATE,
  );
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const created = formState.status === "success";

  useEffect(() => {
    if (!created) return;
    const dest = `/verify?email=${encodeURIComponent(email)}${plan ? `&plan=${encodeURIComponent(plan)}` : ""}`;
    router.push(dest);
  }, [created, router, email, plan]);

  const alreadyExists =
    formState.status === "error" &&
    formState.message?.includes("already exists");

  return (
    <AuthCard
      title="Create your account"
      lead="Track meals, training and progress in one place."
      context={planContext(plan)}
      footer={
        <>
          Already have an account?{" "}
          <Link href="/login" className={AUTH_LINK}>
            Sign in
          </Link>
        </>
      }
    >
      <form data-testid="register-form" action={action} className="space-y-5">
        <EmailField
          value={email}
          onValueChange={setEmail}
          testId="register-email"
          error={getFieldError(formState, "email") || undefined}
        />

        <PasswordField
          required
          id="password"
          name="password"
          label="Password"
          autoComplete="new-password"
          minLength={MIN_PASSWORD_LENGTH}
          data-testid="register-password"
          showStrength
          hint={`At least ${MIN_PASSWORD_LENGTH} characters.`}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          error={getFieldError(formState, "password") || undefined}
        />

        <PasswordField
          required
          id="confirmPassword"
          name="confirmPassword"
          label="Confirm password"
          autoComplete="new-password"
          data-testid="register-confirm-password"
          value={confirmPassword}
          onChange={(e) => setConfirmPassword(e.target.value)}
          error={getFieldError(formState, "confirmPassword") || undefined}
        />

        <label className="flex min-h-11 cursor-pointer items-start gap-3 py-1 text-sm text-muted-foreground">
          <input
            type="checkbox"
            required
            name="terms"
            className="mt-0.5 size-5 shrink-0 cursor-pointer rounded-md border-input accent-charcoal-blue-900 dark:accent-charcoal-blue-50"
          />
          <span>
            I agree to the{" "}
            <a
              href="https://zaftech.co/terms"
              target="_blank"
              rel="noopener noreferrer"
              className="font-medium text-chart-1 underline-offset-4 hover:underline"
            >
              Terms of Service
            </a>{" "}
            and{" "}
            <a
              href="https://zaftech.co/privacy"
              target="_blank"
              rel="noopener noreferrer"
              className="font-medium text-chart-1 underline-offset-4 hover:underline"
            >
              Privacy Policy
            </a>
            .
          </span>
        </label>

        {created ? (
          <AuthNotice tone="success">
            Account created. Taking you to confirm your email…
          </AuthNotice>
        ) : null}

        {formState.status === "error" && formState.message ? (
          <AuthNotice
            tone="error"
            testId="error-message"
            action={
              alreadyExists ? (
                <Link
                  href="/login"
                  className="inline-flex min-h-11 shrink-0 items-center px-1 font-medium text-chart-1 underline-offset-4 hover:underline"
                >
                  Sign in instead
                </Link>
              ) : null
            }
          >
            {formState.message}
          </AuthNotice>
        ) : null}

        <SubmitButton
          pending={isPending || created}
          pendingLabel={created ? "Account created…" : "Creating account…"}
          testId="register-submit"
        >
          Create account
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
