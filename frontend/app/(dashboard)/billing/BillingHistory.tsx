"use client";

import { useState, useEffect } from "react";
import {
  type BillingTransaction,
  firstErrorMessage,
  formatMoney,
} from "@/lib/billing";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import { ListSkeleton } from "@/components/ui/skeletons";
import { EmptyState } from "@/components/ui/states";
import Loading from "@/components/Loading";
import { formatDate } from "./formatDate";

export function History() {
  const [transactions, setTransactions] = useState<BillingTransaction[] | null>(
    null,
  );
  const [opening, setOpening] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    clientApi<BillingTransaction[]>("/api/Subscriptions/transactions")
      .then((items) => !cancelled && setTransactions(items))
      .catch(() => !cancelled && setTransactions([]));
    return () => {
      cancelled = true;
    };
  }, []);

  async function download(id: string) {
    setOpening(id);
    try {
      const { url } = await clientApi<{ url: string }>(
        `/api/Subscriptions/transactions/${encodeURIComponent(id)}/invoice`,
      );
      window.open(url, "_blank", "noopener,noreferrer");
    } catch (error) {
      appToast.error(
        firstErrorMessage(error, "That invoice is not ready yet."),
      );
    } finally {
      setOpening(null);
    }
  }

  return (
    <section aria-labelledby="history-heading">
      <header className="log-section-header">
        <h2 id="history-heading">Payments</h2>
      </header>
      {transactions === null ? (
        <ListSkeleton header={false} count={2} />
      ) : transactions.length === 0 ? (
        <EmptyState>No payments yet.</EmptyState>
      ) : (
        <ul>
          {transactions.map((t) => (
            <li key={t.id} className="ledger-row">
              <div className="min-w-0 flex-1">
                <p className="text-[15px] font-medium">
                  {formatDate(t.billedAt) ?? "Pending"}
                </p>
                <p className="mt-0.5 text-[13px] text-muted-foreground">
                  {t.invoiceNumber
                    ? `Invoice ${t.invoiceNumber}`
                    : "No invoice"}
                  {t.status === "past_due" ? " · payment failed" : ""}
                </p>
              </div>
              <span className="tabular-nums shrink-0 text-right text-[15px] font-medium">
                {formatMoney(t.totalCents, t.currency)}
              </span>
              {t.invoiceNumber && (
                <button
                  type="button"
                  onClick={() => download(t.id)}
                  disabled={opening !== null}
                  aria-label={`Download invoice ${t.invoiceNumber}`}
                  className="btn-ghost btn-sm min-h-11 shrink-0"
                >
                  {opening === t.id ? <Loading size="sm" /> : "Download"}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
