"use client";

import { startTransition, useState } from "react";
import { useRouter } from "next/navigation";
import type { AdminNeed } from "@/lib/api/admin-ops";
import { dismissAdminNeed } from "@/lib/api/admin-ops";
import {
  listPriceSources,
  runPriceSource,
  updatePriceSource,
  type PriceSourceAdmin,
} from "@/lib/api/prices";
import { appToast } from "@/lib/toast";

/** Sends the source back as it is with the given switches changed. */
async function changeSource(
  id: string,
  change: { enabled?: boolean; ignoreRobots?: boolean },
): Promise<PriceSourceAdmin> {
  const source = (await listPriceSources()).find((item) => item.id === id);
  if (!source) throw new Error("The source is gone.");
  await updatePriceSource(id, {
    name: source.name,
    kind: source.kind,
    regionCode: source.regionCode,
    url: source.url,
    scraperKey: source.scraperKey,
    schedule: source.schedule,
    enabled: source.enabled,
    ignoreRobots: source.ignoreRobots,
    ...change,
  });
  return source;
}

/** What can be done about a failure without leaving the list. */
export default function NeedActions({ need }: { need: AdminNeed }) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const { sourceId } = need;

  const act = async (work: () => Promise<unknown>, done: string) => {
    setBusy(true);
    try {
      await work();
      appToast.success(done);
      startTransition(() => router.refresh());
    } catch (error) {
      appToast.error(error, "Could not do that");
    } finally {
      setBusy(false);
    }
  };

  const button = (
    label: string,
    work: () => Promise<unknown>,
    done: string,
  ) => (
    <button
      type="button"
      className="btn-ghost btn-sm min-h-11"
      aria-label={`${label}: ${need.title}`}
      disabled={busy}
      onClick={() => act(work, done)}
    >
      {label}
    </button>
  );

  return (
    <div className="flex flex-wrap justify-end gap-1 pb-2">
      {sourceId &&
        need.robotsBlocked &&
        button(
          "Ignore robots.txt and run",
          async () => {
            await changeSource(sourceId, { ignoreRobots: true });
            await runPriceSource(sourceId);
          },
          "Run started",
        )}
      {sourceId && (
        <>
          {!need.robotsBlocked &&
            button("Run again", () => runPriceSource(sourceId), "Run started")}
          {button(
            "Turn source off",
            () => changeSource(sourceId, { enabled: false }),
            "Source turned off",
          )}
        </>
      )}
      {need.failedAt &&
        button(
          "Dismiss",
          () => dismissAdminNeed(need.key),
          "Dismissed until it fails again",
        )}
    </div>
  );
}
