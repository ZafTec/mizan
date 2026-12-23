import { describe, expect, it } from "vitest";
import { dayValue, filterValue } from "./filters";

describe("reading a typed filter", () => {
  it.each([
    ["20", "20"],
    [" 20 ", "20"],
    ["20g", "20"],
    ["30 min", "30"],
    ["1,5", "1.5"],
    ["1.5", "1.5"],
    ["1,200", "1200"],
    ["1,200 kcal", "1200"],
    ["0", "0"],
    [".5", "0.5"],
    ["", null],
    ["   ", null],
    ["-5", null],
    ["lots", null],
    [undefined, null],
  ])("reads %j as %j", (typed, read) => {
    expect(filterValue(typed)).toBe(read);
  });

  it("takes a day only as YYYY-MM-DD", () => {
    expect(dayValue("2026-09-01")).toBe("2026-09-01");
    expect(dayValue("1/9/2026")).toBeNull();
    expect(dayValue(undefined)).toBeNull();
  });
});
