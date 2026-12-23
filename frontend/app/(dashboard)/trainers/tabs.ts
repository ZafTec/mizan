/** The three coaching pages; More's Coaching link opens the first. */
export const COACHING_TABS = [
  { href: "/trainers", label: "Find a coach" },
  { href: "/trainers/my-trainer", label: "My coach" },
  { href: "/trainers/requests", label: "Requests" },
] as const;

/** The tab a path belongs to: the longest href it starts with. */
export function activeCoachingTab(pathname: string | null): string | null {
  if (!pathname) return null;
  return (
    COACHING_TABS.map((tab) => tab.href)
      .filter((href) => pathname === href || pathname.startsWith(`${href}/`))
      .sort((a, b) => b.length - a.length)[0] ?? null
  );
}
