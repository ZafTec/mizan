"use client";

import type { ReactNode } from "react";
import { FieldError } from "@/components/FieldError";
import type { FormState } from "@/helper/FormErrorHandler";
import { cn } from "@/lib/utils";

/**
 * A labelled number field that takes loose input: it is a text field with a
 * decimal keyboard, so "72,5", "2 200" and "150 g" are all accepted and the
 * form sends the clean number. `error` is the page's own check; the server's
 * field error still shows beneath it.
 */
export function NumberField({
  id,
  name,
  label,
  value,
  onChange,
  onBlur,
  placeholder,
  error,
  formState,
  hint,
  after,
  className,
}: {
  id: string;
  name?: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  error?: string;
  formState?: FormState;
  hint?: ReactNode;
  /** A control beside the field, such as a unit choice. */
  after?: ReactNode;
  className?: string;
}) {
  const describedBy = [error && `${id}-error`, hint && `${id}-hint`]
    .filter(Boolean)
    .join(" ");
  return (
    <div className={className}>
      <label htmlFor={id} className="label">
        {label}
      </label>
      <div className="flex gap-2">
        <input
          id={id}
          name={name}
          type="text"
          inputMode="decimal"
          autoComplete="off"
          spellCheck={false}
          placeholder={placeholder}
          className={cn(
            "input min-w-0 flex-1 tabular-nums",
            error && "input-error",
          )}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          onBlur={onBlur}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedBy || undefined}
        />
        {after}
      </div>
      {hint && (
        <p id={`${id}-hint`} className="mt-1 text-xs text-muted-foreground">
          {hint}
        </p>
      )}
      {error && (
        <p id={`${id}-error`} className="mt-1 text-xs text-destructive">
          {error}
        </p>
      )}
      {formState && name && <FieldError formState={formState} name={name} />}
    </div>
  );
}
