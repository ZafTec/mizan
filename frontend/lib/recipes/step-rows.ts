import type { components } from "@/types/api.generated";

export type RecipeStep = components["schemas"]["RecipeStepDto"];
export type RecipeStepInput = components["schemas"]["RecipeStepInput"];

/** Steps that stand together under one part, with the number each has in the whole recipe. */
export type StepGroup<T> = {
  section: string | null;
  steps: { step: T; number: number }[];
};

/** Splits the steps where the part changes. Their order is the method, so none moves. */
export function groupSteps<T extends { section?: string | null }>(
  steps: T[],
): StepGroup<T>[] {
  const groups: StepGroup<T>[] = [];
  steps.forEach((step, index) => {
    const section = step.section ?? null;
    if (groups.at(-1)?.section !== section || groups.length === 0)
      groups.push({ section, steps: [] });
    groups.at(-1)!.steps.push({ step, number: index + 1 });
  });
  return groups;
}

/**
 * The editor shows one flat list: a step, or the name of a part above the steps
 * it holds. A row can then move anywhere without a second list to keep in step.
 */
export type StepRow = {
  key: number;
  kind: "step" | "part";
  text: string;
  estimated: boolean;
};

let nextKey = 0;
export function newRow(
  kind: StepRow["kind"] = "step",
  text = "",
  estimated = false,
): StepRow {
  nextKey += 1;
  return { key: nextKey, kind, text, estimated };
}

export function rowsFrom(steps: RecipeStepInput[]): StepRow[] {
  return groupSteps(steps).flatMap((group) => [
    ...(group.section ? [newRow("part", group.section)] : []),
    ...group.steps.map(({ step }) => newRow("step", step.text, step.estimated)),
  ]);
}

/** The steps to send. Empty rows are dropped, and a step belongs to the part named above it. */
export function stepsFrom(rows: StepRow[]): RecipeStepInput[] {
  let section: string | null = null;
  const steps: RecipeStepInput[] = [];
  for (const row of rows) {
    const text = row.text.trim();
    if (!text) continue;
    if (row.kind === "part") section = text;
    else steps.push({ text, section, estimated: row.estimated });
  }
  return steps;
}

/** The notes to send, one to a line. */
export function notesFrom(text: string): string[] {
  return text
    .split("\n")
    .map((line) => line.trim())
    .filter(Boolean);
}

/** Pasted text as rows: a line is a step, and a short line that ends in a colon names a part. */
export function rowsFromPaste(text: string): StepRow[] {
  return notesFrom(text).map((line) =>
    /^\p{L}[^:.!?]{0,59}:$/u.test(line)
      ? newRow("part", line.slice(0, -1))
      : newRow("step", line),
  );
}

/**
 * What a row becomes when its text holds a line break: from Enter, or from
 * several lines pasted in. The text after the break goes to rows of its own.
 */
export function splitRow(row: StepRow, text: string): StepRow[] {
  const [first, ...rest] = rowsFromPaste(text);
  if (!first) return [{ ...row, text: "" }];
  const kind: StepRow["kind"] =
    row.kind === "part" || first.kind === "part" ? "part" : "step";
  const rows = [
    ...(/^\s*\n/.test(text) && kind === "step" ? [newRow()] : []),
    { ...row, kind, text: first.text },
    ...rest.map((next) => ({ ...next, estimated: row.estimated })),
  ];
  // Enter at the end of a row asks for an empty one to write in.
  return /\n\s*$/.test(text) ? [...rows, newRow()] : rows;
}

/** Moves a row one place. At either end the list stays as it is. */
export function moveRow(rows: StepRow[], key: number, by: -1 | 1): StepRow[] {
  const from = rows.findIndex((row) => row.key === key);
  const to = from + by;
  if (from < 0 || to < 0 || to >= rows.length) return rows;
  const next = [...rows];
  [next[from], next[to]] = [next[to], next[from]];
  return next;
}
