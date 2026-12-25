"use client";

import { useState, type ComponentType, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { ArrowUpRight, Globe } from "lucide-react";
import {
  FacebookIcon,
  GoogleDocsIcon,
  InstagramIcon,
  PinterestIcon,
  TikTokIcon,
  XSiteIcon,
  YouTubeIcon,
} from "@/components/ui/brand-icons";
import type { Recipe } from "@/data/recipe";
import { clientApi } from "@/lib/api.client";
import { recipeUpdateBody } from "@/lib/recipes/recipe-update";
import { appToast, getErrorMessage } from "@/lib/toast";
import SourceFields, {
  newSource,
  sourcesToSend,
  type SourceDraft,
} from "./SourceFields";

/** The mark and the verb for each site the API names (RecipeSourceRules). */
const SITES: Record<
  string,
  { Mark: ComponentType<{ className?: string }>; verb: string }
> = {
  youtube: { Mark: YouTubeIcon, verb: "Watch on" },
  instagram: { Mark: InstagramIcon, verb: "Watch on" },
  tiktok: { Mark: TikTokIcon, verb: "Watch on" },
  facebook: { Mark: FacebookIcon, verb: "Open on" },
  pinterest: { Mark: PinterestIcon, verb: "Open on" },
  x: { Mark: XSiteIcon, verb: "Open on" },
  "google-docs": { Mark: GoogleDocsIcon, verb: "Open in" },
};
const OTHER_SITE = { Mark: Globe, verb: "Read on" };

/**
 * Where the recipe comes from (#356): one row for each video, page or document.
 * With none, a reader sees nothing and the owner can add one.
 */
export default function RecipeSources({ recipe }: { recipe: Recipe }) {
  const sources = recipe.sources ?? [];
  const [drafts, setDrafts] = useState<SourceDraft[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const router = useRouter();

  if (sources.length === 0 && !recipe.isOwner) return null;

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !drafts) return;
    setBusy(true);
    setError("");
    try {
      await clientApi(`/api/Recipes/${recipe.id}`, {
        method: "PUT",
        body: recipeUpdateBody(recipe, { sources: sourcesToSend(drafts) }),
      });
      setDrafts(null);
      router.refresh();
      appToast.success("Sources saved");
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not save the sources."));
    } finally {
      setBusy(false);
    }
  }

  function edit() {
    setError("");
    setDrafts(
      sources.length > 0
        ? sources.map((source) => newSource(source.url, source.label ?? ""))
        : [newSource()],
    );
  }

  if (drafts)
    return (
      <form
        onSubmit={save}
        aria-label="Sources"
        className="mb-8 border-y border-border py-5"
      >
        <fieldset disabled={busy}>
          <SourceFields sources={drafts} onChange={setDrafts} />
          {error && (
            <p role="alert" className="mt-3 text-sm text-destructive">
              {error}
            </p>
          )}
          <div className="mt-4 flex gap-3">
            <button type="submit" className="btn-primary">
              {busy ? "Saving…" : "Save sources"}
            </button>
            <button
              type="button"
              className="btn-secondary"
              onClick={() => setDrafts(null)}
            >
              Cancel
            </button>
          </div>
        </fieldset>
      </form>
    );

  return (
    <section aria-label="Sources" className="mb-8">
      {sources.length > 0 && (
        <ul className="border-t border-border">
          {sources.map((source) => {
            const { Mark, verb } = SITES[source.site ?? ""] ?? OTHER_SITE;
            const place = `${verb} ${source.siteName}`;
            return (
              <li key={source.url}>
                <a
                  href={source.url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="ledger-row group outline-offset-2 transition-colors duration-fast hover:bg-muted"
                >
                  <Mark className="size-5 shrink-0" />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium">
                      {source.label ?? place}
                    </span>
                    {source.label && (
                      <span className="block truncate text-[13px] text-muted-foreground">
                        {place}
                      </span>
                    )}
                  </span>
                  <ArrowUpRight
                    className="size-4 shrink-0 text-muted-foreground group-hover:text-foreground"
                    strokeWidth={1.7}
                    aria-hidden="true"
                  />
                  <span className="sr-only">(opens in a new tab)</span>
                </a>
              </li>
            );
          })}
        </ul>
      )}
      {recipe.isOwner && (
        <button type="button" className="text-link mt-1" onClick={edit}>
          {sources.length > 0 ? "Edit sources" : "Add a source"}
        </button>
      )}
    </section>
  );
}
