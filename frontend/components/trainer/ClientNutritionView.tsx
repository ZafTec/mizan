"use client";

import { useEffect, useState } from "react";
import DatePicker from "@/components/log/DatePicker";
import { RowsSkeleton } from "@/components/ui/skeletons";
import { EmptyState, ErrorNote } from "@/components/ui/states";
import { clientApi } from "@/lib/api.client";
import { dateInTimeZone } from "@/lib/log-date";
import { getErrorMessage } from "@/lib/toast";

interface FoodLogEntry {
  id: string;
  foodName: string;
  servingSize: number;
  servingUnit?: string;
  calories: number;
  protein: number;
  carbs: number;
  fat: number;
  loggedAt: string;
}

interface NutritionSummary {
  totalCalories: number;
  totalProtein: number;
  totalCarbs: number;
  totalFat: number;
}

interface ClientNutritionData {
  clientId: string;
  date: string;
  foodLogs: FoodLogEntry[];
  summary: NutritionSummary;
}

/** The day's macros as one bar, in the colours the rest of the app gives them. */
function MacroSplit({ summary }: { summary: NutritionSummary }) {
  const parts = [
    { name: "Protein", grams: summary.totalProtein, colour: "bg-protein" },
    { name: "Carbs", grams: summary.totalCarbs, colour: "bg-carbs" },
    { name: "Fat", grams: summary.totalFat, colour: "bg-fat" },
  ];
  return (
    <div>
      <div aria-hidden="true" className="flex h-3 gap-0.5">
        {parts.map((part) => (
          <span
            key={part.name}
            className={`h-full basis-0 rounded-[2px] ${part.colour}`}
            style={{ flexGrow: part.grams }}
          />
        ))}
      </div>
      <ul className="mt-3 flex flex-wrap gap-x-6 gap-y-1 text-sm">
        {parts.map((part) => (
          <li key={part.name} className="inline-flex items-center gap-2">
            <span
              aria-hidden="true"
              className={`size-2 rounded-full ${part.colour}`}
            />
            {part.name}
            <span className="tabular-nums font-semibold">
              {Math.round(part.grams)} g
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}

/** What a client ate on one day, as far as the client shares it. */
export function ClientNutritionView({ clientId }: { clientId: string }) {
  const today = dateInTimeZone(
    Intl.DateTimeFormat().resolvedOptions().timeZone,
  );
  const [date, setDate] = useState(today);
  const [day, setDay] = useState<{
    date: string;
    data?: ClientNutritionData | null;
    error?: string;
  } | null>(null);

  useEffect(() => {
    let current = true;
    clientApi<ClientNutritionData>(
      `/api/Trainers/clients/${clientId}/nutrition?date=${date}`,
    )
      .then((data) => current && setDay({ date, data }))
      .catch((error: unknown) => {
        if (!current) return;
        const status = (error as { status?: number } | null)?.status;
        if (status === 404) setDay({ date, data: null });
        else
          setDay({
            date,
            error:
              status === 401 || status === 403
                ? "This client does not share their nutrition with you."
                : getErrorMessage(error, "Could not load the day."),
          });
      });
    return () => {
      current = false;
    };
  }, [clientId, date]);

  const loading = day?.date !== date;
  const data = day?.data;

  return (
    <section aria-labelledby="client-nutrition">
      <header className="log-section-header flex-wrap">
        <h2 id="client-nutrition">Nutrition</h2>
        <DatePicker date={date} max={today} onChange={setDate} label="Day" />
      </header>
      {loading ? (
        <RowsSkeleton count={4} />
      ) : day?.error ? (
        <ErrorNote className="py-5">{day.error}</ErrorNote>
      ) : !data || data.foodLogs.length === 0 ? (
        <EmptyState>Nothing logged on this day.</EmptyState>
      ) : (
        <>
          <div className="py-5">
            <p className="text-sm text-muted-foreground">Calories</p>
            <p className="nutrition-value tabular-nums">
              {Math.round(data.summary.totalCalories).toLocaleString()}{" "}
              <span className="text-sm font-normal text-muted-foreground">
                kcal
              </span>
            </p>
            <MacroSplit summary={data.summary} />
          </div>
          <ul>
            {data.foodLogs.map((entry) => (
              <li key={entry.id} className="ledger-row">
                <div className="min-w-0 flex-1">
                  <p className="break-words">{entry.foodName}</p>
                  <p className="text-xs text-muted-foreground">
                    {entry.servingSize} {entry.servingUnit},{" "}
                    {new Date(entry.loggedAt).toLocaleTimeString([], {
                      hour: "numeric",
                      minute: "2-digit",
                    })}
                  </p>
                </div>
                <div className="tabular-nums text-right">
                  <p>{Math.round(entry.calories)} kcal</p>
                  <p className="text-xs text-muted-foreground">
                    {Math.round(entry.protein)} P · {Math.round(entry.carbs)} C
                    · {Math.round(entry.fat)} F
                  </p>
                </div>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  );
}
