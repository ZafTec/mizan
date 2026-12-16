"use client";

import { toast } from "sonner";
import { deleteLogged } from "@/lib/api/meals";
import { appToast } from "@/lib/toast";

/** One thing just logged, as the API named it: a row, or a recipe's group of rows. */
export type LoggedRef = {
  id: string;
  groupId?: string | null;
  name: string;
  amountGrams?: number | null;
  servings?: number;
  mealType: string;
  date: string;
};

export const EDIT_LOGGED_EVENT = "mizan:edit-logged";

/** Asks the shell to edit what was just logged: one row in its edit form, more in their place on Today. */
export function editLogged(refs: LoggedRef[]) {
  window.dispatchEvent(
    new CustomEvent<LoggedRef[]>(EDIT_LOGGED_EVENT, { detail: refs }),
  );
}

/** How long the toast stays, so Undo can be reached. */
export const LOGGED_TOAST_MS = 8000;

/**
 * "Logged Greek yogurt, 150 g" or "Logged Lunch, 4 items", with Undo and Edit (#251). Undo removes exactly what
 * was logged; `onChanged` refreshes the page after it.
 */
export function showLoggedToast(
  title: string,
  refs: LoggedRef[],
  onChanged: () => void,
) {
  toast.custom(
    (id) => (
      <div
        className="flex w-[min(92vw,380px)] items-center gap-1 rounded-md border border-brand-600/40 bg-card py-1 pr-1 pl-4 text-card-foreground"
        data-testid="logged-toast"
      >
        <p
          className="min-w-0 flex-1 truncate text-sm font-medium"
          role="status"
        >
          {title}
        </p>
        <button
          type="button"
          className="min-h-11 rounded-sm px-3 text-sm font-semibold text-brand-700 hover:bg-muted dark:text-brand-300"
          onClick={async () => {
            toast.dismiss(id);
            const results = await Promise.allSettled(refs.map(deleteLogged));
            const failed = results.filter(
              (r) => r.status === "rejected",
            ).length;
            onChanged();
            if (failed)
              appToast.error(
                `${failed} of ${refs.length} could not be undone. Remove ${failed === 1 ? "it" : "them"} from Today.`,
              );
            else appToast.message("Undone");
          }}
        >
          Undo
        </button>
        <span aria-hidden="true" className="h-5 w-px bg-border" />
        <button
          type="button"
          className="min-h-11 rounded-sm px-3 text-sm font-semibold text-brand-700 hover:bg-muted dark:text-brand-300"
          onClick={() => {
            toast.dismiss(id);
            editLogged(refs);
          }}
        >
          Edit
        </button>
      </div>
    ),
    { duration: LOGGED_TOAST_MS },
  );
}
