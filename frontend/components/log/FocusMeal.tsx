"use client";

import { useEffect } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";

/**
 * Brings one meal on Today into view and focus, for Edit on a toast about a recipe or a whole meal (#251):
 * each row there has its own change and remove controls. `WATER` is the day's drinks. The `focus` parameter is removed once used.
 */
export default function FocusMeal() {
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();
  const focus = params.get("focus");
  useEffect(() => {
    if (!focus) return;
    const target = document.getElementById(
      focus === "WATER" ? "water" : `meal-${focus.toUpperCase()}`,
    );
    if (target) {
      target.scrollIntoView({ block: "start" });
      target.focus({ preventScroll: true });
    }
    const next = new URLSearchParams(params.toString());
    next.delete("focus");
    router.replace(`${pathname}${next.size ? `?${next}` : ""}`, {
      scroll: false,
    });
  }, [focus, params, pathname, router]);
  return null;
}
