"use server";

import { serverApi } from "@/lib/api.server";
import { logger } from "@/lib/logger";
import type { AdminBillingCatalog, BillingPlan } from "@/lib/billing";

const subscriptionLogger = logger.createModuleLogger("subscription-data");

/**
 * The plans on sale. Public, so it works signed out; an empty list means the
 * pricing surfaces fall back to the landing copy rather than showing nothing.
 */
export async function getBillingPlans(): Promise<BillingPlan[]> {
  try {
    return await serverApi<BillingPlan[]>("/api/Subscriptions/plans", {
      requireAuth: false,
    });
  } catch (error) {
    subscriptionLogger.warn("Failed to load billing plans", { error });
    return [];
  }
}

export async function getAdminBillingCatalog(): Promise<AdminBillingCatalog | null> {
  try {
    return await serverApi<AdminBillingCatalog>("/api/admin/billing");
  } catch (error) {
    subscriptionLogger.error("Failed to load the billing catalogue", { error });
    return null;
  }
}
