import type { MacroKey, MacroSplit } from "./macroSplit";

const NAMES: Record<MacroKey, string> = {
  protein: "Protein",
  carbs: "Carbs",
  fat: "Fat",
};

const pct = (value: number | null) =>
  value === null ? "—" : `${Math.round(value)}%`;
const grams = (value: number | null) =>
  value === null ? "—" : `${value.toLocaleString()} g`;

/**
 * Where each segment starts and how wide it is, in percent of the bar. Over
 * 100% the segments are drawn to fit; the note under the bar says so.
 */
function place(split: MacroSplit) {
  const total = split.segments.reduce((sum, s) => sum + (s.percent ?? 0), 0);
  const scale = total > 100 ? 100 / total : 1;
  const placed: (MacroSplit["segments"][number] & {
    start: number;
    width: number;
  })[] = [];
  let offset = 0;
  for (const segment of split.segments) {
    const width = (segment.percent ?? 0) * scale;
    placed.push({ ...segment, start: offset, width });
    offset += width;
  }
  const boundaries = placed
    .filter((s) => s.width > 0)
    .slice(0, -1)
    .map((s) => s.start + s.width);
  return { placed, boundaries };
}

/**
 * Protein, carbs and fat as shares of the calories typed, on one 100% bar.
 * The track is the calories; each segment is a full-width bar scaled from the
 * left and moved to its start, so a change animates with transform only. The
 * labels under it are the numbers and change in place.
 */
export function MacroSplitBar({ split }: { split: MacroSplit }) {
  const { placed, boundaries } = place(split);

  const label =
    split.calories === null
      ? "Macro split: type daily calories to see how protein, carbs and fat share them."
      : `Macro split of ${split.calories.toLocaleString()} kcal: ${split.segments
          .map((s) => `${NAMES[s.key]} ${grams(s.grams)}, ${pct(s.percent)}`)
          .join("; ")}.`;

  return (
    <div className="space-y-3" data-testid="macro-split">
      <div
        role="img"
        aria-label={label}
        className="relative h-2.5 overflow-hidden rounded-md bg-(--surface-inset)"
      >
        {placed.map((segment) => (
          <span
            key={segment.key}
            aria-hidden="true"
            className="absolute inset-y-0 left-0 w-full origin-left transition-transform duration-fast ease-out"
            style={{
              background: `var(--${segment.key})`,
              transform: `translateX(${segment.start}%) scaleX(${segment.width / 100})`,
            }}
          />
        ))}
        {boundaries.map((at, index) => (
          <span
            key={index}
            aria-hidden="true"
            className="absolute inset-y-0 left-0 w-full transition-transform duration-fast ease-out"
            style={{ transform: `translateX(${at}%)` }}
          >
            <span className="absolute inset-y-0 -left-px w-0.5 bg-background" />
          </span>
        ))}
      </div>
      <dl className="grid grid-cols-3 gap-3 text-sm">
        {split.segments.map((segment) => (
          <div key={segment.key}>
            <dt className="flex items-center gap-1.5 text-xs text-muted-foreground">
              <span
                aria-hidden="true"
                className="size-2 shrink-0 rounded-full"
                style={{ background: `var(--${segment.key})` }}
              />
              {NAMES[segment.key]}
            </dt>
            <dd className="mt-0.5 tabular-nums">
              <span className="font-medium text-foreground">
                {grams(segment.grams)}
              </span>{" "}
              <span className="text-muted-foreground">
                {pct(segment.percent)}
              </span>
            </dd>
          </div>
        ))}
      </dl>
      {split.calories === null ? (
        <p className="text-xs text-muted-foreground">
          Type daily calories to see how the macros share them.
        </p>
      ) : (
        split.over && (
          <p className="text-xs text-muted-foreground">
            These macros add up to more than {split.calories.toLocaleString()}{" "}
            kcal.
          </p>
        )
      )}
    </div>
  );
}
