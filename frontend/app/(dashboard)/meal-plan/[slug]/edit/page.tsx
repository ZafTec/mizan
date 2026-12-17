import { notFound, redirect } from "next/navigation";
import { getUserServer } from "@/helper/session";
import { dateInTimeZone } from "@/lib/log-date";
import { foodNamesServer, getMealPlanServer } from "@/lib/api/mealPlans.server";
import PlanEditor from "@/components/planning/PlanEditor";
import { redirectToSlug, slugOf } from "@/lib/slug";

export const dynamic = "force-dynamic";

export default async function EditMealPlanPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const [{ slug }, user] = await Promise.all([params, getUserServer()]);
  const plan = await getMealPlanServer(slug);
  if (!plan) notFound();
  if (!plan.canEdit) redirect(`/meal-plan/${slugOf(plan)}`);
  redirectToSlug(slug, plan, (s) => `/meal-plan/${s}/edit`);
  const names = await foodNamesServer([
    ...plan.rules.allowedFoodIds,
    ...plan.rules.forbiddenFoodIds,
  ]);
  return (
    <PlanEditor
      plan={plan}
      today={dateInTimeZone(user.timeZoneId || "UTC")}
      foodNames={names}
    />
  );
}
