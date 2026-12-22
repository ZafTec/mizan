"use client";

import type { User } from "@/lib/auth";
import Link from "next/link";
import Image from "next/image";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { ChevronDown } from "lucide-react";
import { SignOutDialog } from "@/components/SignOutDialog";
import { Icon, type IconName } from "@/components/ui/icon";
import { cn } from "@/lib/utils";

interface NavbarContentProps {
  user: User | null;
}

interface NavItem {
  href: string;
  label: string;
  icon: IconName;
}

function UserAvatar({ user }: { user: User }) {
  if (user.image) {
    return (
      <div className="relative h-8 w-8 overflow-hidden rounded-full border border-border">
        <Image
          src={user.image}
          alt={user.name || user.email || "User"}
          fill
          sizes="32px"
          className="object-cover"
        />
      </div>
    );
  }

  return (
    <div className="flex h-8 w-8 items-center justify-center rounded-full border border-border bg-muted text-xs font-semibold text-foreground">
      {user.email?.charAt(0).toUpperCase() || "U"}
    </div>
  );
}

function NavLink({
  item,
  onClick,
  mobile = false,
}: {
  item: NavItem;
  onClick?: () => void;
  mobile?: boolean;
}) {
  const pathname = usePathname();
  const isActive =
    pathname === item.href || pathname?.startsWith(`${item.href}/`);

  return (
    <Link
      href={item.href}
      onClick={onClick}
      className={cn(
        "group flex items-center gap-2.5 px-3 py-2 text-sm font-medium rounded-[3px] transition-colors duration-fast",
        isActive
          ? "bg-muted text-foreground font-semibold"
          : "text-muted-foreground hover:bg-muted hover:text-foreground",
        mobile && "w-full min-h-11",
      )}
    >
      <span
        className={
          mobile
            ? "inline-flex h-9 w-9 items-center justify-center text-charcoal-blue-700 dark:text-charcoal-blue-300"
            : cn(
                "flex h-5 w-5 items-center justify-center text-charcoal-blue-400 dark:text-charcoal-blue-500",
                isActive
                  ? "text-brand-600 dark:text-brand-300"
                  : "group-hover:text-charcoal-blue-900 dark:group-hover:text-white",
              )
        }
      >
        <Icon name={item.icon} size={16} aria-hidden="true" />
      </span>
      <span>{item.label}</span>
    </Link>
  );
}

