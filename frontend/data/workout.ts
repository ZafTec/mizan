export interface WorkoutSetSummary {
  setNumber: number;
  reps: number | null;
  weightKg: number | null;
  durationSeconds: number | null;
  distanceMeters: number | null;
  completed: boolean;
}

export interface WorkoutExerciseSummary {
  id: string;
  exerciseName: string;
  category: string;
  muscleGroup: string | null;
  /** How its sets are recorded: WeightReps, Reps, Time or Distance. */
  tracking?: string;
  sortOrder: number;
  sets: WorkoutSetSummary[];
}

export interface WorkoutSummary {
  id: string;
  name: string | null;
  workoutDate: string;
  durationMinutes: number | null;
  caloriesBurned: number | null;
  notes: string | null;
  createdAt: string;
  /** Ticked sets only, and their kilos times reps. */
  completedSets?: number;
  volumeKg?: number;
  exercises: WorkoutExerciseSummary[];
}
