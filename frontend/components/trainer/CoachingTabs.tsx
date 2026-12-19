"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const TABS = [
  { href: "/trainers", label: "Browse trainers" },
  { href: "/trainers/my-trainer", label: "My coach" },
  { href: "/trainers/requests", label: "Requests" },
] as const;

export function CoachingTabs() {
  const pathname = usePathname();
  return (
    <nav aria-label="Coaching sections" className="period-tabs">
      {TABS.map((tab) => {
        const active =
          tab.href === "/trainers"
            ? pathname === "/trainers"
            : pathname?.startsWith(tab.href);
        return (
          <Link
            key={tab.href}
            href={tab.href}
            aria-current={active ? "page" : undefined}
          >
            {tab.label}
          </Link>
        );
      })}
    </nav>
  );
}
