import { cloneElement, useId, type ReactElement, type ReactNode } from "react";
import { cn } from "@/lib/utils";

interface ControlProps {
  id?: string;
  className?: string;
  "aria-invalid"?: boolean | "true" | "false";
  "aria-describedby"?: string;
}

/**
 * One form field: a label, its control, a hint and an error. The control is
 * the single child (an `input`, a `textarea` or a `Select`). The field gives
 * it an id, marks it invalid and points `aria-describedby` at the hint and the
 * error, so no form writes that markup itself. A control with something drawn
 * around it (a unit, an icon, a show button) is a function that takes those
 * props and spreads them on its input.
 *
 * The error comes from the form's own validation (Zod or the API's field
 * errors); this only shows it.
 */
export function Field({
  label,
  hideLabel,
  labelClassName,
  aside,
  hint,
  error,
  after,
  id: givenId,
  className,
  children,
}: {
  label: ReactNode;
  /** The label is read out but not drawn, where the layout already says it. */
  hideLabel?: boolean;
  labelClassName?: string;
  /** Beside the label, e.g. the forgotten-password link. */
  aside?: ReactNode;
  hint?: ReactNode;
  error?: ReactNode;
  /** Beside the control, e.g. a unit choice. */
  after?: ReactNode;
  id?: string;
  className?: string;
  children:
    | ReactElement<ControlProps>
    | ((control: ControlProps & { id: string }) => ReactNode);
}) {
  const auto = useId();
  const child = typeof children === "function" ? null : children;
  const id = child?.props.id ?? givenId ?? auto;
  const describedBy = [
    child?.props["aria-describedby"],
    hint ? `${id}-hint` : null,
    error ? `${id}-error` : null,
  ]
    .filter(Boolean)
    .join(" ");
  const control = {
    id,
    "aria-invalid": error ? true : child?.props["aria-invalid"],
    "aria-describedby": describedBy || undefined,
  };
  const drawn =
    typeof children === "function"
      ? children(control)
      : cloneElement(children, {
          ...control,
          // A Select draws its own invalid border from `aria-invalid`.
          className: cn(
            children.props.className,
            Boolean(error) &&
              typeof children.type === "string" &&
              "input-error",
            Boolean(after) && "min-w-0 flex-1",
          ),
        });
  const name = (
    <label
      htmlFor={id}
      className={
        hideLabel
          ? "sr-only"
          : cn("label", Boolean(aside) && "mb-0", labelClassName)
      }
    >
      {label}
    </label>
  );
  return (
    <div className={className}>
      {aside ? (
        <div className="mb-1.5 flex min-h-5 items-center justify-between gap-3">
          {name}
          {aside}
        </div>
      ) : (
        name
      )}
      {after ? (
        <div className="flex gap-2">
          {drawn}
          {after}
        </div>
      ) : (
        drawn
      )}
      {hint && <FieldHint id={`${id}-hint`}>{hint}</FieldHint>}
      {error && <FieldError id={`${id}-error`}>{error}</FieldError>}
    </div>
  );
}

/** What to type, or what happens when it is typed: one quiet line under a control. */
export function FieldHint({
  id,
  children,
}: {
  id?: string;
  children: ReactNode;
}) {
  return (
    <p id={id} className="mt-1.5 text-xs text-muted-foreground">
      {children}
    </p>
  );
}

/**
 * What is wrong with a value, under its control, announced when it appears.
 * Also for a group that has no single control.
 */
export function FieldError({
  id,
  children,
}: {
  id?: string;
  children: ReactNode;
}) {
  return (
    <p id={id} role="alert" className="mt-1.5 text-sm text-destructive">
      {children}
    </p>
  );
}
