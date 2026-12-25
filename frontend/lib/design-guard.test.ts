import { describe, expect, it } from "vitest";
import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative } from "node:path";

// The design tokens are the only source of corner and motion values (#293, #147).
// A component that names its own value drifts from DESIGN.md without anyone noticing,
// so this test reads the source and names every file that does.

const root = join(import.meta.dir, "..");
const scanned = ["app", "components", "lib"];

function sources(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return sources(path);
    return /\.(tsx?|css)$/.test(name) && !/\.test\.tsx?$/.test(name)
      ? [path]
      : [];
  });
}

const files = scanned.flatMap((dir) => sources(join(root, dir)));

function offenders(
  pattern: RegExp,
  skip: (file: string) => boolean = () => false,
) {
  return files
    .filter((file) => !skip(file))
    .flatMap((file) =>
      readFileSync(file, "utf8")
        .split("\n")
        .flatMap((line, i) =>
          pattern.test(line) ? [`${relative(root, file)}:${i + 1}`] : [],
        ),
    );
}

const stylesheet = (file: string) => file.endsWith(".css");

describe("design tokens", () => {
  it("draws corners with rounded-md, not the larger steps", () => {
    expect(
      offenders(
        /\brounded(-(t|b|l|r|tl|tr|bl|br|s|e))?-(xl|2xl|3xl|4xl)\b/,
        stylesheet,
      ),
    ).toEqual([]);
  });

  it("takes durations from the motion tokens", () => {
    expect(offenders(/\bduration-(\d+|\[[^\]]+\])/)).toEqual([]);
  });

  it("takes easing from the motion tokens", () => {
    expect(offenders(/\bease-\[/, stylesheet)).toEqual([]);
  });

  // A colour is a role (`text-muted-foreground`, `bg-danger-wash`), so it is
  // right in both themes; a palette step or a hex value is right in one (#150).
  it("takes colours from the semantic tokens", () => {
    const palette =
      "gray|slate|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose|charcoal-blue|verdigris|tuscan-sun|sandy-brown|burnt-peach|brand|accent";
    const brandMarks = (file: string) =>
      stylesheet(file) || file.endsWith("brand-icons.tsx");
    expect(
      offenders(new RegExp(`-(${palette})-\\d{2,3}\\b`), stylesheet),
    ).toEqual([]);
    expect(
      offenders(
        /\bdark:(bg|text|border|fill|stroke|ring|from|to|via)-/,
        stylesheet,
      ),
    ).toEqual([]);
    expect(offenders(/["'[]#[0-9a-fA-F]{3,8}["'\]]/, brandMarks)).toEqual([]);
  });

  it("names the properties a transition animates", () => {
    expect(offenders(/\btransition-all\b/, stylesheet)).toEqual([]);
  });

  // DESIGN.md and the board are read by people and agents who never open the
  // stylesheet, so both must state the tokens it has (#374).
  it("are the ones DESIGN.md and the design board state", () => {
    const css = readFileSync(join(root, "app/globals.css"), "utf8");
    const values = (start: string) => {
      const from = css.indexOf(start);
      const body = css.slice(from, css.indexOf("\n}", from));
      return [...body.matchAll(/^ {2}--([\w-]+): ([^;]+);/gm)]
        .filter(([, name]) => !name.startsWith("scrollbar"))
        .map(([, name, value]) => [name, value] as const);
    };
    const light = values(":root {\n");
    const dark = values(".dark {\n");
    expect(dark.map(([name]) => name)).toEqual(light.map(([name]) => name));

    const design = readFileSync(join(root, "../DESIGN.md"), "utf8");
    const colors = design.slice(
      design.indexOf("colors:\n"),
      design.indexOf("typography:\n"),
    );
    expect(
      Object.fromEntries(
        [...colors.matchAll(/^ {2}([\w-]+): "([^"]+)"/gm)].map((m) => [
          m[1],
          m[2],
        ]),
      ),
    ).toEqual(
      Object.fromEntries([
        ...light,
        ...dark.map(([name, value]) => [`${name}-dark`, value]),
      ]),
    );

    const board = readFileSync(
      join(root, "../design/Language.dc.html"),
      "utf8",
    );
    for (const [theme, tokens] of [
      ["light", light],
      ["dark", dark],
    ] as const)
      for (const [name, value] of tokens)
        expect(
          board.slice(board.indexOf(`.sheet.${theme} {`)).split("}")[0],
        ).toContain(`--${name}: ${value};`);
  });
});
