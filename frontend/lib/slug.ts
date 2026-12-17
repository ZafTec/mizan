import { permanentRedirect } from "next/navigation";

/**
 * Records are named in page addresses by their slug, never their id (#279). A record saved before slugs has
 * none until the deploy fills it in, and is named by its id until then.
 */
export function slugOf(record: { id: string; slug?: string | null }): string {
  return record.slug || record.id;
}

/**
 * Moves an address opened with an old id, or with a slug in other letters, to the record's own address, so a
 * link shared or stored before slugs keeps working. `path` builds the address from the slug; `query` carries
 * the search parameters the page was opened with.
 */
export function redirectToSlug(
  key: string,
  record: { slug?: string | null },
  path: (slug: string) => string,
  query?: Record<string, string | string[] | undefined>,
): void {
  if (!record.slug || key === record.slug) return;
  const search = new URLSearchParams();
  for (const [name, value] of Object.entries(query ?? {})) {
    for (const item of Array.isArray(value)
      ? value
      : value === undefined
        ? []
        : [value]) {
      search.append(name, item);
    }
  }
  const tail = search.size > 0 ? `?${search}` : "";
  permanentRedirect(`${path(encodeURIComponent(record.slug))}${tail}`);
}
