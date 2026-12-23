"use client";

import { useEffect } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { PublicChrome } from "@/components/Navbar";
import { logger } from "@/lib/logger";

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
    <div className="flex min-h-[60vh] items-center">
      <div className="w-full max-w-[520px]">
        <p className="eyebrow mb-3">Error</p>
        <h1 className="border-b border-foreground pb-4 text-[34px] leading-[1.15] font-semibold tracking-[-0.02em] text-foreground max-sm:text-[30px]">
          Something went wrong
        </h1>
        <p className="mt-4 text-sm text-muted-foreground">
          This page couldn&apos;t load. Nothing you saved was lost. Try again,
          or start from the home page.
        </p>
        {error.digest ? (
          <p className="mt-3 text-xs text-muted-foreground">
            Reference{" "}
            <span className="font-mono text-foreground">{error.digest}</span>
          </p>
        ) : null}
        <div className="mt-7 flex flex-wrap gap-3">
          <button
            type="button"
            onClick={reset}
            className="btn-primary min-h-12"
          >
            Try again
          </button>
          <Link href="/" className="btn-secondary min-h-12">
            Go to the home page
          </Link>
        </div>
      </div>
    </div>
  );
}
