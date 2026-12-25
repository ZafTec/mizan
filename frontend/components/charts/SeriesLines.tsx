"use client";

import {
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { AXIS, GRID, TOOLTIP_STYLE } from "./theme";

export interface Series {
  key: string;
  label: string;
  color: string;
  /** A goal: dashed, stepped, no dots. */
  goal?: boolean;
}

/** Several measurements in one unit on one axis. */
export default function SeriesLines({
  data,
  series,
  unit,
}: {
  data: Record<string, string | number | null>[];
  series: Series[];
  unit: string;
}) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <LineChart
        data={data}
        margin={{ top: 10, right: 12, left: 0, bottom: 0 }}
        accessibilityLayer
      >
        <CartesianGrid {...GRID} />
        <XAxis dataKey="date" minTickGap={35} {...AXIS} />
        <YAxis
          domain={["dataMin - 1", "dataMax + 1"]}
          tickFormatter={(value: number) =>
            `${value.toLocaleString(undefined, { maximumFractionDigits: 1 })} ${unit}`
          }
          width={60}
          {...AXIS}
        />
        <Tooltip
          contentStyle={TOOLTIP_STYLE}
          formatter={(value, name) => [`${value} ${unit}`, name]}
        />
        <Legend
          formatter={(label) => (
            <span className="text-xs text-foreground">{label}</span>
          )}
        />
        {series.map((item) => (
          <Line
            key={item.key}
            type={item.goal ? "stepAfter" : "monotone"}
            dataKey={item.key}
            name={item.label}
            stroke={item.color}
            strokeWidth={item.goal ? 1.5 : 2}
            strokeDasharray={item.goal ? "6 3" : undefined}
            dot={item.goal ? false : { r: 2.5, fill: item.color }}
            connectNulls
            isAnimationActive={false}
          />
        ))}
      </LineChart>
    </ResponsiveContainer>
  );
}
