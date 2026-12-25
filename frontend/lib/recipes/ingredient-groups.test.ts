import { describe, expect, it } from "vitest";
import { groupBySection } from "./ingredient-groups";

describe("groupBySection", () => {
  it("puts lines with no part first and keeps each line's own place", () => {
    const groups = groupBySection([
      { name: "Tomato", section: "Sauce" },
      { name: "Beef", section: null },
      { name: "Yogurt", section: "Dip" },
      { name: "Garlic", section: "Sauce" },
      { name: "Bread" },
    ]);

    expect(
      groups.map((group) => [
        group.section,
        group.lines.map(({ line, index }) => `${index} ${line.name}`),
      ]),
    ).toEqual([
      [null, ["1 Beef", "4 Bread"]],
      ["Sauce", ["0 Tomato", "3 Garlic"]],
      ["Dip", ["2 Yogurt"]],
    ]);
  });

  it("has no group without lines", () => {
    expect(groupBySection([])).toEqual([]);
    expect(groupBySection([{ section: "Sauce" }])).toHaveLength(1);
  });
});
