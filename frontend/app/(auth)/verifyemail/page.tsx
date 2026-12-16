"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useSearchParams, useRouter } from "next/navigation";
import Loading from "@/components/Loading";
import { verifyEmail, type AuthError } from "@/lib/auth-client";

export default function Page() {
  const searchParams = useSearchParams();
  const token = searchParams.get("token") ?? "";
  const [verified, setVerified] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [settled, setSettled] = useState(false);
  const router = useRouter();

  const [countdown, setCountdown] = useState(5);

  // With no token there is nothing to verify: the page says so straight away.
  const errorMessage = !token
    ? "No verification token provided"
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
              "Failed to verify email. The link may be invalid or expired.",
          ),
      )
      .finally(() => setSettled(true));
  }, [token]);

  useEffect(() => {
    if (verified) {
      const timer: NodeJS.Timeout = setInterval(() => {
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
    }
  }, [verified, router]);

  return (
    <div className="min-h-[70vh] flex items-center justify-center">
      <div className="w-full max-w-md">
        <div className="card p-6 sm:p-8">
          {loading ? (
            <div className="text-center space-y-4">
              <div className="w-16 h-16 rounded-2xl bg-brand-100 dark:bg-brand-900/30 flex items-center justify-center mx-auto">
                <Loading size="md" />
              </div>
              <div>
                <h3 className="text-lg font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-100 mb-2">
                  Verifying your email
                </h3>
                <p className="text-charcoal-blue-500 dark:text-charcoal-blue-400 text-sm">
                  Please wait while we verify your email address...
                </p>
              </div>
            </div>
          ) : verified ? (
            <div className="text-center space-y-4">
              <div className="w-16 h-16 rounded-2xl bg-green-100 dark:bg-green-900/30 flex items-center justify-center mx-auto"></div>
              <div>
                <h3 className="text-lg font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-100 mb-2">
                  Email verified successfully!
                </h3>
                <p className="text-charcoal-blue-500 dark:text-charcoal-blue-400 text-sm">
                  Your email has been verified. You can now sign in to your
                  account.
                </p>
              </div>
              <div className="pt-4">
                <div className="text-sm text-charcoal-blue-500 dark:text-charcoal-blue-400 mb-3">
                  Redirecting to login in {countdown} seconds...
                </div>
                <Link href="/login" className="btn-primary w-full">
                  Continue to login
                </Link>
              </div>
            </div>
          ) : (
            <div className="text-center space-y-4">
              <div className="w-16 h-16 rounded-2xl bg-red-100 dark:bg-red-900/30 flex items-center justify-center mx-auto"></div>
              <div>
                <h3 className="text-lg font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-100 mb-2">
                  Verification failed
                </h3>
                <p className="text-charcoal-blue-500 dark:text-charcoal-blue-400 text-sm">
                  {errorMessage}
                </p>
              </div>
              <div className="space-y-3 pt-4">
                <Link href="/register" className="btn-primary w-full">
                  Create new account
                </Link>
                <Link href="/login" className="btn-secondary w-full">
                  Back to login
                </Link>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
