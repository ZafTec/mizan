"use client";

import { Eye, EyeOff } from "lucide-react";
import { useId, useState } from "react";
import { cn } from "@/lib/utils";
import { passwordStrength } from "./auth-input";

type PasswordFieldProps = Omit<
  React.InputHTMLAttributes<HTMLInputElement>,
  "type"
> & {
  label: string;
  /** Says how strong a new password reads, in words, under the field. */
  showStrength?: boolean;
  /** One line under the field, e.g. the minimum length. */
  hint?: string;
  error?: string;
  /** A control beside the label, e.g. the forgotten-password link. */
  aside?: React.ReactNode;
};

/**
 * A labelled password field with a 44px show/hide control inside its right
 * edge. The control is a real button in the tab order and says what it does.
 */
export function PasswordField({
  label,
  showStrength,
  hint,
  error,
  aside,
  id,
  className,
  ...props
}: PasswordFieldProps) {
  const autoId = useId();
  const inputId = id ?? autoId;
  const [visible, setVisible] = useState(false);
  const value = typeof props.value === "string" ? props.value : "";
  const strength = showStrength ? passwordStrength(value) : "";
  const describedBy =
    [hint && `${inputId}-hint`, error && `${inputId}-error`]
      .filter(Boolean)
      .join(" ") || undefined;

  return (
    <div>
      <div className="mb-1.5 flex min-h-5 items-center justify-between gap-3">
        <label htmlFor={inputId} className="label mb-0">
          {label}
        </label>
        {aside}
      </div>
      <div className="relative">
        <input
          {...props}
          id={inputId}
          type={visible ? "text" : "password"}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedBy}
          className={cn("input pr-12", error && "input-error", className)}
        />
        <button
          type="button"
          data-testid="password-toggle"
          onClick={() => setVisible((v) => !v)}
          aria-label={visible ? "Hide password" : "Show password"}
          aria-pressed={visible}
          aria-controls={inputId}
          className="icon-button absolute top-1/2 right-0.5 -translate-y-1/2 active:scale-[0.985]"
        >
          {visible ? (
            <EyeOff className="size-[18px]" aria-hidden="true" />
          ) : (
            <Eye className="size-[18px]" aria-hidden="true" />
          )}
        </button>
      </div>
      {(hint || strength) && (
        <p
          id={hint ? `${inputId}-hint` : undefined}
          className="mt-1.5 flex justify-between gap-3 text-xs text-muted-foreground"
        >
          <span>{hint}</span>
          {strength && (
            <span aria-live="polite">
              Strength:{" "}
              <span className="font-medium text-foreground">{strength}</span>
            </span>
          )}
        </p>
      )}
      {error && (
        <p id={`${inputId}-error`} className="mt-1.5 text-xs text-destructive">
          {error}
        </p>
      )}
    </div>
  );
}
