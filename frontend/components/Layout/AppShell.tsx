"use client";

import Link from "next/link";
import Image from "next/image";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";
import {
  ChevronDown,
  ChevronRight,
  PanelLeftClose,
  PanelLeftOpen,
  Plus,
  LogOut,
} from "lucide-react";
import type { User } from "@/lib/auth";
import { SignOutDialog } from "@/components/SignOutDialog";
import { dateInTimeZone, isLogDate } from "@/lib/log-date";
import { Icon } from "@/components/ui/icon";
import { Initial } from "@/components/ui/initial";
import { cn } from "@/lib/utils";
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from "@/components/ui/popover";
import {
  NotificationBell,
  NotificationsPanel,
  NotificationsProvider,
} from "@/components/notifications/Notifications";
import { SidePanelProvider } from "@/components/panels/SidePanel";
import { GamificationToaster } from "@/components/gamification/GamificationToaster";
import { LOG_FEEDBACK_EVENT } from "@/lib/log-feedback";
import type { GamificationFeedback } from "@/types/gamification";
import logoTransparent from "@/public/logo_transparent.png";
import HouseholdSwitcher from "./HouseholdSwitcher";
import CommandPalette from "./CommandPalette";
import {
  EditDrink,
  EditLogEntry,
  LogSheet,
  useFetchWhenIdle,
} from "./onDemand";
import {
  EDIT_LOGGED_EVENT,
  type LoggedRef,
} from "@/components/logging/loggedToast";
import ImpersonationBanner from "./ImpersonationBanner";
import {
  AssistantLauncher,
  AssistantPanel,
  AssistantProvider,
} from "@/components/ai/Assistant";
import { SPINE, USER_MENU, isActive, type NavItem } from "./nav";
import {
  LOG_ENTRY_EVENT,
  type LogEntryOptions,
} from "@/components/logging/LogEntryButton";

const ACCOUNT_LINK =
  "flex min-h-11 w-full items-center gap-2.5 px-3 py-2.5 text-[14px] hover:bg-muted hover:text-foreground";

function NavigationLink({
  item,
  collapsed,
  mobile,
}: {
  item: NavItem;
  collapsed?: boolean;
  mobile?: boolean;
}) {
  const active = isActive(usePathname(), item.href);
  return (
    <Link
      href={item.href}
      className={
        mobile
          ? "flex min-h-[52px] flex-1 flex-col items-center justify-center gap-[5px] text-[11px] text-muted-foreground aria-[current=page]:font-semibold aria-[current=page]:text-teal"
          : cn(
              "flex min-h-[46px] items-center gap-[13px] rounded-[3px] px-3.5 text-[14px] text-muted-foreground transition-[background-color,color] duration-fast ease-out hover:bg-muted hover:text-foreground aria-[current=page]:bg-muted aria-[current=page]:font-semibold aria-[current=page]:text-foreground",
              collapsed && "justify-center px-0",
            )
      }
      aria-current={active ? "page" : undefined}
      aria-label={collapsed ? item.label : undefined}
      title={collapsed ? item.label : undefined}
    >
      <Icon name={item.icon} size={20} aria-hidden="true" />
      {!collapsed && <span>{item.label}</span>}
    </Link>
  );
}

export interface AppShellProps {
  user: User;
  children: React.ReactNode;
}

/** The person's photo when they set one, else their initial (#244). Decorative: the link or button names it. */
function UserMark({ user }: { user: User }) {
  if (user.image)
    return (
      <span
        className="relative size-[30px] shrink-0 overflow-hidden rounded-full border border-border"
        data-testid="user-photo"
        aria-hidden="true"
      >
        <Image
          src={user.image}
          alt=""
          fill
          sizes="30px"
          className="object-cover"
        />
      </span>
    );
  return (
    <Initial
      name={user.name || user.email}
      className="size-[30px] text-[12px]"
    />
  );
}

