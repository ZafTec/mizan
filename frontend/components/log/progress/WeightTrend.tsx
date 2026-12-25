"use client";

import { WeightTrendLine } from "@/components/charts";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { EmptyState } from "@/components/ui/states";
import { ChartPanel, DataRows } from "./ChartPanel";
import type { WeightPoint } from "./types";

export function WeightTrend({
  points,
  target,
}: {
  points: WeightPoint[];
  target?: number | null;
}) {
  return (
    <ChartPanel
      id="weight-trend"
      title="Bodyweight (kg)"
      aside="Weigh-ins and their 7-day average"
    >
      {points.length ? (
        <>
          <div className="h-52">
            <WeightTrendLine points={points} target={target} />
          </div>
          <DataRows
            rows={points}
            columns={[
              { key: "weight", label: "Weigh-in (kg)" },
              { key: "rollingAvg", label: "7-day trend (kg)" },
            ]}
          />
        </>
      ) : (
        <EmptyState
          action={
            <LogEntryButton kind="measurement" className="text-link">
              Add a measurement
            </LogEntryButton>
          }
        >
          Add a weigh-in to start seeing your rolling trend.
        </EmptyState>
      )}
    </ChartPanel>
  );
}
