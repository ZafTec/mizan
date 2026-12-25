import { ViewTransition } from "react";
import type { LogMeal, DayDiary } from "@/data/log";
import EditLogEntry from "@/components/log/EditLogEntry";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import { rowMotion } from "@/components/motion/list";

function MealRow({
  entry,
  date,
  today,
}: {
  entry: LogMeal;
  date: string;
  today: string;
}) {
  return (
    <div className="grid min-h-[78px] grid-cols-[minmax(0,1fr)_auto_44px_44px] items-center gap-3 border-b border-border py-2.5 pr-0 pl-3 text-[14px] max-sm:gap-1 max-sm:pl-1">
      <div className="min-w-0">
        <p className="font-medium break-words">{entry.name}</p>
        <p className="text-muted-foreground text-xs mt-1">
          {entry.amountGrams != null
            ? `${Math.round(entry.amountGrams * 10) / 10} g`
            : `${entry.servings} ${entry.servings === 1 ? "serving" : "servings"}`}{" "}
          · {Math.round(entry.proteinGrams ?? 0)} g protein
        </p>
      </div>
      <p className="tabular-nums text-sm whitespace-nowrap">
        {Math.round(entry.calories ?? 0).toLocaleString()}{" "}
        <span className="text-muted-foreground text-xs">kcal</span>
      </p>
      <EditLogEntry
        id={entry.id}
        name={entry.name}
        amountGrams={entry.amountGrams}
        servings={entry.servings}
        mealType={entry.mealType}
        date={date}
        today={today}
      />
      <DeleteLogEntry id={entry.id} name={entry.name} />
    </div>
  );
}

/** The rows of one meal. A logged recipe folds its ingredient rows under the total the API sent for it. */
export function MealEntries({
  entries,
  groups,
  date,
  today,
}: {
  entries: LogMeal[];
  groups: DayDiary["groups"];
  date: string;
  today: string;
}) {
  const seen = new Set<string>();
  return entries.map((entry) => {
    if (!entry.groupId)
      return (
        <ViewTransition key={entry.id} {...rowMotion}>
          <MealRow entry={entry} date={date} today={today} />
        </ViewTransition>
      );
    if (seen.has(entry.groupId)) return null;
    seen.add(entry.groupId);
    const group = entries.filter((item) => item.groupId === entry.groupId);
    return (
      <ViewTransition key={entry.groupId} {...rowMotion}>
        <details className="border-b border-border">
          <summary className="flex cursor-pointer items-center justify-between gap-4 px-3 py-4 text-[14px]">
            <span className="min-w-0 break-words font-medium">
              {entry.groupName || "Recipe"}
              <span className="block text-xs font-normal text-muted-foreground mt-1">
                {group.length} ingredients · Show details
              </span>
            </span>
            <span
              className="tabular-nums text-sm whitespace-nowrap"
              data-testid="recipe-group-calories"
            >
              {Math.round(
                groups.find((g) => g.groupId === entry.groupId)?.totals
                  .calories ?? 0,
              )}{" "}
              <span className="text-xs text-muted-foreground">kcal</span>
            </span>
          </summary>
          <div className="pl-4">
            {group.map((item) => (
              <MealRow key={item.id} entry={item} date={date} today={today} />
            ))}
            <div className="flex justify-end py-2">
              <DeleteLogEntry
                kind="MealGroup"
                id={entry.groupId}
                name={entry.groupName || "This recipe"}
              />
            </div>
          </div>
        </details>
      </ViewTransition>
    );
  });
}
