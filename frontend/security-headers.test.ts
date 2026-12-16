import { describe, expect, it } from "vitest";
import {
  contentSecurityPolicy,
  strictTransportSecurity,
} from "./security-headers";

const production = {
  apiUrl: "https://mizan.zaftech.co/api",
  mediaUrl: "https://media.example.com/bucket",
  faroUrl: "https://faro.example.com/collect/abc",
  gaMeasurementId: "G-TEST",
  development: false,
};

function directive(policy: string, name: string): string[] {
  const found = policy.split("; ").find((part) => part.startsWith(`${name} `));
  return found ? found.split(" ").slice(1) : [];
}

describe("contentSecurityPolicy", () => {
  it("lets the page talk to the API, media, Faro, Paddle and analytics", () => {
    const policy = contentSecurityPolicy(production, ["'none'"]);
    const connect = directive(policy, "connect-src");
    expect(connect).toEqual(
      expect.arrayContaining([
        "'self'",
        "https://mizan.zaftech.co",
        "https://media.example.com",
        "https://faro.example.com",
        "https://*.paddle.com",
        "https://*.google-analytics.com",
      ]),
    );
    expect(directive(policy, "frame-src")).toContain("https://*.paddle.com");
    expect(directive(policy, "frame-ancestors")).toEqual(["'none'"]);
    expect(directive(policy, "object-src")).toEqual(["'none'"]);
  });

  it("leaves out what is not set, and dev-only sources in production", () => {
    const policy = contentSecurityPolicy({ development: false }, [
      "'self'",
      "https://web.telegram.org",
    ]);
    expect(policy).not.toContain("googletagmanager");
    expect(policy).not.toContain("unsafe-eval");
    expect(directive(policy, "connect-src")).not.toContain("ws:");
    expect(directive(policy, "frame-ancestors")).toEqual([
      "'self'",
      "https://web.telegram.org",
    ]);
  });

  it("allows the dev server's eval and hot reload in development", () => {
    const policy = contentSecurityPolicy({ development: true }, ["'none'"]);
    expect(directive(policy, "script-src")).toContain("'unsafe-eval'");
    expect(directive(policy, "connect-src")).toContain("ws:");
  });
});

describe("strictTransportSecurity", () => {
  it("is sent outside development only", () => {
    expect(strictTransportSecurity(production)).toBe(
      "max-age=31536000; includeSubDomains",
    );
    expect(strictTransportSecurity({ development: true })).toBeUndefined();
  });
});
