import { describe, expect, it } from "vitest";
import { cleanNumberText, parseLooseNumber } from "./numbers";

describe("a number field reads what people type", () => {
  it.each([
    ["2200", "2200"],
    [" 2 200 ", "2200"],
    ["2200 kcal", "2200"],
    ["72,5", "72.5"],
    ["72.5 kg", "72.5"],
    ["0,75", "0.75"],
    ["1,800", "1800"],
    ["1,800.5", "1800.5"],
    ["30%", "30"],
    ["150g", "150"],
    ["", ""],
    ["   ", ""],
  ])("%j becomes %j", (typed, sent) => {
    expect(cleanNumberText(typed)).toBe(sent);
  });

  it.each(["abc", "7..2", "1,2,3"])("%j is not a number", (typed) => {
    expect(cleanNumberText(typed)).toBeNull();
    expect(parseLooseNumber(typed)).toBeNull();
  });

  it("parses to a number, empty to nothing", () => {
    expect(parseLooseNumber("72,5")).toBe(72.5);
    expect(parseLooseNumber("")).toBeNull();
  });
});
