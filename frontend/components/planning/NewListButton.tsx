"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { createShoppingList, getShoppingList } from "@/lib/api/shoppingLists";
import { appToast } from "@/lib/toast";
import { slugOf } from "@/lib/slug";

/** Starts an empty list and opens it. A list from a plan is made on the plan itself. */
export default function NewListButton() {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  return (
    <button
      type="button"
      className="btn-secondary min-h-11 w-full sm:w-auto"
      disabled={busy}
      onClick={async () => {
        setBusy(true);
        try {
          const id = await createShoppingList({
            name: `Shopping ${new Date().toLocaleDateString(undefined, { day: "numeric", month: "short" })}`,
          });
          // The answer is the id; the page is named by the list's slug (#283).
          const list = await getShoppingList(id);
          router.push(`/shopping-lists/${slugOf(list)}`);
        } catch (error) {
          appToast.error(error, "Could not create the list");
          setBusy(false);
        }
      }}
    >
      Start an empty list
    </button>
  );
}
