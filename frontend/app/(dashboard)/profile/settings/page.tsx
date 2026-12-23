"use client";

import { useEffect, useRef, useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ChevronRight } from "lucide-react";
import Loading from "@/components/Loading";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useImageUpload } from "@/components/ImageUpload";
import { AiSettings } from "@/components/ai/AiSettings";
import { NotificationSettings } from "@/components/notifications/NotificationSettings";
import { ReminderSettings } from "@/components/reminders/ReminderSettings";
import { ToggleRow } from "@/components/ui/toggle-row";
import {
  changePassword,
  deleteAccount,
  listSessions,
  useSession,
} from "@/lib/auth-client";
import { clientApi } from "@/lib/api.client";
import { downloadProfileExport } from "@/lib/api/profile";
import { useTheme } from "@/lib/hooks/useTheme";
import { useSaveStatus } from "@/lib/hooks/useSaveStatus";
import { useSectionInView } from "@/lib/hooks/useSectionInView";
import TimeZoneField from "@/components/appearance/TimeZoneField";
import PriceRegionField from "@/components/prices/PriceRegionField";
import { appToast } from "@/lib/toast";
import { cn } from "@/lib/utils";

const DELETE_CONFIRMATION_TEXT = "DELETE";

/** The page's sections, in order; the nav links to each and marks the one in view. */
const SECTIONS = [
  { id: "account", title: "Account" },
  { id: "day", title: "Your day and prices" },
  { id: "assistant", title: "Assistant" },
  { id: "notifications", title: "Notifications" },
  { id: "reminders", title: "Reminders" },
  { id: "apps", title: "Connected apps" },
  { id: "appearance", title: "Appearance" },
  { id: "security", title: "Sign-in and security" },
  { id: "data", title: "Your data" },
] as const;

type SectionId = (typeof SECTIONS)[number]["id"];
const SECTION_IDS = SECTIONS.map((section) => section.id);

/**
 * Every account setting on one ruled page (design board Settings.dc.html):
 * grouped sections with an anchor list, one row per setting, and changes that
 * save as they are made with "Saved" beside them. The assistant section is the
 * one the panel and the bots link to (#assistant).
 */
export default function ProfileSettingsPage() {
  const { data: session, isPending } = useSession();
  const router = useRouter();
  const active = useSectionInView(SECTION_IDS);

  if (isPending) {
    return (
      <div className="flex min-h-[60vh] items-center justify-center">
        <Loading />
      </div>
    );
  }

  if (!session?.user) {
    router.push("/login");
    return null;
  }

  return (
    <div className="log-page" data-testid="settings-page">
      <header className="log-page-header">
        <div>
          <Link href="/profile" className="text-link">
            Profile
          </Link>
          <h1 className="mt-1">Settings</h1>
          <p className="mt-1.5 text-muted-foreground">
            Your account, your day and what Mizan may do.
          </p>
        </div>
      </header>

      <div className="flex flex-col gap-8 lg:flex-row lg:items-start lg:gap-10">
        <SectionNav active={active} />

        <div className="min-w-0 flex-1 space-y-12">
          <AccountSection />
          <Section id="day" title="Your day and prices">
            <TimeZoneField current={session.user.timeZoneId ?? null} />
            <PriceRegionField />
          </Section>
          <Section
            id="assistant"
            title="Assistant"
            aside={
              <a href="#assistant-usage" className="text-link">
                Usage today
              </a>
            }
            lead="The same choices the assistant asks for in chat. Each one saves as you switch it."
          >
            <AiSettings />
          </Section>
          <NotificationsSection />
          <RemindersSection />
          <AppsSection />
          <AppearanceSection />
          <SecuritySection />
          <DataSection />
        </div>
      </div>
    </div>
  );
}

/** Scroll a strip so its marked link sits in view, without moving the page. */
function revealInStrip(strip: HTMLElement, link: HTMLElement) {
  if (strip.scrollWidth <= strip.clientWidth) return;
  const reduce =
    document.documentElement.classList.contains("reduce-motion") ||
    window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  strip.scrollTo({
    left: link.offsetLeft - (strip.clientWidth - link.offsetWidth) / 2,
    behavior: reduce ? "instant" : "smooth",
  });
}

/**
 * The anchor list. Beside the sections on a wide screen; on a phone and a
 * tablet one sticky strip that scrolls sideways (never wraps), snaps to a link
 * and keeps the section in view centred in it.
 */
