"use client";

import { startTransition, useId, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import {
  createPriceSource,
  deletePriceSource,
  runPriceSource,
  SOURCE_KINDS,
  updatePriceSource,
  type PriceOverview,
  type PriceRegion,
  type PriceSourceAdmin,
  type SavePriceSourceRequest,
} from "@/lib/api/prices";
import { formatPriceDate } from "@/lib/prices/format";
import { appToast, getErrorMessage } from "@/lib/toast";
import { Select } from "@/components/ui/select";

type SourceForm = {
  name: string;
  kind: string;
  regionCode: string;
  url: string;
  scraperKey: string;
  schedule: string;
  enabled: boolean;
  ignoreRobots: boolean;
};
type RunOutcome = { ok: boolean; message: string };

const text = (value: string) => value.trim() || null;

function SourceFields({
  initial,
  regions,
  scrapers,
  title,
  onSubmit,
  onCancel,
}: {
  initial: SourceForm;
  regions: PriceRegion[];
  scrapers: string[];
  title: string;
  onSubmit: (body: SavePriceSourceRequest) => Promise<void>;
  onCancel: () => void;
}) {
  const id = useId();
  const [form, setForm] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const set = <Key extends keyof SourceForm>(
    key: Key,
    value: SourceForm[Key],
  ) => setForm((current) => ({ ...current, [key]: value }));

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!form.name.trim()) {
      setError("Name the source.");
      return;
    }
    if (form.kind === "Scraper" && !form.scraperKey.trim()) {
      setError("Choose the reader that knows this shop's website.");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit({
        name: form.name.trim(),
        kind: form.kind,
        regionCode: form.regionCode,
        url: text(form.url),
        scraperKey: text(form.scraperKey),
        schedule: text(form.schedule),
        enabled: form.enabled,
        ignoreRobots: form.ignoreRobots,
      });
    } catch (caught) {
      setError(getErrorMessage(caught, "Could not save the source"));
      setBusy(false);
    }
  };

  return (
    <form
      onSubmit={submit}
      aria-label={title}
      className="grid gap-3 border-b border-border py-4 sm:grid-cols-2"
    >
      <div>
        <label htmlFor={`${id}-name`} className="label">
          Name
        </label>
        <input
          id={`${id}-name`}
          className="input w-full"
          value={form.name}
          onChange={(event) => set("name", event.target.value)}
        />
      </div>
      <div className="grid grid-cols-2 gap-3">
        <div>
          <label htmlFor={`${id}-kind`} className="label">
            Kind
          </label>
          <Select
            id={`${id}-kind`}
            value={form.kind}
            onChange={(next) => set("kind", next)}
            options={SOURCE_KINDS.map((kind) => ({ value: kind, label: kind }))}
          />
        </div>
        <div>
          <label htmlFor={`${id}-region`} className="label">
            Region
          </label>
          <Select
            id={`${id}-region`}
            searchable
            value={form.regionCode}
            onChange={(next) => set("regionCode", next)}
            options={regions.map((region) => ({
              value: region.code,
              label: region.code,
            }))}
          />
        </div>
      </div>
      {form.kind === "Scraper" && (
        <>
          <div>
            <label htmlFor={`${id}-url`} className="label">
              Website
            </label>
            <input
              id={`${id}-url`}
              type="url"
              className="input w-full"
              value={form.url}
              onChange={(event) => set("url", event.target.value)}
              placeholder="https://aradamart.net"
            />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label htmlFor={`${id}-key`} className="label">
                Reader
              </label>
              {scrapers.length > 0 ? (
                <Select
                  id={`${id}-key`}
                  value={form.scraperKey}
                  onChange={(next) => set("scraperKey", next)}
                  placeholder="Choose"
                  options={[...new Set([...scrapers, form.scraperKey])]
                    .filter(Boolean)
                    .map((value) => ({ value, label: value }))}
                />
              ) : (
                <input
                  id={`${id}-key`}
                  className="input w-full"
                  value={form.scraperKey}
                  onChange={(event) => set("scraperKey", event.target.value)}
                  placeholder="aradamart"
                />
              )}
            </div>
            <div>
              <label htmlFor={`${id}-schedule`} className="label">
                Runs at (cron, UTC)
              </label>
              <input
                id={`${id}-schedule`}
                className="input tabular-nums w-full"
                value={form.schedule}
                onChange={(event) => set("schedule", event.target.value)}
                placeholder="0 5 * * *"
              />
            </div>
          </div>
          <div className="sm:col-span-2">
            <label className="flex min-h-11 items-center gap-2 text-sm">
              <input
                type="checkbox"
                className="h-5 w-5 accent-brand-700"
                checked={form.ignoreRobots}
                aria-describedby={`${id}-robots`}
                onChange={(event) => set("ignoreRobots", event.target.checked)}
              />
              Ignore robots.txt
            </label>
            <p id={`${id}-robots`} className="text-xs text-muted-foreground">
              For an API published for programs. A shop may block the server or
              object if its rules are ignored.
            </p>
          </div>
        </>
      )}
      <label className="flex min-h-11 items-center gap-2 text-sm">
        <input
          type="checkbox"
          className="h-5 w-5 accent-brand-700"
          checked={form.enabled}
          onChange={(event) => set("enabled", event.target.checked)}
        />
        Enabled
      </label>
      <div className="flex gap-2 sm:justify-end">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save source
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
      {error && (
        <p role="alert" className="text-sm text-destructive sm:col-span-2">
          {error}
        </p>
      )}
    </form>
  );
}

