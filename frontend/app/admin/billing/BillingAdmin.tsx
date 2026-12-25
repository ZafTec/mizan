"use client";

import { useRouter } from "next/navigation";
import { useTransition, useState } from "react";
import {
  type AdminBillingCatalog,
  type AdminBillingPlan,
  type AdminBillingDiscount,
  firstErrorMessage,
  formatMoney,
  describeDeal,
} from "@/lib/billing";
import { appToast } from "@/lib/toast";
import { Pill } from "@/components/ui/data-table";
import { clientApi } from "@/lib/api.client";
import { EmptyState } from "@/components/ui/states";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { Modal } from "@/components/ui/dialog";
import { CreatePlan, FormActions, Reprice, EditPlan } from "./PlanForms";
import { CreateDiscount } from "./DiscountForm";

/**
 * The Pro catalogue - docs/ARCHITECTURE.md#billing. Plans are Paddle prices on
 * the Mizan Pro product; a price never changes in place, so "Change price"
 * archives the old one (its subscribers keep it) and puts a new one on sale.
 * Deals are Paddle discounts: without a code, checkout applies them and the
 * pricing page advertises them.
 */
export default function BillingAdmin({
  catalog,
}: {
  catalog: AdminBillingCatalog;
}) {
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const [archivePlan, setArchivePlan] = useState<AdminBillingPlan | null>(null);
  const [archiveDiscount, setArchiveDiscount] =
    useState<AdminBillingDiscount | null>(null);
  const [repricing, setRepricing] = useState<AdminBillingPlan | null>(null);
  const [editing, setEditing] = useState<AdminBillingPlan | null>(null);

  const activePlans = catalog.plans.filter((p) => p.isActive);
  const planName = (id: string) =>
    catalog.plans.find((p) => p.id === id)?.name ?? "Archived plan";

  function mutate(
    work: () => Promise<unknown>,
    success: string,
    done?: () => void,
  ) {
    startTransition(async () => {
      try {
        await work();
        appToast.success(success);
        done?.();
        router.refresh();
      } catch (error) {
        appToast.error(
          firstErrorMessage(error, "Paddle did not accept the change"),
        );
      }
    });
  }

  /** For a confirmation dialog: it shows the failure and stays open. */
  async function act(work: () => Promise<unknown>, success: string) {
    try {
      await work();
    } catch (error) {
      throw new Error(
        firstErrorMessage(error, "Paddle did not accept the change"),
      );
    }
    appToast.success(success);
    router.refresh();
  }

  return (
    <div className="space-y-10">
      <div className="flex flex-wrap items-center gap-3 text-sm">
        <Pill tone={catalog.environment === "production" ? "good" : "warn"}>
          Paddle {catalog.environment}
        </Pill>
        {!catalog.configured && (
          <span className="text-destructive">
            No Paddle API key is set on the server; changes will fail.
          </span>
        )}
      </div>

      <section className="space-y-4" aria-labelledby="plans-heading">
        <div className="log-section-header flex-wrap">
          <h2 id="plans-heading" className="text-[20px] font-semibold">
            Plans
          </h2>
          <button
            type="button"
            className="btn-secondary btn-sm"
            disabled={pending}
            onClick={() =>
              mutate(async () => {
                const { imported } = await clientApi<{ imported: number }>(
                  "/api/admin/billing/plans/import",
                  { method: "POST" },
                );
                if (imported === 0)
                  throw new Error(
                    "Every Pro price in Paddle is already listed.",
                  );
              }, "Imported the Pro prices from Paddle")
            }
          >
            Import from Paddle
          </button>
        </div>

        {catalog.plans.length === 0 ? (
          <p className="text-sm text-muted-foreground">
            Nothing is on sale. Create a plan below, or import the prices
            already in Paddle.
          </p>
        ) : (
          <div className="-mx-6 overflow-x-auto">
            <table className="w-full min-w-[640px] text-sm">
              <thead className="text-left text-[13px] text-muted-foreground">
                <tr>
                  <th className="px-6 py-2 font-medium">Plan</th>
                  <th className="px-3 py-2 font-medium">Price</th>
                  <th className="px-3 py-2 font-medium">Trial</th>
                  <th className="px-3 py-2 font-medium">Subscribers</th>
                  <th className="px-3 py-2 font-medium">Status</th>
                  <th className="px-6 py-2 text-right font-medium">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {catalog.plans.map((plan) => (
                  <tr key={plan.id}>
                    <td className="px-6 py-3">
                      <p className="font-medium text-foreground">{plan.name}</p>
                      <p className="font-mono text-[11px] text-muted-foreground">
                        {plan.paddlePriceId}
                      </p>
                    </td>
                    <td className="tabular-nums px-3 py-3">
                      {formatMoney(plan.amountCents, plan.currency)}
                      {plan.interval === "year" ? "/yr" : "/mo"}
                    </td>
                    <td className="px-3 py-3">
                      {plan.trialDays ? `${plan.trialDays} days` : "—"}
                    </td>
                    <td className="tabular-nums px-3 py-3">
                      {plan.subscribers}
                    </td>
                    <td className="px-3 py-3">
                      {plan.isActive ? (
                        <Pill tone="good">On sale</Pill>
                      ) : (
                        <Pill>Archived</Pill>
                      )}
                    </td>
                    <td className="px-6 py-3 text-right">
                      {plan.isActive && (
                        <div className="flex justify-end gap-1">
                          <button
                            type="button"
                            className="btn-ghost btn-sm"
                            onClick={() => setEditing(plan)}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="btn-ghost btn-sm"
                            onClick={() => setRepricing(plan)}
                          >
                            Change price
                          </button>
                          <button
                            type="button"
                            className="btn-ghost btn-sm"
                            onClick={() => setArchivePlan(plan)}
                          >
                            Archive
                          </button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <CreatePlan
        pending={pending}
        onCreate={(body) =>
          mutate(
            () =>
              clientApi("/api/admin/billing/plans", { method: "POST", body }),
            `Created ${body.name} in Paddle`,
          )
        }
      />

      <section className="space-y-4" aria-labelledby="discounts-heading">
        <h2
          id="discounts-heading"
          className="log-section-header text-[20px] font-semibold"
        >
          Discounts and deals
        </h2>
        {catalog.discounts.length === 0 ? (
          <EmptyState>No discounts yet.</EmptyState>
        ) : (
          <ul className="divide-y divide-border">
            {catalog.discounts.map((d) => (
              <li
                key={d.id}
                className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm"
              >
                <div className="min-w-0 space-y-0.5">
                  <p className="font-medium text-foreground">
                    {d.label}{" "}
                    {d.code ? (
                      <Pill tone="info">Code {d.code}</Pill>
                    ) : (
                      <Pill tone="good">Automatic</Pill>
                    )}{" "}
                    {!d.isActive && <Pill>Archived</Pill>}
                  </p>
                  <p className="text-xs text-muted-foreground">
                    {describeDeal(d)}
                    {" · "}
                    {d.planIds.length === 0
                      ? "every plan"
                      : d.planIds.map(planName).join(", ")}
                    {d.expiresAt
                      ? ` · until ${new Date(d.expiresAt).toLocaleDateString()}`
                      : ""}
                  </p>
                </div>
                {d.isActive && (
                  <button
                    type="button"
                    className="btn-ghost btn-sm"
                    onClick={() => setArchiveDiscount(d)}
                  >
                    Archive
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>

      <CreateDiscount
        plans={activePlans}
        pending={pending}
        onCreate={(body) =>
          mutate(
            () =>
              clientApi("/api/admin/billing/discounts", {
                method: "POST",
                body,
              }),
            `Created ${body.label} in Paddle`,
          )
        }
      />

      <ConfirmDialog
        open={archivePlan !== null}
        onClose={() => setArchivePlan(null)}
        onConfirm={() =>
          archivePlan &&
          act(
            () =>
              clientApi(`/api/admin/billing/plans/${archivePlan.id}/archive`, {
                method: "POST",
              }),
            `${archivePlan.name} is off sale`,
          )
        }
        title={`Take ${archivePlan?.name ?? "this plan"} off sale?`}
        description={`New customers can no longer choose it. The ${archivePlan?.subscribers ?? 0} subscriber(s) on it keep renewing at their price.`}
        confirmLabel="Archive plan"
        pendingLabel="Archiving…"
      />

      <ConfirmDialog
        open={archiveDiscount !== null}
        onClose={() => setArchiveDiscount(null)}
        onConfirm={() =>
          archiveDiscount &&
          act(
            () =>
              clientApi(
                `/api/admin/billing/discounts/${archiveDiscount.id}/archive`,
                { method: "POST" },
              ),
            `${archiveDiscount.label} is archived`,
          )
        }
        title={`Archive ${archiveDiscount?.label ?? "this discount"}?`}
        description="Checkout stops applying it. Subscriptions that already have it keep it for the periods they were promised."
        confirmLabel="Archive discount"
        pendingLabel="Archiving…"
      />

      <Modal
        open={repricing !== null}
        onClose={() => setRepricing(null)}
        title={repricing ? `New price for ${repricing.name}` : ""}
        footer={
          <FormActions
            form="reprice-plan"
            pending={pending}
            submit="Change price"
            onCancel={() => setRepricing(null)}
          />
        }
      >
        {repricing && (
          <Reprice
            plan={repricing}
            onSave={(amountCents, trialDays) =>
              mutate(
                () =>
                  clientApi(`/api/admin/billing/plans/${repricing.id}/price`, {
                    method: "POST",
                    body: { id: repricing.id, amountCents, trialDays },
                  }),
                `${repricing.name} now costs ${formatMoney(amountCents)}`,
                () => setRepricing(null),
              )
            }
          />
        )}
      </Modal>

      <Modal
        open={editing !== null}
        onClose={() => setEditing(null)}
        title={editing ? `Edit ${editing.name}` : ""}
        footer={
          <FormActions
            form="edit-plan"
            pending={pending}
            submit="Save"
            onCancel={() => setEditing(null)}
          />
        }
      >
        {editing && (
          <EditPlan
            plan={editing}
            onSave={(body) =>
              mutate(
                () =>
                  clientApi(`/api/admin/billing/plans/${editing.id}`, {
                    method: "PUT",
                    body: { id: editing.id, ...body },
                  }),
                "Plan updated",
                () => setEditing(null),
              )
            }
          />
        )}
      </Modal>
    </div>
  );
}
