"use client";

import { cleanEmail } from "./auth-input";
import { Field } from "@/components/ui/field";

/**
 * A labelled email field that drops any whitespace as it is typed or pasted,
 * so " pat@example.com " is accepted as the address it plainly is.
 */
export function EmailField({
  value,
  onValueChange,
  error,
  id = "email",
  testId,
}: {
  value: string;
  onValueChange: (email: string) => void;
  error?: string;
  id?: string;
  testId?: string;
}) {
  return (
    <Field label="Email address" error={error}>
      <input
        required
        type="email"
        id={id}
        name="email"
        data-testid={testId}
        autoComplete="email"
        autoCapitalize="none"
        spellCheck={false}
        inputMode="email"
        placeholder="you@example.com"
        value={value}
        onChange={(e) => onValueChange(cleanEmail(e.target.value))}
        className="input min-h-12"
      />
    </Field>
  );
}
