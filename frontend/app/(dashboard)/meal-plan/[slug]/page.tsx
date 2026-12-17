import { notFound } from "next/navigation";
import { getUserServer } from "@/helper/session";
import { dateInTimeZone } from "@/lib/log-date";
import { getMealPlanServer } from "@/lib/api/mealPlans.server";
import PlanDetail from "@/components/planning/PlanDetail";
import DirectionalTransition from "@/components/motion/DirectionalTransition";
import { redirectToSlug } from "@/lib/slug";

export const dynamic = "force-dynamic";

export default async function MealPlanDetailPage({
  params,
  searchParams,
}: {
  params: Promise<{ slug: string }>;
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const [{ slug }, user] = await Promise.all([params, getUserServer()]);
  const plan = await getMealPlanServer(slug);
  if (!plan) notFound();
  // A reminder's link may still name the plan by id, with `?day=`; both carry over (#282).
  redirectToSlug(slug, plan, (s) => `/meal-plan/${s}`, await searchParams);
  const today = dateInTimeZone(user.timeZoneId || "UTC");
  return (
    <DirectionalTransition>
      <PlanDetail plan={plan} today={today} viewerId={user.id} />
    </DirectionalTransition>
  );
}
