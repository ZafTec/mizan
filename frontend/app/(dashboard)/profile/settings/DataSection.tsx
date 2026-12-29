"use client";

import { useState } from "react";
import Link from "next/link";
import { downloadProfileExport } from "@/lib/api/profile";
import { appToast } from "@/lib/toast";
import { deleteAccount } from "@/lib/auth-client";
import { Field } from "@/components/ui/field";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { Section } from "./SettingsSection";

const DELETE_CONFIRMATION_TEXT = "DELETE";

export function DataSection() {
  const [exporting, setExporting] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [typed, setTyped] = useState("");
  const [showModal, setShowModal] = useState(false);

  async function exportData() {
    setExporting(true);
    try {
      const { blob, filename } = await downloadProfileExport();
      const objectUrl = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = objectUrl;
      anchor.download = filename;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(objectUrl);
      appToast.success("Your export is downloading");
    } catch (error) {
      appToast.error(error, "Could not export your data");
    } finally {
      setExporting(false);
    }
  }

  async function remove() {
    setDeleting(true);
    try {
      await deleteAccount();
      window.location.href = "/";
    } catch (error) {
      setDeleting(false);
      throw error;
    }
  }

  return (
    <Section id="data" title="Your data">
      <div id="export" className="ledger-row setting-section">
        <span className="min-w-0 flex-1">
          <span className="block text-[15px]">
            Download everything you have logged
          </span>
          <span className="mt-0.5 block text-[13px] text-muted-foreground">
            One JSON file: profile, goals, meals, plans, measurements, workouts,
            recipes and connected-app usage.
          </span>
        </span>
        <button
          type="button"
          onClick={exportData}
          disabled={exporting}
          className="btn-secondary min-h-11"
        >
          {exporting ? "Preparing…" : "Export"}
        </button>
      </div>
      <div className="ledger-row flex-wrap">
        <span className="min-w-0 flex-1">
          <span className="block text-[15px]">
            Delete your account and all your data
          </span>
          <span className="mt-0.5 block text-[13px] text-muted-foreground">
            A paid plan is not canceled with it: cancel that first under
            Billing.{" "}
            <Link
              href="/delete-account"
              className="underline underline-offset-4"
            >
              What is erased and what is kept
            </Link>
          </span>
        </span>
        {!confirming && (
          <button
            type="button"
            onClick={() => setConfirming(true)}
            className="btn-ghost-destructive min-h-11"
          >
            Delete account
          </button>
        )}
        {confirming && (
          <form
            className="flex w-full flex-wrap items-end gap-3 pb-1"
            onSubmit={(event) => {
              event.preventDefault();
              if (typed === DELETE_CONFIRMATION_TEXT) setShowModal(true);
            }}
          >
            <Field
              className="min-w-0 flex-1 basis-48"
              label={<>Type {DELETE_CONFIRMATION_TEXT} to confirm</>}
            >
              <input
                id="delete-confirmation"
                type="text"
                autoComplete="off"
                className="input w-full"
                value={typed}
                onChange={(event) => setTyped(event.target.value)}
                autoFocus
              />
            </Field>
            <button
              type="submit"
              disabled={deleting || typed !== DELETE_CONFIRMATION_TEXT}
              className="btn-danger min-h-11"
            >
              {deleting ? "Deleting…" : "Delete permanently"}
            </button>
            <button
              type="button"
              className="btn-ghost min-h-11"
              onClick={() => {
                setConfirming(false);
                setTyped("");
              }}
            >
              Cancel
            </button>
          </form>
        )}
      </div>
      <ConfirmDialog
        open={showModal}
        onClose={() => setShowModal(false)}
        onConfirm={remove}
        title="Delete account permanently?"
        description="All your meals, recipes, workouts, and progress will be erased. This cannot be undone."
        confirmLabel="Yes, delete my account"
        pendingLabel="Deleting…"
        cancelLabel="Keep account"
        pending={deleting}
        errorFallback="Account deletion failed. Sign in again and try once more."
      />
    </Section>
  );
}