function SectionNav({ active: inView }: { active: SectionId }) {
  const strip = useRef<HTMLElement>(null);
  // A tapped link is marked at once and holds until the reader scrolls on
  // their own: a short last section may never reach the top of the screen.
  const [picked, setPicked] = useState<SectionId | null>(null);
  const active = picked ?? inView;

  useEffect(() => {
    if (!picked) return;
    const release = () => setPicked(null);
    const events = ["wheel", "touchstart", "keydown"] as const;
    for (const name of events)
      window.addEventListener(name, release, { passive: true, once: true });
    return () => {
      for (const name of events) window.removeEventListener(name, release);
    };
  }, [picked]);

  useEffect(() => {
    const nav = strip.current;
    const link = nav?.querySelector<HTMLElement>(`a[href="#${active}"]`);
    if (nav && link) revealInStrip(nav, link);
  }, [active]);

  return (
    <nav
      ref={strip}
      aria-label="Settings sections"
      data-testid="settings-sections"
      className={cn(
        "flex snap-x snap-mandatory scroll-px-2 flex-nowrap gap-1 overflow-x-auto text-sm whitespace-nowrap [scrollbar-width:none] [&::-webkit-scrollbar]:hidden",
        "max-lg:sticky max-lg:top-0 max-lg:z-10 max-lg:border-b max-lg:border-border max-lg:bg-background max-lg:py-1",
        "lg:sticky lg:top-6 lg:w-[220px] lg:shrink-0 lg:snap-none lg:flex-col lg:overflow-visible lg:whitespace-normal",
      )}
    >
      {SECTIONS.map((section) => (
        <a
          key={section.id}
          href={`#${section.id}`}
          onClick={() => setPicked(section.id)}
          aria-current={active === section.id ? "location" : undefined}
          className={cn(
            "flex min-h-11 shrink-0 snap-start items-center rounded-[3px] px-3 transition-colors hover:bg-hair lg:px-2.5",
            active === section.id
              ? "bg-hair font-medium text-foreground"
              : "text-muted-foreground",
          )}
        >
          {section.title}
        </a>
      ))}
    </nav>
  );
}

function Section({
  id,
  title,
  lead,
  aside,
  children,
}: {
  id: SectionId;
  title: string;
  lead?: string;
  aside?: React.ReactNode;
  children: React.ReactNode;
}) {
  return (
    <section
      id={id}
      aria-labelledby={`${id}-title`}
      className="setting-section max-lg:scroll-mt-16"
    >
      <header>
        <h2 id={`${id}-title`} className="text-xl font-semibold">
          {title}
        </h2>
        {aside}
      </header>
      {lead && <p className="pt-3 text-sm text-muted-foreground">{lead}</p>}
      <div className={lead ? "pt-3" : undefined}>{children}</div>
    </section>
  );
}

function SavedNote({ text }: { text: string }) {
  return (
    <span
      role="status"
      className="min-w-12 shrink-0 text-xs whitespace-nowrap text-brand-700 dark:text-brand-300"
    >
      <span
        key={text}
        className="inline-block transition-opacity duration-fast ease-out starting:opacity-0"
      >
        {text}
      </span>
    </span>
  );
}

/** One PUT /api/Users/me for the account fields; the users table has a single owner. */
function saveAccount(body: { name?: string | null; image?: string | null }) {
  return clientApi("/api/Users/me", { method: "PUT", body });
}

