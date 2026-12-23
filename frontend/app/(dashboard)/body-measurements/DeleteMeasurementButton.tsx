"use client";

import { useState } from "react";
import { Trash2 } from "lucide-react";
import { useRouter } from "next/navigation";
import { clientApi } from "@/lib/api.client";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { appToast } from "@/lib/toast";

/** The bin on a measurement row; the delete waits behind a confirmation. */
export default function DeleteMeasurementButton({
  id,
  dateLabel,
}: {
  id: string;
  /** Names the row for a screen reader, e.g. "21 Dec 2026". */
  dateLabel?: string;
}) {
  const router = useRouter();
  const [open, setOpen] = useState(false);

  return (
    <>
      <button
        type="button"
        className="icon-button-destructive"
        aria-label={
          dateLabel
            ? `Delete measurement from ${dateLabel}`
            : "Delete measurement"
        }
        onClick={() => setOpen(true)}
      >
        <Trash2 size={15} aria-hidden="true" />
      </button>
      <ConfirmDialog
        open={open}
        onClose={() => setOpen(false)}
        title="Delete this measurement?"
        description="Every value recorded in this measurement is removed. This cannot be undone."
        pendingLabel="Deleting…"
        errorFallback="Failed to delete measurement"
        onConfirm={async () => {
          await clientApi(`/api/BodyMeasurements/${id}`, { method: "DELETE" });
          appToast.success("Measurement deleted");
          router.refresh();
        }}
      />
    </>
  );
}
