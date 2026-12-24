/** The lines of one part of a recipe, each with its place in the recipe's own order. */
export type IngredientGroup<T> = {
  section: string | null;
  lines: { line: T; index: number }[];
};

/**
 * Puts the lines of one part (sauce, dough) together, in the order the parts
 * first appear. Lines with no part come first, so none sits under a heading that
 * is not its own.
 */
export function groupBySection<T extends { section?: string | null }>(
  lines: T[],
): IngredientGroup<T>[] {
  const groups = new Map<string | null, IngredientGroup<T>>([
    [null, { section: null, lines: [] }],
  ]);
  lines.forEach((line, index) => {
    const section = line.section ?? null;
    const group = groups.get(section) ?? { section, lines: [] };
    group.lines.push({ line, index });
    groups.set(section, group);
  });
  return [...groups.values()].filter((group) => group.lines.length > 0);
}