function AccountSection() {
  const { data: session } = useSession();
  const router = useRouter();
  const user = session!.user;
  const [name, setName] = useState(user.name ?? "");
  const [savedName, setSavedName] = useState(user.name ?? "");
  const [image, setImage] = useState(user.image ?? "");
  const [savedImage, setSavedImage] = useState(user.image ?? "");
  const nameStatus = useSaveStatus();
  const imageStatus = useSaveStatus();

  const avatarUpload = useImageUpload({
    folder: "avatars",
    onUploaded: (url) => void saveImage(url),
  });

  async function saveName() {
    const next = name.trim();
    if (next === savedName.trim()) return;
    try {
      await nameStatus.track(() => saveAccount({ name: next || null }));
      setSavedName(next);
      router.refresh();
    } catch (error) {
      appToast.error(error, "Could not save your name");
    }
  }

  async function saveImage(next: string) {
    const trimmed = next.trim();
    setImage(trimmed);
    if (trimmed === savedImage) return;
    try {
      await imageStatus.track(() => saveAccount({ image: trimmed || null }));
      setSavedImage(trimmed);
      router.refresh();
    } catch (error) {
      setImage(savedImage);
      appToast.error(error, "Could not save your photo");
    }
  }

  const uploading = avatarUpload.uploading || imageStatus.status === "saving";

  return (
    <Section
      id="account"
      title="Account"
      aside={
        <span className="text-xs text-muted-foreground">
          Changes save as you go
        </span>
      }
    >
      <form
        className="setting-row"
        onSubmit={(event) => {
          event.preventDefault();
          void saveName();
        }}
      >
        <label htmlFor="settings-name" className="setting-label">
          Display name
        </label>
        <div className="flex items-center gap-3">
          <input
            id="settings-name"
            type="text"
            className="input min-w-0 flex-1"
            value={name}
            autoComplete="name"
            onChange={(event) => setName(event.target.value)}
            onBlur={() => void saveName()}
            placeholder="Your name"
          />
          <SavedNote text={nameStatus.text} />
        </div>
      </form>

      <div className="setting-row">
        <span className="setting-label">Email</span>
        <div className="min-w-0">
          <p className="truncate text-[15px]">{user.email}</p>
          <p className="text-xs text-muted-foreground">
            Email changes are not available yet.
          </p>
        </div>
      </div>

      <div className="setting-row">
        <span className="setting-label">Photo</span>
        <div className="flex flex-wrap items-center gap-3">
          <Avatar image={image} fallback={name || user.email} />
          {avatarUpload.input}
          <button
            type="button"
            onClick={avatarUpload.open}
            disabled={uploading}
            className="btn-secondary min-h-11"
          >
            {uploading ? "Saving photo…" : "Upload a photo"}
          </button>
          <SavedNote text={imageStatus.text} />
        </div>
      </div>

      <form
        className="setting-row"
        onSubmit={(event) => {
          event.preventDefault();
          void saveImage(image);
        }}
      >
        <label htmlFor="settings-image" className="setting-label">
          Photo address
        </label>
        <input
          id="settings-image"
          type="url"
          inputMode="url"
          className="input w-full"
          value={image}
          onChange={(event) => setImage(event.target.value)}
          onBlur={() => void saveImage(image)}
          placeholder="https://…"
        />
      </form>
    </Section>
  );
}

function Avatar({ image, fallback }: { image: string; fallback: string }) {
  if (image)
    return (
      <span className="relative h-11 w-11 shrink-0 overflow-hidden rounded-full">
        <Image src={image} alt="" fill sizes="44px" className="object-cover" />
      </span>
    );
  return (
    <span
      aria-hidden="true"
      className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-hair font-semibold"
    >
      {fallback.charAt(0).toUpperCase()}
    </span>
  );
}

function LinkRow({
  href,
  title,
  detail,
  action,
}: {
  href: string;
  title: string;
  detail: string;
  action: string;
}) {
  return (
    <div className="ledger-row">
      <span className="min-w-0 flex-1">
        <span className="block text-[15px] font-medium">{title}</span>
        <span className="mt-0.5 block text-[13px] text-muted-foreground">
          {detail}
        </span>
      </span>
      <Link
        href={href}
        className="text-link"
        aria-label={`${action}: ${title}`}
      >
        {action}
        <ChevronRight aria-hidden="true" size={16} strokeWidth={1.7} />
      </Link>
    </div>
  );
}

function AppsSection() {
  return (
    <Section id="apps" title="Connected apps">
      <LinkRow
        href="/profile/settings/telegram"
        title="Telegram"
        detail="Log meals from a photo, see today's plan and get notifications in the chat."
        action="Manage"
      />
      <LinkRow
        href="/profile/mcp"
        title="AI apps"
        detail="Claude and other assistants you connect, and what each may do."
        action="Permissions"
      />
      <LinkRow
        href="/profile/household"
        title="Household"
        detail="Share meal plans and shopping lists with the people you live with."
        action="Manage"
      />
    </Section>
  );
}

const THEMES = [
  { value: "light", label: "Light" },
  { value: "dark", label: "Dark" },
  { value: "system", label: "Device" },
] as const;

function NotificationsSection() {
  const status = useSaveStatus();
  return (
    <Section
      id="notifications"
      title="Notifications"
      aside={<SavedNote text={status.text} />}
      lead="Choose what reaches each channel. News and offers stay off until you turn them on."
    >
      <NotificationSettings status={status} />
    </Section>
  );
}

function RemindersSection() {
  const status = useSaveStatus();
  return (
    <Section
      id="reminders"
      title="Reminders"
      aside={<SavedNote text={status.text} />}
      lead="Your own reminders to train, measure, prep or log. They follow your choices for reminders above."
    >
      <ReminderSettings status={status} />
    </Section>
  );
}

