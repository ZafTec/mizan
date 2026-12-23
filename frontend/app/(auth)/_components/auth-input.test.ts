import { describe, expect, it } from "vitest";
import {
  MIN_PASSWORD_LENGTH,
  cleanEmail,
  passwordStrength,
  planContext,
  signInContext,
} from "./auth-input";

describe("cleanEmail", () => {
  it("drops whitespace a paste brings along", () => {
    expect(cleanEmail(" pat@example.com\n")).toBe("pat@example.com");
    expect(cleanEmail("pat @example.com")).toBe("pat@example.com");
    expect(cleanEmail("\tpat@example.com ")).toBe("pat@example.com");
  });

  it("leaves a clean address alone", () => {
    expect(cleanEmail("Pat.Lee+mizan@example.com")).toBe(
      "Pat.Lee+mizan@example.com",
    );
  });
});

describe("passwordStrength", () => {
  it("says nothing for an empty field", () => {
    expect(passwordStrength("")).toBe("");
  });

  it("calls anything under the minimum weak", () => {
    expect(passwordStrength("Ab1!".padEnd(MIN_PASSWORD_LENGTH - 1, "x"))).toBe(
      "Weak",
    );
  });

  it("rises with length and variety", () => {
    expect(passwordStrength("abcdefghij")).toBe("Weak");
    expect(passwordStrength("Abcdefghij1")).toBe("Fair");
    expect(passwordStrength("Abcdefghijkl1!")).toBe("Strong");
  });
});

describe("signInContext", () => {
  it("names checkout, connections and the consoles", () => {
    expect(signInContext("/billing?checkout=pro")).toMatch(/checkout/);
    expect(signInContext("/oauth/consent?request=x")).toMatch(/connect/);
    expect(signInContext("/profile/mcp")).toMatch(/Claude/);
    expect(signInContext("/admin/users")).toMatch(/administrator/);
    expect(signInContext("/trainer")).toMatch(/coach/);
  });

  it("adds no line for ordinary pages", () => {
    expect(signInContext(null)).toBeNull();
    expect(signInContext("/today")).toBeNull();
    expect(signInContext("/billing")).toBeNull();
  });
});

describe("planContext", () => {
  it("names the plan picked on the pricing table", () => {
    expect(planContext("pro")).toMatch(/Pro, monthly/);
    expect(planContext("pro-yearly")).toMatch(/Pro, yearly/);
  });

  it("ignores anything else", () => {
    expect(planContext(null)).toBeNull();
    expect(planContext("enterprise")).toBeNull();
  });
});
