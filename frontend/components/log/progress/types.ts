export type ChartTargets = {
  calories?: number | null;
  protein?: number | null;
  weight?: number | null;
};

export type WeightPoint = { date: string; weight: number; rollingAvg: number };
