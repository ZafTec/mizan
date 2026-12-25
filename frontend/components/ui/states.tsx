import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

// What a page or a section shows instead of its content. While it loads it
// shows a skeleton (ui/skeletons); with nothing in it an EmptyState; when it
// failed an ErrorNote, or a PageError for a whole route.

/**
 * Nothing to list: one quiet sentence, or a title with what to do next. Pass
 * `level` when the title is the section's heading.
 */
export function EmptyState({
  title,
  level,
  action,
  className,
  children,
}: {
  title?: ReactNode;
  level?: 2 | 3;
  /** The next step: a link or a button. */
  action?: ReactNode;
  className?: string;
  children?: ReactNode;
}) {
  const Title = level ? (`h${level}` as "h2" | "h3") : "p";
  if (!title && !action)
    return (
      <p className={cn("py-9 pr-4 text-sm text-muted-foreground", className)}>
        {children}
      </p>
    );
  return (
    <div className={cn("py-9 pr-4", className)}>
      {title && <Title className="text-base font-medium">{title}</Title>}
      {children && (
        <p
          className={cn(
            "max-w-lg text-sm text-muted-foreground",
            Boolean(title) && "mt-2",
          )}
        >
          {children}
        </p>
      )}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}

/**
 * Something failed: said in the destructive colour and announced at once.
 * `action` sits beside it, usually a way to try again.
 */
export function ErrorNote({
  action,
  className,
  children,
}: {
  action?: ReactNode;
  className?: string;
  children: ReactNode;
}) {
  if (!action)
    return (
      <p role="alert" className={cn("text-sm text-destructive", className)}>
        {children}
      </p>
    );
  return (
    <div
      role="alert"
      className={cn(
        "flex items-center justify-between gap-3 text-sm text-destructive",
        className,
      )}
    >
      <p>{children}</p>
      {action}
    </div>
  );
}

/** A route that did not load. The frame around it (app, console, public) stays. */
export function PageError({
  title = "Something went wrong",
  reference,
  onRetry,
  home,
  children,
}: {
  title?: string;
  /** What to quote when reporting it: the digest or the message. */
  reference?: string;
  onRetry: () => void;
  /** Where else to go from here. */
  home: ReactNode;
  children: ReactNode;
}) {
  return (
    <div role="alert" className="max-w-[520px] py-12">
      <h1 className="border-b border-foreground pb-4 text-[34px] leading-[1.15] font-semibold max-sm:text-[30px]">
        {title}
      </h1>
      <p className="mt-4 text-sm text-muted-foreground">{children}</p>
      {reference && (
        <p className="mt-3 text-xs break-all text-muted-foreground">
          Reference{" "}
          <span className="font-mono text-foreground">{reference}</span>
        </p>
      )}
      <div className="mt-7 flex flex-wrap gap-3">
        <button type="button" onClick={onRetry} className="btn-primary">
          Try again
        </button>
        {home}
      </div>
    </div>
  );
}
