"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { activeCoachingTab, COACHING_TABS } from "./tabs";

/**
 * One header for the coaching pages: the title, one line saying what this
 * page is for, and the three pages as links (aria-current, not JS tabs), so
 * each is its own address and Back works as expected.
 */
export function CoachingHeader({ lead }: { lead: string }) {
  const active = activeCoachingTab(usePathname());
  return (
    <>
      <header className="log-page-header">
        <div>
          <h1>Coaching</h1>
          <p className="mt-1.5 text-muted-foreground">{lead}</p>
        </div>
      </header>
      <nav aria-label="Coaching" className="period-tabs overflow-x-auto">
        {COACHING_TABS.map((tab) => (
          <Link
            key={tab.href}
            href={tab.href}
            aria-current={active === tab.href ? "page" : undefined}
            className="shrink-0 whitespace-nowrap"
          >
            {tab.label}
          </Link>
        ))}
      </nav>
    </>
  );
}
