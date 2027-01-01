"use client";

import { useEffect, useState } from "react";

const WORDS = [
  "Thinking…",
  "Weighing it up…",
  "Checking the numbers…",
  "Putting it together…",
];
const WORDS_MS = 2600;

/**
 * The assistant is working on an answer. `doing` names the tool it is using, when
 * there is one. A screen reader hears one sentence, not each change of words.
 */
export function Thinking({ doing }: { doing?: string }) {
  const [step, setStep] = useState(0);

  useEffect(() => {
    const timer = setInterval(
      () => setStep((current) => (current + 1) % WORDS.length),
      WORDS_MS,
    );
    return () => clearInterval(timer);
  }, []);

  const words = doing ?? WORDS[step];
  return (
    <div
      data-testid="thinking"
      className="flex items-center gap-2 text-sm text-muted-foreground transition-opacity duration-medium ease-out starting:opacity-0"
    >
      <span role="status" className="sr-only">
        {doing ?? "The assistant is writing…"}
      </span>
      <Bowls />
      <span
        key={words}
        aria-hidden="true"
        className="transition-opacity duration-medium ease-out starting:opacity-0"
      >
        {words}
      </span>
    </div>
  );
}

/** Mizan's mark without its frame: the two upper bowls lift off and land again. Whole with reduced motion. */
function Bowls() {
  return (
    <svg
      aria-hidden="true"
      viewBox="28 30 52 52"
      className="size-6 shrink-0 text-teal"
      fill="none"
      stroke="currentColor"
      strokeWidth="3.4"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <path d="M35,64H73M39,64C39,73 45,79 54,79C63,79 69,73 69,64" />
      <path
        className="animate-bowl-middle"
        d="M39,49H69M42.5,49C42.5,57 47,62 54,62C61,62 65.5,57 65.5,49"
      />
      <path
        className="animate-bowl-top"
        d="M42,36H66M45,36C45,43 49,47 54,47C59,47 63,43 63,36"
      />
    </svg>
  );
}
