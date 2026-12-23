"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useSearchParams, useRouter } from "next/navigation";
import Loading from "@/components/Loading";
import { verifyEmail, type AuthError } from "@/lib/auth-client";
import { AuthCard } from "../_components/AuthCard";

const REDIRECT_SECONDS = 5;

/** The confirmation link lands here: it checks the token and says how it went. */
export default function Page() {
  const searchParams = useSearchParams();
  const token = searchParams.get("token") ?? "";
  const [verified, setVerified] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [settled, setSettled] = useState(false);
  const [countdown, setCountdown] = useState(REDIRECT_SECONDS);
  const router = useRouter();

  // With no token there is nothing to check: the page says so straight away.
  const errorMessage = !token
    ? "This page needs the link from the confirmation email."
    : (failure ?? "");
  const loading = Boolean(token) && !settled;

  useEffect(() => {
    if (!token) return;
    verifyEmail(token)
      .then(
        () => setVerified(true),
        (err: unknown) =>
          setFailure(
            (err as AuthError).message ||
              "The link has expired or was already used.",
          ),
      )
      .finally(() => setSettled(true));
  }, [token]);

  useEffect(() => {
    if (!verified) return;
    const timer = setInterval(() => {
      setCountdown((prev) => {
        if (prev <= 1) {
          clearInterval(timer);
          router.push("/login");
          return 0;
        }
        return prev - 1;
      });
    }, 1000);
    return () => clearInterval(timer);
  }, [verified, router]);

  if (loading) {
    return (
      <AuthCard title="Confirming your email" lead="This takes a moment.">
        <div
          role="status"
          className="flex min-h-12 items-center gap-3 text-sm text-muted-foreground"
        >
          <Loading size="sm" />
          Checking the link…
        </div>
      </AuthCard>
    );
  }

  if (verified) {
    return (
      <AuthCard
        title="Email confirmed"
        lead="Your account is ready. Sign in to start your log."
      >
        <p
          aria-live="polite"
          className="mb-4 text-sm text-muted-foreground tabular-nums"
        >
          Taking you to sign in in {countdown}{" "}
          {countdown === 1 ? "second" : "seconds"}.
        </p>
        <Link href="/login" className="btn-primary min-h-12 w-full">
          Sign in now
        </Link>
      </AuthCard>
    );
  }

  return (
    <AuthCard title="That link didn't work" lead={errorMessage}>
      <p className="mb-5 text-sm text-muted-foreground">
        Sign in with your email and password: if the address still needs
        confirming, the sign-in page sends a fresh link.
      </p>
      <Link href="/login" className="btn-primary min-h-12 w-full">
        Sign in to get a new link
      </Link>
      <Link href="/register" className="btn-secondary mt-3 min-h-12 w-full">
        Create a new account
      </Link>
    </AuthCard>
  );
}
