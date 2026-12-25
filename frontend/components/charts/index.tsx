"use client";

import dynamic from "next/dynamic";
import { Skeleton } from "@/components/ui/skeleton";

// Recharts is about 150 KB. A page draws its figures and tables at once and
// fetches the drawing after, so import charts from here, never from their file.
const waiting = () => <Skeleton className="size-full min-h-44" />;

export const DailyBars = dynamic(() => import("./DailyBars"), {
  ssr: false,
  loading: waiting,
});
export const WeightTrendLine = dynamic(() => import("./WeightTrendLine"), {
  ssr: false,
  loading: waiting,
});
export const StrengthLine = dynamic(() => import("./StrengthLine"), {
  ssr: false,
  loading: waiting,
});
export const SeriesLines = dynamic(() => import("./SeriesLines"), {
  ssr: false,
  loading: waiting,
});