function lastRun(source: PriceSourceAdmin): string {
  if (!source.lastRunAt) return "Never run";
  const parts = [`Last run ${formatPriceDate(source.lastRunAt)}`];
  if (source.lastRunSummary) parts.push(source.lastRunSummary);
  else if (source.lastStatus)
    parts.push(
      `${source.lastStatus}, ${source.lastObservations} ${source.lastObservations === 1 ? "price" : "prices"}`,
    );
  return parts.join(" · ");
}

/**
 * Where prices come from. A shop's source runs on its schedule in the prices
 * worker; Run now asks the worker to start one at once, and says why it can't
 * when the worker is not there. Shops Mizan can read already wait to be added.
 */
export default function PriceSources({
  sources,
  regions,
  overview,
}: {
  sources: PriceSourceAdmin[];
  regions: PriceRegion[];
  overview: Pick<
    PriceOverview,
    "worker" | "workerDetail" | "scrapers" | "missingSources"
  >;
}) {
  const router = useRouter();
  const [adding, setAdding] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [deleting, setDeleting] = useState<PriceSourceAdmin | null>(null);
  const [running, setRunning] = useState<string | null>(null);
  const [outcomes, setOutcomes] = useState<Record<string, RunOutcome>>({});

  const workerReady = overview.worker === "ready";
  const refresh = () => startTransition(() => router.refresh());

  const addKnown = async (source: SavePriceSourceRequest) => {
    setRunning(source.name);
    try {
      await createPriceSource(source);
      appToast.success(`${source.name} added`);
      refresh();
    } catch (error) {
      appToast.error(error, "Could not add the source");
    } finally {
      setRunning(null);
    }
  };

  const blank: SourceForm = {
    name: "",
    kind: "Scraper",
    regionCode: regions[0]?.code ?? "ET-AA",
    url: "",
    scraperKey: "",
    schedule: "",
    enabled: true,
    ignoreRobots: false,
  };
  const toForm = (source: PriceSourceAdmin): SourceForm => ({
    name: source.name,
    kind: source.kind,
    regionCode: source.regionCode,
    url: source.url ?? "",
    scraperKey: source.scraperKey ?? "",
    schedule: source.schedule ?? "",
    enabled: source.enabled,
    ignoreRobots: source.ignoreRobots,
  });

  const run = async (source: PriceSourceAdmin) => {
    setRunning(source.id);
    try {
      const result = await runPriceSource(source.id);
      setOutcomes((current) => ({
        ...current,
        [source.id]: {
          ok: true,
          message: `Run ${result.status}. The result shows here as the last run when the worker finishes.`,
        },
      }));
    } catch (error) {
      setOutcomes((current) => ({
        ...current,
        [source.id]: {
          ok: false,
          message: getErrorMessage(error, "Could not start the run"),
        },
      }));
    } finally {
      setRunning(null);
    }
  };

  const remove = async () => {
    if (!deleting) return;
    await deletePriceSource(deleting.id);
    appToast.success(`${deleting.name} deleted`);
    refresh();
  };

  return (
    <section
      id="sources"
      aria-labelledby="sources-title"
      className="scroll-mt-6"
    >
      <header className="log-section-header">
        <h2 id="sources-title">Sources</h2>
        {!adding && (
          <button
            type="button"
            className="btn-secondary btn-sm min-h-11"
            onClick={() => setAdding(true)}
          >
            New source
          </button>
        )}
      </header>
      {adding && (
        <SourceFields
          title="New source"
          initial={blank}
          regions={regions}
          scrapers={overview.scrapers}
          onCancel={() => setAdding(false)}
          onSubmit={async (body) => {
            await createPriceSource(body);
            appToast.success(`${body.name} added`);
            setAdding(false);
            refresh();
          }}
        />
      )}
      {!workerReady && (
        <p
          id="worker-state"
          className="border-b border-border py-3 text-sm text-destructive"
        >
          {overview.workerDetail}
        </p>
      )}
      {overview.missingSources.length > 0 && (
        <ul aria-label="Shops ready to add">
          {overview.missingSources.map((source) => (
            <li
              key={`${source.regionCode}-${source.scraperKey}`}
              className="ledger-row"
            >
              <span className="min-w-0 flex-1 text-sm">
                <span className="block font-medium">{source.name}</span>
                <span className="block text-xs text-muted-foreground">
                  {source.regionCode} · Mizan can read this shop
                </span>
              </span>
              <button
                type="button"
                className="btn-secondary btn-sm min-h-11"
                aria-label={`Add ${source.name}, ${source.regionCode}`}
                disabled={running !== null}
                onClick={() => addKnown(source)}
              >
                Add
              </button>
            </li>
          ))}
        </ul>
      )}
      {sources.length === 0 ? (
        <p className="log-empty">No sources yet.</p>
      ) : (
        <ul>
          {sources.map((source) =>
            editingId === source.id ? (
              <li key={source.id}>
                <SourceFields
                  title={`Edit ${source.name}`}
                  initial={toForm(source)}
                  regions={regions}
                  scrapers={overview.scrapers}
                  onCancel={() => setEditingId(null)}
                  onSubmit={async (body) => {
                    await updatePriceSource(source.id, body);
                    appToast.success(`${body.name} saved`);
                    setEditingId(null);
                    refresh();
                  }}
                />
              </li>
            ) : (
              <li
                key={source.id}
                className="border-b border-border py-3"
                aria-label={`${source.name}, ${source.regionCode}`}
              >
                <div className="flex flex-wrap items-center gap-3">
                  <span className="min-w-0 flex-1 basis-48">
                    <span className="block font-medium break-words">
                      {source.name}
                    </span>
                    <span className="mt-0.5 block text-xs text-muted-foreground">
                      {[
                        source.kind,
                        source.regionCode,
                        source.schedule,
                        source.enabled ? null : "Disabled",
                        source.ignoreRobots ? "Ignores robots.txt" : null,
                      ]
                        .filter(Boolean)
                        .join(" · ")}
                    </span>
                    <span className="tabular-nums mt-0.5 block text-xs text-muted-foreground">
                      {lastRun(source)}
                    </span>
                    {source.unresolvedCount > 0 && (
                      <Link
                        href="/admin/prices?view=match"
                        className="text-link"
                      >
                        {source.unresolvedCount}{" "}
                        {source.unresolvedCount === 1 ? "product" : "products"}{" "}
                        to match
                      </Link>
                    )}
                    {source.lastError && (
                      <span className="mt-1 block text-sm text-destructive break-words">
                        {source.lastError}
                      </span>
                    )}
                  </span>
                  <span className="flex shrink-0 flex-wrap gap-1">
                    {source.kind === "Scraper" && (
                      <button
                        type="button"
                        className="btn-secondary btn-sm min-h-11"
                        aria-label={`Run ${source.name} now`}
                        aria-describedby={
                          workerReady ? undefined : "worker-state"
                        }
                        disabled={running !== null || !workerReady}
                        onClick={() => run(source)}
                      >
                        Run now
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn-ghost btn-sm min-h-11"
                      aria-label={`Edit ${source.name}`}
                      onClick={() => setEditingId(source.id)}
                    >
                      Edit
                    </button>
                    <button
                      type="button"
                      className="btn-ghost-destructive btn-sm min-h-11"
                      aria-label={`Delete ${source.name}`}
                      onClick={() => setDeleting(source)}
                    >
                      Delete
                    </button>
                  </span>
                </div>
                {outcomes[source.id] && (
                  <p
                    role={outcomes[source.id].ok ? "status" : "alert"}
                    className={`mt-2 text-sm ${outcomes[source.id].ok ? "" : "text-destructive"}`}
                  >
                    {outcomes[source.id].message}
                  </p>
                )}
              </li>
            ),
          )}
        </ul>
      )}
      <ConfirmDialog
        open={deleting !== null}
        onClose={() => setDeleting(null)}
        onConfirm={remove}
        title={`Delete ${deleting?.name ?? "this source"}?`}
        description="The price source is removed. This cannot be undone."
        pendingLabel="Deleting…"
        errorFallback="Could not delete the source"
      />
    </section>
  );
}
