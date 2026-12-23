import { describe, expect, it } from "vitest";
import { readQuota } from "./quota";

describe("a daily allowance on the billing page", () => {
  const cases: [string, number, number, ReturnType<typeof readQuota>][] = [
    ["none used", 0, 100, { share: 0, text: "0 of 100", state: null }],
    ["some used", 25, 100, { share: 0.25, text: "25 of 100", state: null }],
    ["all used", 100, 100, { share: 1, text: "100 of 100", state: "Used up" }],
    [
      "over, bar clamped",
      120,
      100,
      { share: 1, text: "120 of 100", state: "Used up" },
    ],
    [
      "not on the plan",
      0,
      0,
      { share: 0, text: "Not on your plan", state: null },
    ],
  ];
  for (const [name, used, limit, expected] of cases)
    it(name, () => expect(readQuota(used, limit)).toEqual(expected));
});
