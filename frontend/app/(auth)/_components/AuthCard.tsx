import { cn } from "@/lib/utils";

type AuthCardProps = {
  title: string;
  /** One line under the title. */
  lead?: React.ReactNode;
  /**
   * Why the person is here, when the link that brought them says so: the plan
   * they picked, the checkout or the console they were sent from.
   */
  context?: string | null;
  children: React.ReactNode;
  /** The line under the card, e.g. the way to the other form. */
  footer?: React.ReactNode;
  /** A status card (sent, verified, failed) reads better centred on its words. */
  className?: string;
};

/**
 * The one paper card every sign-in screen uses: a title and its lead above an
 * ink rule, the form below, nothing else. No shadow, no icon tile, no
 * entrance animation; the form is there when the page is.
 */
export function AuthCard({
  title,
  lead,
  context,
  children,
  footer,
  className,
}: AuthCardProps) {
  return (
    <div className="flex min-h-[70vh] items-start justify-center sm:items-center">
      <div className={cn("w-full max-w-[440px]", className)}>
        <section className="card" aria-labelledby="auth-title">
          <header className="border-b border-foreground px-6 pt-7 pb-5 sm:px-8">
            <p className="eyebrow mb-2">Mizan</p>
            <h1
              id="auth-title"
              className="text-[28px] leading-[1.15] font-semibold tracking-[-0.02em] text-foreground"
            >
              {title}
            </h1>
            {lead ? (
              <p className="mt-2 text-sm text-muted-foreground">{lead}</p>
            ) : null}
          </header>
          {context ? (
            <p
              data-testid="auth-context"
              className="border-b border-border bg-teal-soft px-6 py-3 text-sm text-foreground sm:px-8"
            >
              {context}
            </p>
          ) : null}
          <div className="px-6 py-6 sm:px-8 sm:py-7">{children}</div>
        </section>
        {footer ? (
          <p className="mt-5 text-center text-sm text-muted-foreground">
            {footer}
          </p>
        ) : null}
      </div>
    </div>
  );
}

/**
 * A line that answers what just happened: an error in the destructive colour
 * with a rule on its left, or a confirmation on the teal wash. Screen readers
 * hear it when it appears.
 */
export function AuthNotice({
  tone,
  children,
  action,
  testId,
}: {
  tone: "error" | "success";
  children: React.ReactNode;
  /** A fix offered beside the message, e.g. sending the link again. */
  action?: React.ReactNode;
  testId?: string;
}) {
  return (
    <div
      role={tone === "error" ? "alert" : "status"}
      data-testid={testId}
      className={cn(
        "flex flex-wrap items-center gap-x-3 gap-y-1 border-l-2 py-2.5 pr-2 pl-3 text-sm",
        tone === "error"
          ? "border-destructive bg-danger-wash text-destructive"
          : "border-chart-1 bg-teal-soft text-foreground",
      )}
    >
      <span className="min-w-0 flex-1">{children}</span>
      {action}
    </div>
  );
}

/** A quiet text link that is still a 44px target. */
export const AUTH_LINK =
  "inline-flex min-h-11 items-center font-medium text-chart-1 underline-offset-4 hover:underline";
