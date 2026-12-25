import { afterEach, describe, expect, it } from "vitest";
import {
  addMinute,
  clock,
  EMPTY_SESSION,
  readSession,
  saveSession,
  secondsLeft,
  shortTime,
  type CookTimer,
} from "./cook-session";

const timer: CookTimer = {
  id: "a",
  step: 2,
  label: "10 minutes",
  seconds: 600,
  endsAt: 700_000,
};

afterEach(() => window.sessionStorage.clear());

describe("cook session", () => {
  it("keeps the step and the timers through a reload", () => {
    saveSession("r1", { step: 3, timers: [timer] });
    expect(readSession("r1", 5)).toEqual({ step: 3, timers: [timer] });
    expect(readSession("r2", 5)).toEqual(EMPTY_SESSION);
    // The recipe was edited and is shorter now.
    expect(readSession("r1", 2)).toEqual({ step: 0, timers: [timer] });
  });

  it("starts again when what it finds is not a session", () => {
    window.sessionStorage.setItem("mizan:cook:r1", "{");
    expect(readSession("r1", 5)).toEqual(EMPTY_SESSION);
  });

  it("counts from the moment a timer ends", () => {
    expect(secondsLeft(timer, 100_000)).toBe(600);
    expect(secondsLeft(timer, 699_001)).toBe(1);
    expect(secondsLeft(timer, 900_000)).toBe(0);
  });

  it("adds a minute to a running timer, and starts one again after it ended", () => {
    expect(addMinute(timer, 100_000)).toMatchObject({
      seconds: 660,
      endsAt: 760_000,
    });
    expect(addMinute(timer, 900_000)).toMatchObject({
      seconds: 60,
      endsAt: 960_000,
    });
  });

  it("writes hours only when there are some", () => {
    expect([clock(65), clock(600), clock(5400)]).toEqual([
      "1:05",
      "10:00",
      "1:30:00",
    ]);
    expect([30, 2400, 5400, 90].map(shortTime)).toEqual([
      "30 sec",
      "40 min",
      "1 h 30 min",
      "1 min 30 sec",
    ]);
  });
});
