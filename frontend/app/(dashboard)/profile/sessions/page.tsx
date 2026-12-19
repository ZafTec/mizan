"use client";

import { Monitor, Smartphone, Tablet } from "lucide-react";
import {
  listSessions,
  revokeSession,
  useSession,
  type SessionSummary,
} from "@/lib/auth-client";
import { useState, useEffect } from "react";
import Loading from "@/components/Loading";
import { useRouter } from "next/navigation";
import Link from "next/link";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { appToast } from "@/lib/toast";

type Session = SessionSummary;

export default function ProfileSessionsPage() {
  const { data: currentSession, isPending } = useSession();
  const router = useRouter();
  const [sessions, setSessions] = useState<Session[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [revoking, setRevoking] = useState<string | null>(null);
  const [sessionToRevoke, setSessionToRevoke] = useState<string | null>(null);
  const [confirmRevokeAll, setConfirmRevokeAll] = useState(false);

  async function fetchSessions() {
    try {
      setSessions(await listSessions());
    } catch (error) {
      console.error("Failed to fetch sessions:", error);
    } finally {
      setIsLoading(false);
    }
  }

  useEffect(() => {
    if (!currentSession?.user) return;
    listSessions()
      .then(setSessions, (error: unknown) =>
        console.error("Failed to fetch sessions:", error),
      )
      .finally(() => setIsLoading(false));
  }, [currentSession]);

  async function handleRevokeSession(sessionId: string) {
    setRevoking(sessionId);
    try {
      await revokeSession(sessionId);
      appToast.success("Session revoked");
      setSessions((prev) => prev.filter((s) => s.id !== sessionId));
    } finally {
      setRevoking(null);
    }
  }

  async function handleRevokeAllOther() {
    setRevoking("all");
    try {
      // No bulk endpoint: revoking each other session one by one keeps the
      // caller signed in without a second code path for "all but me".
      const others = sessions.filter((s) => !s.isCurrent);
      await Promise.all(others.map((s) => revokeSession(s.id)));
      appToast.success("All other sessions revoked");
      await fetchSessions();
    } finally {
      setRevoking(null);
    }
  }

  function renderDeviceIcon(userAgent?: string | null) {
    if (!userAgent)
      return <Monitor className="size-5 text-foreground" aria-hidden="true" />;
    const ua = userAgent.toLowerCase();
    if (
      ua.includes("mobile") ||
      ua.includes("android") ||
      ua.includes("iphone")
    ) {
      return (
        <Smartphone className="size-5 text-foreground" aria-hidden="true" />
      );
    }
    if (ua.includes("tablet") || ua.includes("ipad")) {
      return <Tablet className="size-5 text-foreground" aria-hidden="true" />;
    }
    return <Monitor className="size-5 text-foreground" aria-hidden="true" />;
  }

  function getDeviceInfo(userAgent?: string | null) {
    if (!userAgent) return "Unknown device";
    const ua = userAgent.toLowerCase();
    let browser = "Unknown browser";
    let os = "Unknown OS";

    if (ua.includes("chrome") && !ua.includes("edge")) browser = "Chrome";
    else if (ua.includes("firefox")) browser = "Firefox";
    else if (ua.includes("safari") && !ua.includes("chrome"))
      browser = "Safari";
    else if (ua.includes("edge")) browser = "Edge";

    if (ua.includes("windows")) os = "Windows";
    else if (ua.includes("mac")) os = "macOS";
    else if (ua.includes("linux")) os = "Linux";
    else if (ua.includes("android")) os = "Android";
    else if (ua.includes("ios") || ua.includes("iphone") || ua.includes("ipad"))
      os = "iOS";

    return `${browser} on ${os}`;
  }

  function isCurrentSession(session: Session) {
    return session.isCurrent;
  }

  if (isPending || isLoading) {
    return (
      <div className="flex items-center justify-center min-h-[50vh]">
        <Loading />
      </div>
    );
  }

  if (!currentSession?.user) {
    router.push("/login");
    return null;
  }

  const activeSessions = sessions.filter(
    (s) => new Date(s.expiresAt) > new Date(),
  );

  return (
    <div className="max-w-3xl mx-auto space-y-6 lg:space-y-8">
      <header className="flex items-center justify-between">
        <div className="space-y-2">
          <p className="eyebrow">Security</p>
          <h1 className="text-3xl font-semibold tracking-tight text-charcoal-blue-900 dark:text-charcoal-blue-50 sm:text-4xl">
            Active sessions
          </h1>
        </div>
        <Link href="/profile/settings" className="btn-secondary">
          Back to Settings
        </Link>
      </header>

      <div className="card p-6">
        <div className="flex items-center justify-between">
          <div>
            <p className="text-sm text-charcoal-blue-500 dark:text-charcoal-blue-400">
              Active Sessions
            </p>
            <p className="text-3xl font-semibold tracking-tight text-charcoal-blue-900 dark:text-charcoal-blue-50 sm:text-4xl">
              {activeSessions.length}
            </p>
          </div>
          {activeSessions.length > 1 && (
            <button
              onClick={() => setConfirmRevokeAll(true)}
              disabled={revoking === "all"}
              className="btn-secondary-destructive"
            >
              {revoking === "all" ? "Revoking..." : "Revoke All Other Sessions"}
            </button>
          )}
        </div>
      </div>

      <div className="space-y-4">
        {activeSessions.length === 0 ? (
          <div className="card p-12 text-center">
            <h2 className="mb-2 text-xl font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-100">
              No Active Sessions
            </h2>
            <p className="text-charcoal-blue-500 dark:text-charcoal-blue-400">
              You don't have any active sessions
            </p>
          </div>
        ) : (
          activeSessions.map((session) => {
            const isCurrent = isCurrentSession(session);
            return (
              <div
                key={session.id}
                className={`card p-6 ${isCurrent ? "border-2 border-brand-500" : ""}`}
              >
                <div className="flex items-start gap-4">
                  <div className="w-11 h-11 rounded-[3px] border border-border bg-muted flex items-center justify-center shrink-0">
                    {renderDeviceIcon(session.userAgent)}
                  </div>

                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2 mb-1">
                      <h3 className="font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-100">
                        {getDeviceInfo(session.userAgent)}
                      </h3>
                      {isCurrent && (
                        <span className="rounded-full bg-brand-100 px-2 py-0.5 text-xs font-medium text-brand-800 dark:bg-brand-950/60 dark:text-brand-200">
                          Current
                        </span>
                      )}
                    </div>

                    <div className="space-y-1 text-sm text-charcoal-blue-500 dark:text-charcoal-blue-400">
                      {session.ipAddress && (
                        <p className="flex items-center gap-2">
                          {session.ipAddress}
                        </p>
                      )}
                      <p className="flex items-center gap-2">
                        Started {new Date(session.createdAt).toLocaleString()}
                      </p>
                      <p className="flex items-center gap-2">
                        Expires {new Date(session.expiresAt).toLocaleString()}
                      </p>
                    </div>
                  </div>

                  {!isCurrent && (
                    <button
                      onClick={() => setSessionToRevoke(session.id)}
                      disabled={revoking === session.id}
                      className="btn-secondary-destructive btn-sm shrink-0"
                    >
                      {revoking === session.id ? "Revoking..." : "Revoke"}
                    </button>
                  )}
                </div>
              </div>
            );
          })
        )}
      </div>

      <div className="card p-6">
        <div className="flex gap-3">
          <div>
            <h3 className="mb-1 font-semibold text-blue-900 dark:text-blue-100">
              Security Tip
            </h3>
            <p className="text-sm text-blue-800 dark:text-blue-200">
              If you see a session you don't recognize, revoke it and change
              your password.
            </p>
          </div>
        </div>
      </div>

      <ConfirmDialog
        open={!!sessionToRevoke}
        onClose={() => setSessionToRevoke(null)}
        onConfirm={() =>
          sessionToRevoke ? handleRevokeSession(sessionToRevoke) : undefined
        }
        title="Revoke this session?"
        description="That device is signed out on its next request and has to sign in again."
        confirmLabel="Revoke session"
        pendingLabel="Revoking…"
        errorFallback="Failed to revoke session"
      />

      <ConfirmDialog
        open={confirmRevokeAll}
        onClose={() => setConfirmRevokeAll(false)}
        onConfirm={handleRevokeAllOther}
        title="Revoke all other sessions?"
        description="Every device except this one is signed out and has to sign in again."
        confirmLabel="Revoke sessions"
        pendingLabel="Revoking…"
        errorFallback="Failed to revoke other sessions"
      />
    </div>
  );
}
