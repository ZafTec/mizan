import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { clientApi } from "@/lib/api.client";
import { moveLocalGlasses } from "./localGlasses";

vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));
const api = vi.mocked(clientApi);

beforeEach(() => localStorage.clear());
afterEach(() => api.mockReset());

it("moves each day's glasses once, and never more than one drink can hold", async () => {
  localStorage.setItem("mizan-hydration-2026-12-24", "3");
  localStorage.setItem("mizan-hydration-2026-12-20", "40");
  localStorage.setItem("mizan-hydration-2026-12-21", "0");
  localStorage.setItem("mizan-hydration-nonsense", "2");
  localStorage.setItem("other", "kept");
  api.mockResolvedValue({});

  expect(await moveLocalGlasses("2026-12-25")).toBe(true);

  expect(
    api.mock.calls
      .map(([, options]) => [options?.body, options?.headers])
      .sort((a, b) => JSON.stringify(a).localeCompare(JSON.stringify(b))),
  ).toEqual([
    [
      { volumeMl: 5000, date: "2026-12-20" },
      { "Idempotency-Key": "glasses-2026-12-20" },
    ],
    [
      { volumeMl: 750, date: "2026-12-24" },
      { "Idempotency-Key": "glasses-2026-12-24" },
    ],
  ]);
  expect(Object.keys(localStorage)).toEqual(["other"]);
  expect(await moveLocalGlasses("2026-12-25")).toBe(false);
});

it("keeps the glasses when the move fails, for the next visit", async () => {
  localStorage.setItem("mizan-hydration-2026-12-24", "3");
  api.mockRejectedValue(new Error("offline"));

  await expect(moveLocalGlasses("2026-12-25")).rejects.toThrow();

  expect(localStorage.getItem("mizan-hydration-2026-12-24")).toBe("3");
});
