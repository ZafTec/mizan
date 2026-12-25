"use client";

import { useEffect } from "react";
import Link from "next/link";
import { PageError } from "@/components/ui/states";

export default function AdminError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  useEffect(() => {
    console.error("Admin panel error:", error);
  }, [error]);

  return (
    <PageError
      title="This page did not load"
      reference={error.message || error.digest}
      onRetry={reset}
      home={
        <Link href="/admin" className="btn-secondary">
          Overview
        </Link>
      }
    >
      Try again; if it keeps failing, the API logs say why.
    </PageError>
  );
}
