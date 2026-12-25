import { describe, expect, it } from "vitest";
import {
  groupSteps,
  moveRow,
  newRow,
  notesFrom,
  rowsFrom,
  rowsFromPaste,
  splitRow,
  stepsFrom,
} from "./step-rows";

const step = (text: string, section: string | null = null) => ({
  text,
  section,
  estimated: false,
});

describe("recipe steps", () => {
  it("keeps the method's order and numbers it through the parts", () => {
    const groups = groupSteps([
      step("Boil"),
      step("Blend", "Sauce"),
      step("Fry", "Filling"),
      step("Warm", "Sauce"),
    ]);
    expect(
      groups.map((g) => [
        g.section,
        ...g.steps.map((s) => `${s.number} ${s.step.text}`),
      ]),
    ).toEqual([
      [null, "1 Boil"],
      ["Sauce", "2 Blend"],
      ["Filling", "3 Fry"],
      ["Sauce", "4 Warm"],
    ]);
  });

  it("sends back what it was given, without the rows left empty", () => {
    const steps = [
      step("Boil"),
      step("Blend", "Sauce"),
      { ...step("Warm", "Sauce"), estimated: true },
    ];
    const rows = rowsFrom(steps);
    expect(rows.map((row) => row.kind)).toEqual([
      "step",
      "part",
      "step",
      "step",
    ]);
    expect(stepsFrom([...rows, newRow(), newRow("part")])).toEqual(steps);
  });

  it("puts a step that moves past a part's name into that part", () => {
    const rows = rowsFrom([step("Boil"), step("Blend", "Sauce")]);
    expect(stepsFrom(moveRow(rows, rows[0].key, 1))).toEqual([
      step("Boil", "Sauce"),
      step("Blend", "Sauce"),
    ]);
    expect(moveRow(rows, rows[0].key, -1)).toBe(rows);
  });

  it("reads pasted lines as steps and parts", () => {
    expect(
      rowsFromPaste("Boil the rice.\r\n\r\nSauce:\nBlend: slowly.\n").map(
        (row) => [row.kind, row.text],
      ),
    ).toEqual([
      ["step", "Boil the rice."],
      ["part", "Sauce"],
      ["step", "Blend: slowly."],
    ]);
    expect(notesFrom(" Keeps 3 days. \n\n")).toEqual(["Keeps 3 days."]);
  });

  it("breaks a row at Enter and at the lines of a paste", () => {
    const row = newRow("step", "Boil the rice.", true);
    const split = (text: string, from = row) =>
      splitRow(from, text).map((r) => `${r.kind} ${r.text}`.trim());
    expect(split("Boil the rice.\n")).toEqual(["step Boil the rice.", "step"]);
    expect(split("Boil\n the rice.")).toEqual(["step Boil", "step the rice."]);
    expect(split("\nBoil")).toEqual(["step", "step Boil"]);
    expect(split("\n")).toEqual(["step"]);
    expect(split("Sauce\n", newRow("part"))).toEqual(["part Sauce", "step"]);
    expect(split("Rice:\nBoil.\nDrain.")).toEqual([
      "part Rice",
      "step Boil.",
      "step Drain.",
    ]);
    // The row keeps its key, so the field being written in is not replaced.
    expect(splitRow(row, "Boil\nDrain")[0]).toMatchObject({
      key: row.key,
      estimated: true,
    });
  });
});
