"use client";

import {
  CartesianGrid,
  ComposedChart,
  Line,
  ReferenceLine,
  ResponsiveContainer,
  Scatter,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import {
  AXIS,
  GRID,
  TARGET_LINE,
  TOOLTIP_STYLE,
  dateLabel,
  dateTick,
} from "./theme";

/** Weigh-ins as dots under their 7-day average. */
export default function WeightTrendLine({
  points,
  target,
}: {
  points: { date: string; weight: number; rollingAvg: number }[];
  target?: number | null;
}) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <ComposedChart
        data={points}
        margin={{ top: 10, right: 12, left: -12, bottom: 0 }}
        accessibilityLayer
      >
        <CartesianGrid {...GRID} />
        <XAxis
          dataKey="date"
          tickFormatter={dateTick}
          minTickGap={35}
          {...AXIS}
        />
        <YAxis
          domain={["dataMin - 1", "dataMax + 1"]}
          tickFormatter={(value: number) =>
            value.toLocaleString(undefined, { maximumFractionDigits: 1 })
          }
          width={52}
          {...AXIS}
        />
        <Tooltip contentStyle={TOOLTIP_STYLE} labelFormatter={dateLabel} />
        {target ? (
          <ReferenceLine
            y={target}
            strokeOpacity={0.75}
            label={{
              value: `Goal ${target} kg`,
              position: "insideBottomRight",
              fill: "var(--teal)",
              fontSize: 10,
            }}
            {...TARGET_LINE}
          />
        ) : null}
        <Scatter
          dataKey="weight"
          name="Weigh-in (kg)"
          fill="var(--muted-foreground)"
          fillOpacity={0.55}
          isAnimationActive={false}
        />
        <Line
          type="monotone"
          dataKey="rollingAvg"
          name="7-day trend (kg)"
          stroke="var(--teal)"
          strokeWidth={2.5}
          dot={{ r: 0 }}
          activeDot={{ r: 4 }}
          isAnimationActive={false}
        />
      </ComposedChart>
    </ResponsiveContainer>
  );
}
