"use client";

import { useState } from "react";
import { Modal } from "@/components/ui/dialog";

/**
 * The details blob, on demand.
 *
 * It is a JSON payload of whatever the command carried, which is far too wide
 * for a table cell and occasionally long enough to be a page of its own.
 */
export default function AuditDetails({ details }: { details: string }) {
  const [open, setOpen] = useState(false);

  let pretty = details;
  try {
    pretty = JSON.stringify(JSON.parse(details), null, 2);
  } catch {
    // Not JSON. Show it as it was written rather than not at all.
  }

  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="text-link whitespace-nowrap"
      >
        Details
      </button>

      <Modal
        open={open}
        onClose={() => setOpen(false)}
        size="xl"
        title="Audit entry"
      >
        <pre className="whitespace-pre-wrap break-words bg-background p-4 font-mono text-xs leading-relaxed text-foreground">
          {pretty}
        </pre>
      </Modal>
    </>
  );
}