function AppearanceSection() {
  const { settings, persistSettings } = useTheme();
  const status = useSaveStatus();

  async function change(updates: Parameters<typeof persistSettings>[0]) {
    try {
      await status.track(() => persistSettings(updates));
    } catch (error) {
      appToast.error(error, "Could not save your appearance");
    }
  }

  return (
    <Section
      id="appearance"
      title="Appearance"
      aside={<SavedNote text={status.text} />}
    >
      <div className="setting-row">
        <span id="theme-label" className="setting-label">
          Theme
        </span>
        <div
          role="radiogroup"
          aria-labelledby="theme-label"
          className="inline-flex w-full max-w-sm border border-input sm:w-auto"
        >
          {THEMES.map((option) => (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={settings.theme === option.value}
              onClick={() => void change({ theme: option.value })}
              className={cn(
                "min-h-11 flex-1 border-l border-input px-4 text-sm first:border-l-0 sm:flex-none",
                settings.theme === option.value
                  ? "bg-foreground font-medium text-background"
                  : "text-muted-foreground hover:bg-hair",
              )}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>
      <div className="border-b border-border">
        <ToggleRow
          label="Compact mode"
          description="Tighter spacing for denser pages."
          checked={settings.compactMode}
          onChange={(compactMode) => void change({ compactMode })}
        />
        <ToggleRow
          label="Reduce animations"
          description="Keep motion to a minimum across the app."
          checked={settings.reduceAnimations}
          onChange={(reduceAnimations) => void change({ reduceAnimations })}
        />
      </div>
    </Section>
  );
}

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

function SecuritySection() {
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

function DataSection() {
  const [exporting, setExporting] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [typed, setTyped] = useState("");
  const [showModal, setShowModal] = useState(false);

  async function exportData() {
    setExporting(true);
    try {
      const { blob, filename } = await downloadProfileExport();
      const objectUrl = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = objectUrl;
      anchor.download = filename;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(objectUrl);
      appToast.success("Your export is downloading");
    } catch (error) {
      appToast.error(error, "Could not export your data");
    } finally {
      setExporting(false);
    }
  }

  async function remove() {
    setDeleting(true);
    try {
      await deleteAccount();
      window.location.href = "/";
    } catch (error) {
      setDeleting(false);
      throw error;
    }
  }

  return (
    <Section id="data" title="Your data">
      <div id="export" className="ledger-row setting-section">
        <span className="min-w-0 flex-1">
          <span className="block text-[15px]">
            Download everything you have logged
          </span>
          <span className="mt-0.5 block text-[13px] text-muted-foreground">
            One JSON file: profile, goals, meals, plans, measurements, workouts,
            recipes and connected-app usage.
          </span>
        </span>
        <button
          type="button"
          onClick={exportData}
          disabled={exporting}
          className="btn-secondary min-h-11"
        >
          {exporting ? "Preparing…" : "Export"}
        </button>
      </div>
      <div className="ledger-row flex-wrap">
        <span className="min-w-0 flex-1 text-[15px]">
          Delete your account and all your data
        </span>
        {!confirming && (
          <button
            type="button"
            onClick={() => setConfirming(true)}
            className="btn-ghost-destructive min-h-11"
          >
            Delete account
          </button>
        )}
        {confirming && (
          <form
            className="flex w-full flex-wrap items-end gap-3 pb-1"
            onSubmit={(event) => {
              event.preventDefault();
              if (typed === DELETE_CONFIRMATION_TEXT) setShowModal(true);
            }}
          >
            <div className="min-w-0 flex-1 basis-48">
              <label htmlFor="delete-confirmation" className="label">
                Type {DELETE_CONFIRMATION_TEXT} to confirm
              </label>
              <input
                id="delete-confirmation"
                type="text"
                autoComplete="off"
                className="input w-full"
                value={typed}
                onChange={(event) => setTyped(event.target.value)}
                autoFocus
              />
            </div>
            <button
              type="submit"
              disabled={deleting || typed !== DELETE_CONFIRMATION_TEXT}
              className="btn-danger min-h-11"
            >
              {deleting ? "Deleting…" : "Delete permanently"}
            </button>
            <button
              type="button"
              className="btn-ghost min-h-11"
              onClick={() => {
                setConfirming(false);
                setTyped("");
              }}
            >
              Cancel
            </button>
          </form>
        )}
      </div>
      <ConfirmDialog
        open={showModal}
        onClose={() => setShowModal(false)}
        onConfirm={remove}
        title="Delete account permanently?"
        description="All your meals, recipes, workouts, and progress will be erased. This cannot be undone."
        confirmLabel="Yes, delete my account"
        pendingLabel="Deleting…"
        cancelLabel="Keep account"
        pending={deleting}
        errorFallback="Account deletion failed. Sign in again and try once more."
      />
    </Section>
  );
}
