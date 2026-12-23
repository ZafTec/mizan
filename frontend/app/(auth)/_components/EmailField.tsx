"use client";

import { cn } from "@/lib/utils";
import { cleanEmail } from "./auth-input";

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
    <div>
      <label htmlFor={id} className="label">
        Email address
      </label>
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
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${id}-error` : undefined}
        className={cn("input min-h-12", error && "input-error")}
      />
      {error ? (
        <p id={`${id}-error`} className="mt-1.5 text-xs text-destructive">
          {error}
        </p>
      ) : null}
    </div>
  );
}
