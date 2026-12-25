"use client";

import { useRef, useState, useEffect } from "react";
import Link from "next/link";
import { ChevronRight } from "lucide-react";
import { cn } from "@/lib/utils";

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

export const SECTION_IDS = SECTIONS.map((section) => section.id);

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
export function SectionNav({ active: inView }: { active: SectionId }) {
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

export function Section({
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

export function SavedNote({ text }: { text: string }) {
  return (
    <span
      role="status"
      className="min-w-12 shrink-0 text-xs whitespace-nowrap text-teal"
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

export function LinkRow({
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
