"use client";

import { useState } from "react";

type Door = "web" | "telegram" | "mcp";

const DOORS: { id: Door; label: string }[] = [
  { id: "web", label: "Web log" },
  { id: "telegram", label: "Telegram photo" },
  { id: "mcp", label: "AI assistant" },
];

export function HeroProofCard() {
  const [door, setDoor] = useState<Door>("web");

  return (
    <div className="card">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border px-4 py-3">
        <div
          role="tablist"
          aria-label="Three ways to log"
          className="inline-flex rounded-[3px] bg-muted p-0.5"
        >
          {DOORS.map((item) => (
            <button
              key={item.id}
              type="button"
              role="tab"
              aria-selected={door === item.id}
              onClick={() => setDoor(item.id)}
              className={`rounded-[2px] px-2.5 py-1 text-xs font-medium transition-colors ${
                door === item.id
                  ? "bg-card text-foreground font-semibold"
                  : "text-muted-foreground hover:text-foreground"
              }`}
            >
              {item.label}
            </button>
          ))}
        </div>
        <span className="tabular-nums text-[11.5px] font-semibold text-chart-1">
          Under 10 sec
        </span>
      </div>

      {door === "web" && (
        <div>
          <div className="border-b border-border px-5 py-4">
            <div className="flex items-baseline justify-between">
              <span className="eyebrow">Calories remaining</span>
              <span className="tabular-nums text-xs text-muted-foreground">
                1,840 / 2,200 kcal eaten
              </span>
            </div>
            <div className="tabular-nums mt-1 text-3xl font-semibold tracking-[-0.03em]">
              360{" "}
              <span className="text-sm font-normal text-muted-foreground">
                kcal left
              </span>
            </div>
            <div className="mt-2.5 h-1.5 overflow-hidden rounded-[1px] bg-muted">
              <div className="h-full bg-foreground" style={{ width: "84%" }} />
            </div>
            <div className="mt-3 grid grid-cols-3 gap-3">
              <MacroReadout label="Protein" value="142" target="/ 160 g" />
              <MacroReadout label="Carbs" value="188" target="/ 220 g" />
              <MacroReadout label="Fat" value="61" target="/ 73 g" />
            </div>
          </div>
          <div>
            <MealRow
              name="Shiro wat & injera"
              meta="Lunch · 1 serving · Recipe"
              kcal="612 kcal"
            />
            <MealRow
              name="Greek yogurt, oats"
              meta="Breakfast · 250 g"
              kcal="389 kcal"
            />
            <div className="flex items-center justify-between bg-surface-inset px-5 py-2.5 text-xs text-muted-foreground">
              <span>Snack draft kept locally · Undo ready</span>
              <span className="font-semibold text-chart-1">18 g P left</span>
            </div>
          </div>
        </div>
      )}

      {door === "telegram" && (
        <div className="space-y-3 px-5 py-5">
          <div className="ml-auto max-w-[82%] rounded-[3px] border border-border bg-surface-inset px-3.5 py-2.5 text-xs">
            <p className="font-semibold text-foreground">
              Photo sent to @MizanBot
            </p>
            <p className="mt-1 text-muted-foreground">
              “Lunch — chicken bowl with rice and avocado”
            </p>
          </div>
          <div className="max-w-[90%] rounded-[3px] border border-chart-1/30 bg-teal-soft px-3.5 py-3 text-xs">
            <p className="font-semibold text-foreground">
              Estimate ready — confirm to log
            </p>
            <div className="mt-2 space-y-1 tabular-nums text-muted-foreground">
              <div className="flex justify-between">
                <span>Grilled chicken (180 g)</span>
                <span className="text-foreground">297 kcal · 56 g P</span>
              </div>
              <div className="flex justify-between">
                <span>Jasmine rice (180 g)</span>
                <span className="text-foreground">234 kcal · 5 g P</span>
              </div>
              <div className="flex justify-between">
                <span>Avocado (80 g)</span>
                <span className="text-foreground">128 kcal · 2 g P</span>
              </div>
            </div>
            <div className="mt-3 flex gap-2">
              <span className="inline-flex rounded-[2px] bg-foreground px-3 py-1 text-[11px] font-semibold text-background">
                Confirm · 659 kcal
              </span>
              <span className="inline-flex rounded-[2px] border border-input bg-card px-2.5 py-1 text-[11px]">
                Edit grams
              </span>
            </div>
          </div>
          <p className="text-[11px] text-muted-foreground">
            Never a silent write — every photo estimate waits for your tap.
          </p>
        </div>
      )}

      {door === "mcp" && (
        <div className="space-y-3 px-5 py-5">
          <div className="rounded-[3px] border border-border bg-surface-inset px-3.5 py-2.5 text-xs">
            <p className="eyebrow mb-1">Claude · Connected via OAuth MCP</p>
            <p className="text-foreground">
              “How much protein do I have left today, and log a 200 g Greek
              yogurt snack?”
            </p>
          </div>
          <div className="rounded-[3px] border border-border bg-card px-3.5 py-3 text-xs space-y-1.5">
            <p className="font-mono text-[11px] text-chart-1">
              → get_day_diary(date: today) · scoped to your grant
            </p>
            <p className="font-mono text-[11px] text-chart-1">
              → log_food(food: &quot;Greek yogurt&quot;, grams: 200)
            </p>
            <p className="pt-1 text-foreground">
              Logged 200 g Greek yogurt (194 kcal, 18 g protein). You are now at{" "}
              <strong className="tabular-nums">160 / 160 g protein</strong> for
              the day.
            </p>
          </div>
          <p className="text-[11px] text-muted-foreground">
            Authorised as you — revoke individual permissions anytime in
            Connected apps.
          </p>
        </div>
      )}
    </div>
  );
}

function MacroReadout({
  label,
  value,
  target,
}: {
  label: string;
  value: string;
  target: string;
}) {
  return (
    <div>
      <div className="eyebrow">{label}</div>
      <div className="tabular-nums mt-0.5 text-[13px]">
        <b className="font-semibold text-foreground">{value}</b>{" "}
        <span className="text-muted-foreground">{target}</span>
      </div>
    </div>
  );
}

function MealRow({
  name,
  meta,
  kcal,
}: {
  name: string;
  meta: string;
  kcal: string;
}) {
  return (
    <div className="flex items-center gap-3 border-b border-border px-5 py-3 last:border-b-0">
      <div className="min-w-0 flex-1">
        <div className="text-[13.5px] font-medium text-foreground">{name}</div>
        <div className="text-[11.5px] text-muted-foreground">{meta}</div>
      </div>
      <div className="tabular-nums text-[13px] text-muted-foreground">
        {kcal}
      </div>
    </div>
  );
}
