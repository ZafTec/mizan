"use client";

import { useState, useEffect } from "react";
import { listSessions, changePassword } from "@/lib/auth-client";
import { appToast } from "@/lib/toast";
import { Section, LinkRow } from "./SettingsSection";

/** Sessions that have not expired, or null when they cannot be read. */
async function activeSessionCount(): Promise<number | null> {
  try {
    const sessions = await listSessions();
    return sessions.filter((item) => new Date(item.expiresAt) > new Date())
      .length;
  } catch {
    return null;
  }
}

export function SecuritySection() {
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [changing, setChanging] = useState(false);
  const [sessionCount, setSessionCount] = useState<number | null>(null);

  async function countSessions() {
    setSessionCount(await activeSessionCount());
  }

  useEffect(() => {
    void activeSessionCount().then(setSessionCount);
  }, []);

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    if (newPassword !== confirmPassword) {
      appToast.error("Passwords do not match");
      return;
    }
    if (newPassword.length < 10) {
      appToast.error("Password must be at least 10 characters");
      return;
    }
    setChanging(true);
    try {
      await changePassword(currentPassword, newPassword);
      setCurrentPassword("");
      setNewPassword("");
      setConfirmPassword("");
      appToast.success("Password updated. Other sessions were signed out.");
      await countSessions();
    } catch (error) {
      appToast.error(
        error,
        "Password change failed. Check your current password.",
      );
    } finally {
      setChanging(false);
    }
  }

  const field = (
    id: string,
    label: string,
    value: string,
    set: (value: string) => void,
    autoComplete: string,
  ) => (
    <div className="setting-row">
      <label htmlFor={id} className="setting-label">
        {label}
      </label>
      <input
        id={id}
        type="password"
        className="input w-full"
        value={value}
        autoComplete={autoComplete}
        onChange={(event) => set(event.target.value)}
      />
    </div>
  );

  return (
    <Section id="security" title="Sign-in and security">
      <LinkRow
        href="/profile/sessions"
        title="Signed-in devices"
        detail={
          sessionCount === null
            ? "Where you are signed in"
            : `${sessionCount} active session${sessionCount === 1 ? "" : "s"}`
        }
        action="Manage"
      />
      <form onSubmit={submit} aria-labelledby="password-title" className="pt-6">
        <h3 id="password-title" className="text-sm font-semibold">
          Change password
        </h3>
        {field(
          "current-password",
          "Current password",
          currentPassword,
          setCurrentPassword,
          "current-password",
        )}
        {field(
          "new-password",
          "New password",
          newPassword,
          setNewPassword,
          "new-password",
        )}
        {field(
          "confirm-password",
          "Confirm new password",
          confirmPassword,
          setConfirmPassword,
          "new-password",
        )}
        <div className="flex flex-wrap items-center gap-3 pt-4">
          <button
            type="submit"
            disabled={
              changing || !currentPassword || !newPassword || !confirmPassword
            }
            className="btn-primary min-h-11"
          >
            {changing ? "Updating…" : "Change password"}
          </button>
          <p className="text-xs text-muted-foreground">
            At least 10 characters. Your other sessions are signed out.
          </p>
        </div>
      </form>
    </Section>
  );
}
