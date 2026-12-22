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
    expect(offenders(/\bduration-(\d+|\[[^\]]+\])/, stylesheet)).toEqual([]);
  });

  it("takes easing from the motion tokens", () => {
    expect(offenders(/\bease-\[/, stylesheet)).toEqual([]);
  });

  it("names the properties a transition animates", () => {
    expect(offenders(/\btransition-all\b/, stylesheet)).toEqual([]);
  });
});
