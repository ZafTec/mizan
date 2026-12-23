"use client";

import { startTransition, useState } from "react";
import { useRouter } from "next/navigation";
import { importStarterFoods, seedStaplePrices } from "@/lib/api/prices";
import { getErrorMessage } from "@/lib/toast";

/** Fills an empty catalogue and price book. Both steps leave what is there alone, so they are safe to repeat. */
export default function StarterData() {
  return (
    <section aria-labelledby="starter-title">
      <header className="log-section-header">
        <h2 id="starter-title">Starter data</h2>
      </header>
      <Step
        name="Import starter foods"
        about="Generic foods and Ethiopian staples for the shared catalogue."
        run={async () => {
          const result = await importStarterFoods();
          return {
            summary: `${result.created} added, ${result.existing} already in the catalogue.`,
            names: result.createdNames,
            namesLabel: "Added",
          };
        }}
      />
      <Step
        name="Add Addis Ababa estimates"
        about="Rough prices for staples whose food is in the catalogue."
        run={async () => {
          const result = await seedStaplePrices();
          return {
            summary: `${result.stored} stored, ${result.alreadyPriced} already priced.`,
            names: result.missing,
            namesLabel: "No food matched",
          };
        }}
      />
    </section>
  );
}

type Outcome = { summary: string; names: string[]; namesLabel: string };

function Step({
  name,
  about,
  run,
}: {
  name: string;
  about: string;
  run: () => Promise<Outcome>;
}) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [outcome, setOutcome] = useState<Outcome | null>(null);
  const [failure, setFailure] = useState<string | null>(null);

  const start = async () => {
    setBusy(true);
    setFailure(null);
    try {
      setOutcome(await run());
      startTransition(() => router.refresh());
    } catch (error) {
      setFailure(getErrorMessage(error, "It did not finish. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="border-b border-border py-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="min-w-0 flex-1 basis-56 text-sm text-muted-foreground">
          {about}
        </p>
        <button
          type="button"
          className="btn-secondary btn-sm min-h-11"
          disabled={busy}
          onClick={start}
        >
          {name}
        </button>
      </div>
      {outcome && (
        <div role="status" className="mt-2 text-sm">
          <p className="tabular-nums">{outcome.summary}</p>
          {outcome.names.length > 0 && (
            <p className="mt-1 break-words">
              <span className="text-muted-foreground">
                {outcome.namesLabel}:{" "}
              </span>
              {outcome.names.join(", ")}
            </p>
          )}
        </div>
      )}
      {failure && (
        <p role="alert" className="mt-2 text-sm text-destructive">
          {failure}
        </p>
      )}
    </div>
  );
}
