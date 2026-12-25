"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import { Calendar } from "@/components/ui/calendar";
import { Button } from "@/components/ui/button";
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from "@/components/ui/popover";
import { CalendarIcon, ChevronLeft, ChevronRight } from "lucide-react";
import { format } from "date-fns";
import { appToast } from "@/lib/toast";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";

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

interface ClientNutritionViewProps {
  clientId: string;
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

export function ClientNutritionView({ clientId }: ClientNutritionViewProps) {
  const [date, setDate] = useState<Date>(new Date());
  const [nutritionData, setNutritionData] =
    useState<ClientNutritionData | null>(null);
  const [loading, setLoading] = useState(true);

  async function fetchNutritionData(selectedDate: Date) {
    setLoading(true);
    try {
      const dateStr = format(selectedDate, "yyyy-MM-dd");
      const data = await clientApi<ClientNutritionData>(
        `/api/Trainers/clients/${clientId}/nutrition?date=${dateStr}`,
      );
      setNutritionData(data);
    } catch (error: unknown) {
      console.error("Failed to fetch nutrition data:", error);
      const status =
        error instanceof Error && "status" in error
          ? (error as { status: number }).status
          : undefined;
      if (status === 401 || status === 403) {
        appToast.error(
          "You don't have permission to view this client's nutrition data",
        );
      } else if (status === 404) {
        setNutritionData(null);
      } else {
        appToast.error(error, "Failed to load nutrition data");
      }
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- refetches when the client or day changes; state changes come from the request
    fetchNutritionData(date);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- fetchNutritionData is stable; we only want to refetch on id/date changes
  }, [clientId, date]);

  function handlePreviousDay() {
    const newDate = new Date(date);
    newDate.setDate(newDate.getDate() - 1);
    setDate(newDate);
  }

  function handleNextDay() {
    const newDate = new Date(date);
    newDate.setDate(newDate.getDate() + 1);
    setDate(newDate);
  }

  if (loading) {
    return (
      <div className="space-y-4" aria-busy>
        <span className="sr-only">Loading…</span>
        <Skeleton className="h-12 w-1/3" />
        <Skeleton className="h-64" />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <h2 className="text-2xl font-bold">Nutrition Data</h2>

        <div className="flex items-center space-x-2">
          <Button
            variant="outline"
            size="icon"
            aria-label="Previous day"
            onClick={handlePreviousDay}
          >
            <ChevronLeft className="h-4 w-4" />
          </Button>

          <Popover>
            <PopoverTrigger asChild>
              <Button variant="outline">
                <CalendarIcon className="mr-2 h-4 w-4" />
                {format(date, "PPP")}
              </Button>
            </PopoverTrigger>
            <PopoverContent className="w-auto p-0" align="end">
              <Calendar
                mode="single"
                selected={date}
                onSelect={(newDate) => newDate && setDate(newDate)}
              />
            </PopoverContent>
          </Popover>

          <Button
            variant="outline"
            size="icon"
            aria-label="Next day"
            onClick={handleNextDay}
            disabled={
              format(date, "yyyy-MM-dd") >= format(new Date(), "yyyy-MM-dd")
            }
          >
            <ChevronRight className="h-4 w-4" />
          </Button>
        </div>
      </div>

      {!nutritionData || nutritionData.foodLogs.length === 0 ? (
        <Card>
          <CardContent className="pt-6">
            <p className="text-center text-muted-foreground py-8">
              No nutrition data for this date
            </p>
          </CardContent>
        </Card>
      ) : (
        <>
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
            <Card>
              <CardHeader className="pb-2">
                <CardTitle className="text-sm font-medium text-muted-foreground">
                  Calories
                </CardTitle>
              </CardHeader>
              <CardContent>
                <p className="text-3xl font-bold">
                  {Math.round(nutritionData.summary.totalCalories)}
                </p>
                <p className="text-xs text-muted-foreground">kcal</p>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardTitle className="text-sm font-medium text-muted-foreground">
                  Protein
                </CardTitle>
              </CardHeader>
              <CardContent>
                <p className="text-3xl font-bold text-protein">
                  {Math.round(nutritionData.summary.totalProtein)}g
                </p>
                <p className="text-xs text-muted-foreground">
                  {Math.round(
                    ((nutritionData.summary.totalProtein * 4) /
                      nutritionData.summary.totalCalories) *
                      100,
                  )}
                  % of calories
                </p>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardTitle className="text-sm font-medium text-muted-foreground">
                  Carbs
                </CardTitle>
              </CardHeader>
              <CardContent>
                <p className="text-3xl font-bold text-carbs">
                  {Math.round(nutritionData.summary.totalCarbs)}g
                </p>
                <p className="text-xs text-muted-foreground">
                  {Math.round(
                    ((nutritionData.summary.totalCarbs * 4) /
                      nutritionData.summary.totalCalories) *
                      100,
                  )}
                  % of calories
                </p>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardTitle className="text-sm font-medium text-muted-foreground">
                  Fat
                </CardTitle>
              </CardHeader>
              <CardContent>
                <p className="text-3xl font-bold text-fat">
                  {Math.round(nutritionData.summary.totalFat)}g
                </p>
                <p className="text-xs text-muted-foreground">
                  {Math.round(
                    ((nutritionData.summary.totalFat * 9) /
                      nutritionData.summary.totalCalories) *
                      100,
                  )}
                  % of calories
                </p>
              </CardContent>
            </Card>
          </div>

          <Card>
            <CardHeader>
              <CardTitle>Macros by weight</CardTitle>
            </CardHeader>
            <CardContent>
              <MacroSplit summary={nutritionData.summary} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Food Log</CardTitle>
            </CardHeader>
            <CardContent>
              <div className="space-y-3">
                {nutritionData.foodLogs.map((entry) => (
                  <div
                    key={entry.id}
                    className="flex items-center justify-between p-3 bg-surface-inset rounded-lg"
                  >
                    <div>
                      <p className="font-medium">{entry.foodName}</p>
                      <p className="text-sm text-muted-foreground">
                        {entry.servingSize} {entry.servingUnit} •{" "}
                        {new Date(entry.loggedAt).toLocaleTimeString()}
                      </p>
                    </div>
                    <div className="text-right">
                      <p className="font-semibold">
                        {Math.round(entry.calories)} cal
                      </p>
                      <p className="text-xs text-muted-foreground">
                        P: {Math.round(entry.protein)}g • C:{" "}
                        {Math.round(entry.carbs)}g • F: {Math.round(entry.fat)}g
                      </p>
                    </div>
                  </div>
                ))}
              </div>
            </CardContent>
          </Card>
        </>
      )}
    </div>
  );
}
