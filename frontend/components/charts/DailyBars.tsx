"use client";

import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  ReferenceLine,
  ResponsiveContainer,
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

type Point = { date: string; [key: string]: string | number | null };

/** One bar a day against a dashed target. */
export default function DailyBars({
  points,
  dataKey,
  name,
  target,
  unit,
  fill,
}: {
  points: Point[];
  dataKey: string;
  name: string;
  target?: number | null;
  unit?: string;
  /** The bar's colour and strength, from its value. */
  fill: (value: number | null) => { fill: string; fillOpacity: number };
}) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <BarChart
        data={points}
        margin={{ top: 10, right: 8, left: -12, bottom: 0 }}
        accessibilityLayer
      >
        <CartesianGrid {...GRID} />
        <XAxis
          dataKey="date"
          tickFormatter={dateTick}
          minTickGap={35}
          {...AXIS}
        />
        <YAxis width={unit ? 44 : 52} unit={unit} {...AXIS} />
        <Tooltip contentStyle={TOOLTIP_STYLE} labelFormatter={dateLabel} />
        {target ? (
          <ReferenceLine y={target} strokeWidth={1.5} {...TARGET_LINE} />
        ) : null}
        <Bar
          dataKey={dataKey}
          name={name}
          radius={[2, 2, 0, 0]}
          isAnimationActive={false}
        >
          {points.map((point) => (
            <Cell key={point.date} {...fill(point[dataKey] as number | null)} />
          ))}
        </Bar>
      </BarChart>
    </ResponsiveContainer>
  );
}
