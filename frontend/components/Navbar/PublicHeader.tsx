"use client";

import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";
import { ChevronRight } from "lucide-react";
import { useSession } from "@/components/SessionProvider";
import {
  Drawer,
  DrawerBody,
  DrawerCloseButton,
  DrawerContent,
  DrawerDescription,
  DrawerHeader,
  DrawerTitle,
} from "@/components/ui/drawer";
import { Icon } from "@/components/ui/icon";
import { cn } from "@/lib/utils";
import logoTransparent from "@/public/logo_transparent.png";

/** The few places a visitor goes from the public pages. */
export const PUBLIC_LINKS = [
  { href: "/recipes", label: "Recipes" },
  { href: "/#pricing", label: "Pricing" },
  { href: "/profile/mcp", label: "Connected apps" },
] as const;

function isCurrent(pathname: string | null, href: string) {
  if (!pathname || href.includes("#")) return false;
  return pathname === href || pathname.startsWith(`${href}/`);
}

/**
 * The header of the public pages (landing, recipes signed out, sign-in,
 * contact): the wordmark, three text links and the way in. The app and the
 * admin console draw their own shells and never render this.
 */
export function PublicHeader() {
  const pathname = usePathname();
  const { data } = useSession();
  const signedIn = Boolean(data?.user);
  // The menu remembers the page it was opened on, so a navigation closes it.
  const [menuPath, setMenuPath] = useState<string | null>(null);
  const menuOpen = menuPath !== null && menuPath === pathname;
  const setMenuOpen = (open: boolean) => setMenuPath(open ? pathname : null);

  return (
    <header className="sticky top-0 z-40 border-b border-border bg-background">
      <div className="mx-auto flex min-h-16 max-w-7xl items-center justify-between gap-4 px-4 sm:px-6 lg:px-8">
        <Link
          href="/"
          className="-ml-2 flex min-h-11 items-center gap-2.5 rounded-md px-2"
        >
          <Image
            src={logoTransparent}
            alt=""
            width={28}
            height={28}
            className="rounded-md"
          />
          <span className="text-[19px] font-semibold tracking-[-0.03em] text-foreground">
            Mizan
          </span>
        </Link>

        <nav aria-label="Site" className="hidden items-center gap-1 md:flex">
          {PUBLIC_LINKS.map((link) => {
            const current = isCurrent(pathname, link.href);
            return (
              <Link
                key={link.href}
                href={link.href}
                aria-current={current ? "page" : undefined}
                className={cn(
                  "flex min-h-11 items-center border-b-2 border-transparent px-3 text-sm text-muted-foreground transition-[color,border-color] hover:text-foreground",
                  current && "border-foreground font-semibold text-foreground",
                )}
              >
                {link.label}
              </Link>
            );
          })}
        </nav>

        <div className="hidden items-center gap-2 md:flex">
          {signedIn ? (
            <Link href="/today" className="btn-primary">
              Open app
            </Link>
          ) : (
            <>
              <Link
                href="/login"
                className="flex min-h-11 items-center px-3 text-sm font-medium text-foreground hover:text-chart-1"
              >
                Sign in
              </Link>
              <Link href="/register" className="btn-primary">
                Get started
              </Link>
            </>
          )}
        </div>

        <button
          type="button"
          className="icon-button text-foreground md:hidden"
          onClick={() => setMenuOpen(true)}
          aria-label="Open menu"
          aria-expanded={menuOpen}
          aria-haspopup="dialog"
          data-testid="nav-mobile-toggle"
        >
          <Icon name="menu" size={20} aria-hidden="true" />
        </button>
      </div>

      <Drawer open={menuOpen} onOpenChange={setMenuOpen}>
        <DrawerContent data-testid="nav-mobile-menu">
          <DrawerHeader>
            <div className="min-w-0 flex-1 py-2.5">
              <DrawerTitle>Mizan</DrawerTitle>
              <DrawerDescription className="sr-only">
                Pages and sign-in
              </DrawerDescription>
            </div>
            <DrawerCloseButton label="Close menu" />
          </DrawerHeader>
          <DrawerBody className="pt-1">
            <nav aria-label="Site">
              {PUBLIC_LINKS.map((link) => (
                <Link
                  key={link.href}
                  href={link.href}
                  onClick={() => setMenuOpen(false)}
                  aria-current={
                    isCurrent(pathname, link.href) ? "page" : undefined
                  }
                  className="ledger-row justify-between text-[15px] text-foreground aria-[current=page]:font-semibold"
                >
                  {link.label}
                  <ChevronRight
                    size={18}
                    className="text-muted-foreground"
                    aria-hidden="true"
                  />
                </Link>
              ))}
            </nav>
            <div className="mt-6 flex gap-3">
              {signedIn ? (
                <Link
                  href="/today"
                  onClick={() => setMenuOpen(false)}
                  className="btn-primary flex-1"
                >
                  Open app
                </Link>
              ) : (
                <>
                  <Link
                    href="/login"
                    onClick={() => setMenuOpen(false)}
                    className="btn-secondary flex-1"
                  >
                    Sign in
                  </Link>
                  <Link
                    href="/register"
                    onClick={() => setMenuOpen(false)}
                    className="btn-primary flex-1"
                  >
                    Get started
                  </Link>
                </>
              )}
            </div>
          </DrawerBody>
        </DrawerContent>
      </Drawer>
    </header>
  );
}
