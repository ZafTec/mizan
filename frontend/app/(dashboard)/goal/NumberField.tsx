"use client";

import type { ReactNode } from "react";
import { getFieldError, type FormState } from "@/helper/FormErrorHandler";
import { Field } from "@/components/ui/field";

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
  const wrong =
    error || (formState && name ? getFieldError(formState, name) : undefined);
  return (
    <Field
      className={className}
      label={label}
      hint={hint}
      error={wrong}
      after={after}
    >
      <input
        id={id}
        name={name}
        type="text"
        inputMode="decimal"
        autoComplete="off"
        spellCheck={false}
        placeholder={placeholder}
        className="input tabular-nums"
        value={value}
        onChange={(event) => onChange(event.target.value)}
        onBlur={onBlur}
      />
    </Field>
  );
}
