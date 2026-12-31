"use client";

import { useState } from "react";
import { Check, Flag } from "lucide-react";
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";
import { reportAiAnswer } from "@/lib/api/ai";
import { getErrorMessage } from "@/lib/toast";

/** Report an answer that is wrong, harmful or offensive (docs/AI.md#reporting-an-answer). */
export default function ReportAnswerDialog({ answerId }: { answerId: string }) {
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState("");
  const [failure, setFailure] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setFailure(null);
    setBusy(true);
    try {
      await reportAiAnswer(answerId, reason.trim() || null);
      setSent(true);
      setOpen(false);
    } catch (error) {
      setFailure(getErrorMessage(error, "Could not send the report"));
    } finally {
      setBusy(false);
    }
  };

  if (sent)
    return (
      <p
        role="status"
        className="flex items-center gap-1.5 px-1 text-xs text-teal"
      >
        <Check aria-hidden="true" size={13} strokeWidth={1.9} />
        Reported
      </p>
    );

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        <button
          type="button"
          className="tap flex items-center gap-1.5 px-1 text-xs text-muted-foreground hover:text-foreground"
        >
          <Flag aria-hidden="true" size={13} strokeWidth={1.7} />
          Report
        </button>
      </DialogTrigger>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Report this answer</DialogTitle>
          <DialogDescription>
            For an answer that is wrong, harmful or offensive. The answer, your
            name and your email address go to Mizan&apos;s administrators. The
            rest of the conversation is not sent.
          </DialogDescription>
        </DialogHeader>
        <form
          onSubmit={submit}
          aria-label="Answer report"
          className="flex min-h-0 flex-1 flex-col gap-4"
        >
          <DialogBody className="space-y-4">
            <Field label="What is wrong with it? (optional)">
              <textarea
                rows={3}
                maxLength={500}
                className="input w-full"
                value={reason}
                onChange={(event) => setReason(event.target.value)}
              />
            </Field>
            {failure && <ErrorNote>{failure}</ErrorNote>}
          </DialogBody>
          <DialogFooter>
            <button
              type="submit"
              className="btn-primary min-h-11 w-full sm:w-auto"
              disabled={busy}
            >
              Send report
            </button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
