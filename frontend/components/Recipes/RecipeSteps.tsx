"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import type { Recipe } from "@/data/recipe";
import { clientApi } from "@/lib/api.client";
import {
  groupSteps,
  newRow,
  notesFrom,
  rowsFrom,
  stepsFrom,
  type RecipeStep,
} from "@/lib/recipes/step-rows";
import { slugOf } from "@/lib/slug";
import { appToast, getErrorMessage } from "@/lib/toast";
import StepsEditor, { type MethodDraft } from "./StepsEditor";

/**
 * How to make the recipe (#360): numbered steps under the parts they belong to,
 * each with the amounts it needs, so nobody scrolls back to the ingredients.
 * With none, a reader sees nothing and the owner can write them.
 */
export default function RecipeSteps({ recipe }: { recipe: Recipe }) {
  const { steps, notes } = recipe;
  const [draft, setDraft] = useState<MethodDraft | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const router = useRouter();

  if (steps.length === 0 && notes.length === 0 && !recipe.isOwner) return null;

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !draft) return;
    setBusy(true);
    setError("");
    try {
      await clientApi(`/api/Recipes/${recipe.id}/steps`, {
        method: "PUT",
        body: { steps: stepsFrom(draft.rows), notes: notesFrom(draft.notes) },
      });
      setDraft(null);
      router.refresh();
      appToast.success("Steps saved");
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not save the steps."));
    } finally {
      setBusy(false);
    }
  }

  function edit() {
    setError("");
    setDraft({
      rows: steps.length > 0 ? rowsFrom(steps) : [newRow()],
      notes: notes.join("\n"),
    });
  }

  return (
    <section
      id="steps"
      aria-labelledby="steps-title"
      className="mt-10 scroll-mt-6"
    >
      <header className="log-section-header">
        <h2 id="steps-title">Instructions</h2>
        {!draft && (
          <div className="flex gap-5">
            {steps.length > 0 && (
              <Link
                href={`/recipes/${slugOf(recipe)}/cook`}
                className="text-link"
              >
                Cook step by step
              </Link>
            )}
            {recipe.isOwner && (
              <button type="button" className="text-link" onClick={edit}>
                {steps.length > 0 ? "Edit steps" : "Write the steps"}
              </button>
            )}
          </div>
        )}
      </header>
      {draft ? (
        <form onSubmit={save} aria-label="Instructions" className="mt-4">
          <fieldset disabled={busy}>
            <StepsEditor value={draft} onChange={setDraft} />
            {error && (
              <p role="alert" className="mt-3 text-sm text-destructive">
                {error}
              </p>
            )}
            <div className="mt-4 flex gap-3">
              <button type="submit" className="btn-primary">
                {busy ? "Saving…" : "Save steps"}
              </button>
              <button
                type="button"
                className="btn-secondary"
                onClick={() => setDraft(null)}
              >
                Cancel
              </button>
            </div>
          </fieldset>
        </form>
      ) : steps.length === 0 && notes.length === 0 ? (
        <p className="log-empty text-sm text-muted-foreground">
          No steps yet. Write them here, or ask your assistant to.
        </p>
      ) : (
        <Method steps={steps} notes={notes} />
      )}
    </section>
  );
}

function Method({ steps, notes }: { steps: RecipeStep[]; notes: string[] }) {
  const estimates = steps.filter((step) => step.estimated).length;
  // Said once for the whole method, or beside the steps it is true of.
  const allEstimated = estimates > 0 && estimates === steps.length;
  return (
    <>
      {allEstimated && (
        <p role="note" className="mt-4 text-sm text-muted-foreground">
          These steps are an estimate. The recipe&rsquo;s source gives none.
        </p>
      )}
      {groupSteps(steps).map((group) => (
        <div
          key={group.steps[0].number}
          className={
            group.section ? "mt-7 first-of-type:mt-5" : "first-of-type:mt-0"
          }
        >
          {group.section && (
            <h3 className="border-b border-border pb-2 text-[13px] font-semibold">
              {group.section}
            </h3>
          )}
          <ol
            start={group.steps[0].number}
            aria-label={group.section ?? "Steps"}
          >
            {group.steps.map(({ step, number }) => (
              <li
                key={number}
                className="grid grid-cols-[1.75rem_minmax(0,1fr)] border-b border-border py-4"
              >
                <span
                  aria-hidden="true"
                  className="text-base leading-relaxed font-semibold tabular-nums"
                >
                  {number}
                </span>
                <div className="max-w-prose">
                  <p className="text-base leading-relaxed break-words">
                    {step.text}
                  </p>
                  <StepAmounts step={step} />
                  {step.estimated && !allEstimated && (
                    <p className="mt-1.5 text-sm text-muted-foreground">
                      Estimated, not in the source
                    </p>
                  )}
                </div>
              </li>
            ))}
          </ol>
        </div>
      ))}
      {notes.length > 0 && (
        <div className="mt-7">
          <h3 className="border-b border-border pb-2 text-[13px] font-semibold">
            Notes
          </h3>
          <RecipeNotes notes={notes} className="pt-4" />
        </div>
      )}
    </>
  );
}

/** What this step needs from the ingredients, when its own words do not say how much. */
export function StepAmounts({
  step,
  className = "mt-1.5 text-sm",
}: {
  step: RecipeStep;
  className?: string;
}) {
  if (step.ingredients.length === 0) return null;
  return (
    <ul
      aria-label="Amounts for this step"
      className={`flex flex-wrap gap-x-4 gap-y-1 text-muted-foreground ${className}`}
    >
      {step.ingredients.map((line) => (
        <li key={line.name}>
          <span className="font-medium text-foreground tabular-nums">
            {line.amount}
          </span>{" "}
          {line.name}
        </li>
      ))}
    </ul>
  );
}

export function RecipeNotes({
  notes,
  className = "",
}: {
  notes: string[];
  className?: string;
}) {
  return (
    <ul
      className={`max-w-prose space-y-2 text-base leading-relaxed ${className}`}
    >
      {notes.map((note) => (
        <li key={note} className="break-words">
          {note}
        </li>
      ))}
    </ul>
  );
}
