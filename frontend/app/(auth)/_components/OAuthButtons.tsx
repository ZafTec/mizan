"use client";

import Loading from "@/components/Loading";
import { GitHubIcon, GoogleIcon } from "@/components/ui/brand-icons";

export type OAuthProvider = "google" | "github";

const PROVIDERS: {
  id: OAuthProvider;
  label: string;
  Mark: (props: { className?: string }) => React.ReactNode;
}[] = [
  { id: "google", label: "Continue with Google", Mark: GoogleIcon },
  { id: "github", label: "Continue with GitHub", Mark: GitHubIcon },
];

/**
 * The two outside sign-ins as outlined buttons with the providers' own marks.
 * The one used last on this device says so in words at its right edge.
 */
export function OAuthButtons({
  pending,
  lastMethod,
  onSelect,
}: {
  pending: OAuthProvider | null;
  lastMethod: string | null;
  onSelect: (provider: OAuthProvider) => void;
}) {
  return (
    <div className="grid gap-3">
      {PROVIDERS.map(({ id, label, Mark }) => (
        <button
          key={id}
          type="button"
          onClick={() => onSelect(id)}
          disabled={pending !== null}
          aria-busy={pending === id || undefined}
          data-testid={`oauth-${id}`}
          className="btn-secondary relative min-h-12 w-full"
        >
          {pending === id ? (
            <Loading size="sm" color="currentColor" />
          ) : (
            <Mark className="size-[18px] shrink-0" />
          )}
          {label}
          {lastMethod === id ? (
            <span className="absolute right-4 text-xs font-normal text-muted-foreground max-[380px]:hidden">
              Last used
            </span>
          ) : null}
        </button>
      ))}
    </div>
  );
}

/** The rule between the outside sign-ins and the email form. */
export function OrRule({ children }: { children: React.ReactNode }) {
  return (
    <div className="my-6 flex items-center gap-3 text-xs text-muted-foreground">
      <span className="h-px flex-1 bg-border" aria-hidden="true" />
      {children}
      <span className="h-px flex-1 bg-border" aria-hidden="true" />
    </div>
  );
}
