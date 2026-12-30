import { redirect } from "next/navigation";

/** The live session moved to the app; an old link or bookmark still lands somewhere useful. */
export default function ActiveWorkoutPage() {
  redirect("/workouts");
}
