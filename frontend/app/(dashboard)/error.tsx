"use client";

import { useEffect } from "react";
import Link from "next/link";
import { PageError } from "@/components/ui/states";

export default function DashboardError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  useEffect(() => {
    console.error("Dashboard error:", error);
  }, [error]);
  return (
    <PageError
      reference={error.digest}
      onRetry={reset}
      home={
        <Link href="/today" className="btn-secondary">
          Back to Today
        </Link>
      }
    >
      This page couldn&apos;t load. Your saved entries are still there. Try
      again to reconnect.
    </PageError>
  );
}
