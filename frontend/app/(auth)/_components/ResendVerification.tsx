"use client";

import { useState } from "react";
import { resendVerification } from "@/lib/auth-client";
import { ErrorNote } from "@/components/ui/states";

type State = "idle" | "sending" | "sent" | "failed";

/** Sends the confirmation email again, and says so in place. */
export function ResendVerification({ email }: { email: string }) {
  const [state, setState] = useState<State>("idle");

  async function resend() {
    setState("sending");
    try {
      await resendVerification(email);
      setState("sent");
    } catch {
      setState("failed");
    }
  }

  if (state === "sent") {
    return (
      <p role="status" className="text-sm text-foreground">
        Sent again. It should arrive within a minute or two.
      </p>
    );
  }

  return (
    <div className="flex flex-wrap items-center gap-x-3">
      <button
        type="button"
        onClick={resend}
        disabled={state === "sending"}
        data-testid="resend-verification"
        className="btn-secondary min-h-12 w-full"
      >
        {state === "sending" ? "Sending…" : "Send the email again"}
      </button>
      {state === "failed" ? (
        <ErrorNote className="mt-2">
          It could not be sent just now. Try again in a minute.
        </ErrorNote>
      ) : null}
    </div>
  );
}
