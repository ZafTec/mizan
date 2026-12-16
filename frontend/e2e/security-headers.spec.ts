import { expect, test } from "@playwright/test";

// #214: every page carries a CSP, and the pages load without breaking it.
const PAGES = ["/", "/login", "/register", "/recipes", "/contact"];

test.describe("content security policy", () => {
  for (const path of PAGES) {
    test(`${path} loads under the policy`, async ({ page }) => {
      const violations: string[] = [];
      page.on("console", (message) => {
        if (/Content Security Policy/i.test(message.text())) {
          violations.push(message.text());
        }
      });
      await page.exposeFunction("reportCspViolation", (text: string) => {
        violations.push(text);
      });
      await page.addInitScript(() => {
        document.addEventListener("securitypolicyviolation", (event) => {
          (
            window as unknown as {
              reportCspViolation: (text: string) => void;
            }
          ).reportCspViolation(
            `${event.violatedDirective} ${event.blockedURI}`,
          );
        });
      });

      const response = await page.goto(path);

      expect(response?.headers()["content-security-policy"]).toContain(
        "frame-ancestors 'none'",
      );
      await page.waitForLoadState("networkidle");
      expect(violations).toEqual([]);
    });
  }
});