export default function AppShell({ user, children }: AppShellProps) {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const [collapsed, setCollapsed] = useState(false);
  const [accountOpen, setAccountOpen] = useState(false);
  const [logOpen, setLogOpen] = useState(false);
  const [logOptions, setLogOptions] = useState<LogEntryOptions>({});
  const [confirmSignOut, setConfirmSignOut] = useState(false);
  const [feedback, setFeedback] = useState<GamificationFeedback>({});
  const [editing, setEditing] = useState<LoggedRef | null>(null);
  const legacyMeal = searchParams.get("log") === "meal";
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  useFetchWhenIdle();
  const requestedDate =
    pathname === "/today" ? (searchParams.get("date") ?? undefined) : undefined;
  const logDate =
    isLogDate(requestedDate) && requestedDate <= today ? requestedDate : today;

  useEffect(() => {
    function open(event: Event) {
      setLogOptions((event as CustomEvent<LogEntryOptions>).detail || {});
      setLogOpen(true);
    }
    window.addEventListener(LOG_ENTRY_EVENT, open);
    function onFeedback(event: Event) {
      const next = (event as CustomEvent<GamificationFeedback>).detail;
      setFeedback((previous) => ({
        streak: next.streak?.extended ? next.streak : previous.streak,
        unlockedAchievements: [
          ...(previous.unlockedAchievements ?? []),
          ...(next.unlockedAchievements ?? []),
        ],
      }));
    }
    window.addEventListener(LOG_FEEDBACK_EVENT, onFeedback);
    // Edit on a logged toast: one row opens its change form; a recipe or a meal is shown on Today.
    function onEditLogged(event: Event) {
      const refs = (event as CustomEvent<LoggedRef[]>).detail ?? [];
      if (!refs.length) return;
      // Water beside a meal has its own list, so the meal is what is shown.
      const shown = refs.find((ref) => !ref.drink) ?? refs[0];
      if (refs.length === 1 && !shown.groupId) setEditing(shown);
      else
        router.push(
          `/today?date=${shown.date}&focus=${encodeURIComponent(shown.drink ? "WATER" : shown.mealType.toUpperCase())}`,
          { scroll: false },
        );
    }
    window.addEventListener(EDIT_LOGGED_EVENT, onEditLogged);
    return () => {
      window.removeEventListener(LOG_ENTRY_EVENT, open);
      window.removeEventListener(LOG_FEEDBACK_EVENT, onFeedback);
      window.removeEventListener(EDIT_LOGGED_EVENT, onEditLogged);
    };
  }, [router]);

  function openLog() {
    setLogOptions({ date: logDate });
    setLogOpen(true);
  }
  function closeLog() {
    setLogOpen(false);
    if (legacyMeal) {
      const next = new URLSearchParams(searchParams.toString());
      next.delete("log");
      router.replace(`${pathname}${next.size ? `?${next}` : ""}`, {
        scroll: false,
      });
    }
  }

  return (
    <ShellPanels userId={user.id}>
      <div className="group/shell flex h-dvh bg-background text-foreground">
        <a
          className="fixed -top-20 left-4 z-[200] bg-foreground px-[18px] py-3 whitespace-nowrap text-background focus:top-3"
          href="#app-content"
        >
          Skip to content
        </a>
        <aside
          className={cn(
            "hidden flex-[0_0_224px] flex-col border-r border-border bg-background lg:flex",
            collapsed && "basis-20",
          )}
        >
          <div
            className={cn(
              "flex min-h-[72px] items-center gap-2 pr-4 pl-5",
              collapsed && "flex-col px-0 pt-4 pb-0",
            )}
          >
            <Link
              href="/today"
              aria-label="Mizan Today"
              className="flex items-center gap-[9px] text-[21px] font-semibold tracking-[-0.03em]"
            >
              <Image
                src={logoTransparent}
                alt=""
                width={32}
                height={32}
                priority
              />
              {!collapsed && <span>Mizan</span>}
            </Link>
            <button
              className={cn("icon-button", !collapsed && "ml-auto")}
              onClick={() => setCollapsed(!collapsed)}
              aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"}
            >
              {collapsed ? (
                <PanelLeftOpen size={17} />
              ) : (
                <PanelLeftClose size={17} />
              )}
            </button>
          </div>
          <div
            className={
              collapsed ? "px-3 pt-[18px] pb-4" : "px-[18px] pt-[22px] pb-4"
            }
          >
            <button
              className={cn("btn-primary w-full", collapsed && "px-0 py-3")}
              onClick={openLog}
              aria-label="Log an entry"
            >
              <Plus size={20} />
              {!collapsed && "Log entry"}
            </button>
          </div>
          <nav aria-label="Primary" className="grid gap-[5px] px-3">
            {SPINE.map((item) => (
              <NavigationLink
                key={item.href}
                item={item}
                collapsed={collapsed}
              />
            ))}
          </nav>
          <div className={cn("mt-auto", collapsed ? "p-3" : "p-3")}>
            <Link
              href="/profile"
              className={cn(
                "flex min-h-12 items-center gap-2.5 border-t border-border px-2 pt-3 transition-colors hover:bg-muted rounded-[3px]",
                collapsed && "justify-center px-0",
              )}
              aria-label="Your profile"
            >
              <UserMark user={user} />
              {!collapsed && (
                <>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-[13px] font-semibold">
                      {user.name || user.email}
                    </span>
                    <span className="block truncate text-[11px] text-muted-foreground">
                      Profile &amp; Settings
                    </span>
                  </span>
                  <ChevronRight
                    size={15}
                    className="shrink-0 text-muted-foreground"
                    aria-hidden="true"
                  />
                </>
              )}
            </Link>
          </div>
        </aside>
        <div className="flex h-full min-w-0 flex-1 flex-col">
          {user.impersonation && (
            <ImpersonationBanner
              impersonation={user.impersonation}
              userName={user.name || user.email}
            />
          )}
          <header className="flex min-h-[72px] shrink-0 items-center gap-3 border-b border-border px-8 max-lg:min-h-16 max-lg:px-6 max-sm:px-[18px]">
            {/* On a phone it takes the room the buttons leave, and the name wraps out of sight when that is too little. */}
            <div className="min-w-7 shrink-0 max-md:flex-1 max-md:basis-7 lg:hidden">
              <Link
                href="/today"
                className="flex h-11 w-fit max-w-full flex-wrap gap-x-2 overflow-hidden text-[19px] font-semibold"
              >
                <span className="flex h-11 items-center">
                  <Image src={logoTransparent} alt="" width={28} height={28} />
                </span>
                <span className="flex h-11 items-center">Mizan</span>
              </Link>
            </div>
            <CommandPalette isAdmin={user.role === "admin"} date={logDate} />
            <div className="ml-auto flex min-w-0 items-center gap-2">
              <AssistantLauncher />
              <HouseholdSwitcher />
              <NotificationBell />
              <Popover open={accountOpen} onOpenChange={setAccountOpen}>
                <PopoverTrigger asChild>
                  <button
                    className="flex min-h-11 shrink-0 items-center gap-2 rounded-[3px] p-1.5 text-[13px] hover:bg-muted hover:text-foreground"
                    aria-label="Account"
                  >
                    <UserMark user={user} />
                    <span className="max-sm:hidden">
                      {user.name?.split(" ")[0] || "Account"}
                    </span>
                    <ChevronDown size={14} />
                  </button>
                </PopoverTrigger>
                <PopoverContent
                  align="end"
                  className="w-[244px] rounded-[3px] p-1.5"
                >
                  <div className="px-3 py-3 border-b mb-1">
                    <p className="font-medium text-sm truncate">
                      {user.name || "Your account"}
                    </p>
                    <p className="text-xs text-muted-foreground mt-1 break-all">
                      {user.email}
                    </p>
                  </div>
                  {USER_MENU.filter(
                    (item) => !item.adminOnly || user.role === "admin",
                  ).map((item) => (
                    <Link
                      key={item.href}
                      href={item.href}
                      onClick={() => setAccountOpen(false)}
                      className={ACCOUNT_LINK}
                    >
                      <Icon name={item.icon} size={16} />
                      {item.label}
                    </Link>
                  ))}
                  <button
                    onClick={() => {
                      setAccountOpen(false);
                      setConfirmSignOut(true);
                    }}
                    className={cn(
                      ACCOUNT_LINK,
                      "mt-1 border-t text-destructive hover:bg-danger-wash hover:text-destructive",
                    )}
                  >
                    <LogOut size={16} />
                    Sign out
                  </button>
                </PopoverContent>
              </Popover>
            </div>
          </header>
          {/* Positioned, so a hidden label inside scrolls with it and the page never outgrows the screen. */}
          <div
            id="app-content"
            tabIndex={-1}
            className="relative min-h-0 flex-1 scroll-pt-6 overflow-auto px-10 pt-[38px] pb-12 max-xl:px-7 max-xl:pt-8 max-xl:pb-11 max-lg:pb-[calc(100px+env(safe-area-inset-bottom,0px))] max-sm:px-5 max-sm:pt-7"
          >
            {/* A page marked data-fill is as tall as the room it has, and scrolls inside itself. */}
            <div className="mx-auto w-full max-w-[1240px] has-[>[data-fill]]:h-full">
              {children}
            </div>
          </div>
          {/* The bottom bar belongs to the page, so a docked panel keeps it off its composer. */}
          <nav
            aria-label="Primary mobile"
            className="hidden max-lg:fixed max-lg:inset-x-0 max-lg:bottom-0 max-lg:z-30 max-lg:flex max-lg:items-stretch max-lg:border-t max-lg:border-border max-lg:bg-background max-lg:px-2.5 max-lg:pt-1.5 max-lg:pb-[calc(8px+env(safe-area-inset-bottom,0px))] md:max-lg:group-has-[>[data-side-panel]:not([hidden])]/shell:end-[420px]"
          >
            {SPINE.slice(0, 2).map((item) => (
              <NavigationLink key={item.href} item={item} mobile />
            ))}
            <button
              className="flex flex-1 items-center justify-center"
              onClick={openLog}
              aria-label="Log an entry"
            >
              <span className="flex h-12 w-[50px] items-center justify-center rounded-[3px] bg-foreground text-background">
                <Plus size={24} />
              </span>
              <span className="sr-only">Log</span>
            </button>
            {SPINE.slice(2).map((item) => (
              <NavigationLink key={item.href} item={item} mobile />
            ))}
          </nav>
        </div>
        <AssistantPanel />
        <NotificationsPanel />
        <GamificationToaster {...feedback} />
        {(logOpen || legacyMeal) && (
          <LogSheet
            onClose={closeLog}
            initialKind={legacyMeal ? "meal" : logOptions.kind}
            initialDate={legacyMeal ? logDate : (logOptions.date ?? logDate)}
            initialMealType={logOptions.mealType}
            initialRecipe={logOptions.recipe}
            initialWorkout={logOptions.workout}
          />
        )}
        {editing?.drink && (
          <EditDrink
            key={editing.id}
            drink={{
              id: editing.id,
              name: editing.name,
              volumeMl: editing.volumeMl ?? 0,
            }}
            onClose={() => setEditing(null)}
          />
        )}
        {editing && !editing.drink && (
          <EditLogEntry
            key={editing.id}
            id={editing.id}
            name={editing.name}
            amountGrams={editing.amountGrams}
            servings={editing.servings ?? 1}
            mealType={editing.mealType}
            date={editing.date}
            today={today}
            open
            onOpenChange={(next) => {
              if (!next) setEditing(null);
            }}
          />
        )}
        <SignOutDialog
          open={confirmSignOut}
          onClose={() => setConfirmSignOut(false)}
        />
      </div>
    </ShellPanels>
  );
}

/** The side panels' host, then each panel's own state: one panel is open at a time. */
function ShellPanels({
  userId,
  children,
}: {
  userId: string;
  children: React.ReactNode;
}) {
  return (
    <SidePanelProvider userId={userId}>
      <AssistantProvider userId={userId}>
        <NotificationsProvider>{children}</NotificationsProvider>
      </AssistantProvider>
    </SidePanelProvider>
  );
}
