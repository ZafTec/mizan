"use client";

import { Eye, EyeOff } from "lucide-react";
import { useId, useState } from "react";
import { cn } from "@/lib/utils";
import { passwordStrength } from "./auth-input";
import { Field } from "@/components/ui/field";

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

  return (
    <Field
      id={inputId}
      label={label}
      aside={aside}
      error={error}
      hint={
        (hint || strength) && (
          <span className="flex justify-between gap-3">
            <span>{hint}</span>
            {strength && (
              <span aria-live="polite">
                Strength:{" "}
                <span className="font-medium text-foreground">{strength}</span>
              </span>
            )}
          </span>
        )
      }
    >
      {(control) => (
        <div className="relative">
          <input
            {...props}
            {...control}
            type={visible ? "text" : "password"}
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
      )}
    </Field>
  );
}
