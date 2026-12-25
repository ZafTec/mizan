"use client";

import {
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { AXIS, GRID, TOOLTIP_STYLE, dateLabel, dateTick } from "./theme";

/** One exercise over time; the best day carries the larger teal dot. */
export default function StrengthLine({
  points,
  metric,
  best,
}: {
  points: {
    date: string;
    estimatedMax: number | null;
    volume: number | null;
  }[];
  metric: "estimatedMax" | "volume";
  best: number;
}) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <LineChart
        data={points}
        margin={{ top: 12, right: 12, left: -12, bottom: 0 }}
        accessibilityLayer
      >
        <CartesianGrid {...GRID} />
        <XAxis
          dataKey="date"
          tickFormatter={dateTick}
          minTickGap={35}
          {...AXIS}
        />
        <YAxis width={52} {...AXIS} />
        <Tooltip contentStyle={TOOLTIP_STYLE} labelFormatter={dateLabel} />
        <Line
          type="monotone"
          dataKey={metric}
          name={
            metric === "estimatedMax" ? "Estimated 1RM (kg)" : "Volume (kg)"
          }
          stroke="var(--foreground)"
          strokeWidth={2}
          dot={(props) => {
            const isBest =
              best > 0 && Number(props.payload?.[metric] ?? 0) === best;
            return (
              <circle
                key={`${props.cx}-${props.cy}`}
                cx={props.cx}
                cy={props.cy}
                r={isBest ? 4.5 : 2.5}
                fill={isBest ? "var(--teal)" : "var(--foreground)"}
              />
            );
          }}
          activeDot={{ r: 5 }}
          isAnimationActive={false}
        />
      </LineChart>
    </ResponsiveContainer>
  );
}