export default function NavbarContent({ user }: NavbarContentProps) {
  const [menuOpen, setMenuOpen] = useState(false);
  const [showLogoutModal, setShowLogoutModal] = useState(false);
  const [userMenuOpen, setUserMenuOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  const userMenuRef = useRef<HTMLDivElement>(null);

  const primaryItems: NavItem[] = [
    { href: "/ingredients", label: "Foods", icon: "search" },
    { href: "/recipes", label: "Recipes", icon: "cookingPot" },
    ...(user
      ? [{ href: "/meals", label: "Meals", icon: "flame" as const }]
      : []),
    ...(user?.role === "admin"
      ? [{ href: "/admin", label: "Admin", icon: "shieldCheck" as const }]
      : []),
  ];

  const accountItems: NavItem[] = user
    ? [
        { href: "/profile", label: "Overview", icon: "home" },
        { href: "/profile/settings", label: "Settings", icon: "user" },
        { href: "/profile/mcp", label: "Connected apps", icon: "bot" },
        { href: "/profile/sessions", label: "Sessions", icon: "lock" },
      ]
    : [];

  const roleLabel = user?.role && user.role !== "user" ? user.role : null;

  useEffect(() => {
    document.body.style.overflow = menuOpen ? "hidden" : "";

    return () => {
      document.body.style.overflow = "";
    };
  }, [menuOpen]);

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (
        menuRef.current &&
        !menuRef.current.contains(event.target as Node) &&
        !(event.target as HTMLElement).closest(
          "button[data-testid='nav-mobile-toggle']",
        )
      ) {
        setMenuOpen(false);
      }

      if (
        userMenuRef.current &&
        !userMenuRef.current.contains(event.target as Node) &&
        !(event.target as HTMLElement).closest(
          "button[data-testid='nav-user-trigger']",
        )
      ) {
        setUserMenuOpen(false);
      }
    };

    if (menuOpen || userMenuOpen) {
      document.addEventListener("mousedown", handleClickOutside);
    }

    return () => {
      document.removeEventListener("mousedown", handleClickOutside);
    };
  }, [menuOpen, userMenuOpen]);

  useEffect(() => {
    if (!menuOpen && !userMenuOpen) {
      return;
    }

    const handleEscape = (event: KeyboardEvent) => {
      if (event.key !== "Escape") {
        return;
      }

      setMenuOpen(false);
      setUserMenuOpen(false);
    };

    window.addEventListener("keydown", handleEscape);
    return () => window.removeEventListener("keydown", handleEscape);
  }, [menuOpen, userMenuOpen]);

  function closeMenu() {
    setMenuOpen(false);
  }

  function closeAllMenus() {
    setMenuOpen(false);
    setUserMenuOpen(false);
  }

  function toggleUserMenu() {
    setMenuOpen(false);
    setUserMenuOpen((open) => !open);
  }

  function toggleMobileMenu() {
    setUserMenuOpen(false);
    setMenuOpen((open) => !open);
  }

  return (
    <>
      <SignOutDialog
        open={showLogoutModal}
        onClose={() => setShowLogoutModal(false)}
      />

      <div className="flex items-center gap-2" data-testid="navbar">
        <nav className="hidden items-center gap-1 md:flex">
          {primaryItems.map((item) => (
            <NavLink key={item.href} item={item} />
          ))}
        </nav>

        <div className="hidden items-center gap-2 md:flex">
          {user ? (
            <div className="relative z-60">
              <button
                type="button"
                data-testid="nav-user-trigger"
                onClick={toggleUserMenu}
                aria-expanded={userMenuOpen}
                aria-haspopup="menu"
                className="group flex items-center gap-2 rounded-[3px] border border-border bg-card px-2 py-1 text-sm text-foreground transition-colors hover:bg-muted"
              >
                <UserAvatar user={user} />
                <div className="hidden text-left sm:block">
                  <p className="max-w-28 truncate font-medium text-charcoal-blue-900 dark:text-charcoal-blue-50">
                    {user.name || user.email}
                  </p>
                  {roleLabel ? (
                    <p className="max-w-28 truncate text-[11px] text-charcoal-blue-500 dark:text-charcoal-blue-400">
                      {roleLabel}
                    </p>
                  ) : null}
                </div>
                <ChevronDown
                  className={cn(
                    "h-4 w-4 text-charcoal-blue-400 transition-transform duration-medium dark:text-charcoal-blue-500",
                    userMenuOpen && "rotate-180",
                  )}
                  aria-hidden="true"
                />
              </button>

              {userMenuOpen && (
                <div
                  ref={userMenuRef}
                  data-testid="nav-user-menu"
                  className="absolute right-0 top-[calc(100%+0.5rem)] z-70 mt-0 w-60 overflow-hidden rounded-[3px] border border-border bg-popover p-1.5 animate-fade-up"
                >
                  <div className="mb-1 rounded-md px-3 py-2.5">
                    <p className="truncate text-sm font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-50">
                      {user.name || user.email}
                    </p>
                    <p className="truncate text-xs text-charcoal-blue-500 dark:text-charcoal-blue-400">
                      {user.email}
                    </p>
                  </div>
                  <div className="space-y-1">
                    {accountItems.map((item) => (
                      <NavLink
                        key={item.href}
                        item={item}
                        onClick={closeAllMenus}
                        mobile
                      />
                    ))}
                  </div>
                  <div className="mt-1 border-t border-charcoal-blue-200/70 pt-1.5 dark:border-white/10">
                    <button
                      onClick={() => {
                        closeAllMenus();
                        setShowLogoutModal(true);
                      }}
                      className="flex w-full items-center gap-3 rounded-[3px] px-3 py-2 text-sm font-medium text-destructive transition-colors hover:bg-danger-wash"
                    >
                      <span>Sign out</span>
                    </button>
                  </div>
                </div>
              )}
            </div>
          ) : (
            <>
              <Link
                href="/login"
                className="px-4 py-2 text-sm font-medium text-charcoal-blue-600 transition-colors hover:text-charcoal-blue-900 dark:text-charcoal-blue-300 dark:hover:text-white"
              >
                Sign In
              </Link>
              <Link href="/register" className="btn-primary">
                Get Started
              </Link>
            </>
          )}
        </div>

        <button
          type="button"
          className="inline-flex items-center justify-center rounded-[3px] border border-border bg-card h-11 w-11 text-foreground hover:bg-muted md:hidden relative z-100"
          onClick={toggleMobileMenu}
          aria-label="Toggle navigation menu"
          aria-expanded={menuOpen}
          aria-controls="mobile-nav-menu"
          data-testid="nav-mobile-toggle"
        >
          <Icon name={menuOpen ? "x" : "menu"} size={18} aria-hidden="true" />
        </button>

        {menuOpen && (
          <>
            <div
              className="animate-overlay-in fixed inset-0 z-80 bg-charcoal-blue-950/30 backdrop-blur-[2px] md:hidden"
              onClick={closeMenu}
            />
            <div
              ref={menuRef}
              id="mobile-nav-menu"
              data-testid="nav-mobile-menu"
              className="fixed inset-x-3 top-24 z-90 overflow-hidden rounded-md border border-charcoal-blue-200 bg-white p-4 animate-fade-up md:hidden dark:border-white/10 dark:bg-charcoal-blue-950"
            >
              <nav className="space-y-1">
                {primaryItems.map((item) => (
                  <NavLink
                    key={item.href}
                    item={item}
                    onClick={closeAllMenus}
                    mobile
                  />
                ))}
                {accountItems.map((item) => (
                  <NavLink
                    key={item.href}
                    item={item}
                    onClick={closeAllMenus}
                    mobile
                  />
                ))}
              </nav>

              <div className="mt-4 border-t border-charcoal-blue-200/70 pt-4 dark:border-white/10">
                {user ? (
                  <div className="flex items-center justify-between gap-3 rounded-md border border-charcoal-blue-200 bg-charcoal-blue-50 p-3 dark:border-white/10 dark:bg-charcoal-blue-900">
                    <div className="flex items-center gap-3">
                      <UserAvatar user={user} />
                      <div>
                        <p className="text-sm font-semibold text-charcoal-blue-900 dark:text-charcoal-blue-50">
                          {user.name || user.email}
                        </p>
                        <p className="text-xs text-charcoal-blue-500 dark:text-charcoal-blue-400">
                          Signed in
                        </p>
                      </div>
                    </div>
                    <button
                      onClick={() => {
                        closeAllMenus();
                        setShowLogoutModal(true);
                      }}
                      className="btn-ghost-destructive"
                    >
                      Sign out
                    </button>
                  </div>
                ) : (
                  <div className="flex gap-2">
                    <Link
                      href="/login"
                      onClick={closeAllMenus}
                      className="btn-secondary flex-1"
                    >
                      Sign In
                    </Link>
                    <Link
                      href="/register"
                      onClick={closeAllMenus}
                      className="btn-primary flex-1"
                    >
                      Get Started
                    </Link>
                  </div>
                )}
              </div>
            </div>
          </>
        )}
      </div>
    </>
  );
}
