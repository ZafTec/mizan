"use client";

import { useEffect } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { PublicChrome } from "@/components/Navbar";
import { logger } from "@/lib/logger";
import { PageError } from "@/components/ui/states";

const errorLogger = logger.createModuleLogger("error-boundary");

type ErrorProps = {
  error: Error & { digest?: string };
  reset: () => void;
};

// The app and the admin console catch their own errors inside their shells
// (their error.tsx). This boundary covers the public pages, so it brings the
// public frame; the Telegram Mini App keeps none.
export default function RootError(props: ErrorProps) {
  const pathname = usePathname();
  if (pathname?.startsWith("/tg"))
    return (
      <div className="px-4 py-6">
        <ErrorContent {...props} />
      </div>
    );
  return (
    <PublicChrome>
      <ErrorContent {...props} />
    </PublicChrome>
  );
}

function ErrorContent({ error, reset }: ErrorProps) {
  useEffect(() => {
    errorLogger.error("Application error caught by boundary", {
      message: error.message,
      digest: error.digest,
      stack: error.stack,
    });
  }, [error]);

  return (
    <PageError
      reference={error.digest}
      onRetry={reset}
      home={
        <Link href="/" className="btn-secondary">
          Go to the home page
        </Link>
      }
    >
      This page couldn&apos;t load. Nothing you saved was lost. Try again, or
      start from the home page.
    </PageError>
  );
}
