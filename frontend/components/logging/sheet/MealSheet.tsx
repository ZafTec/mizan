"use client";

import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type FormEvent,
  type RefObject,
} from "react";
import * as Dialog from "@radix-ui/react-dialog";
import { useRouter } from "next/navigation";
import { clientApi } from "@/lib/api.client";
import { publishLogFeedback } from "@/lib/log-feedback";
import type { GamificationFeedback } from "@/types/gamification";
import { getErrorMessage } from "@/lib/toast";
import { dateInTimeZone, formatLogDate } from "@/lib/log-date";
import {
  MEAL_TYPES,
  defaultMealTypeForHour,
  formatMealType,
} from "@/lib/utils/mealType";
import { deleteAnalysisPhoto, type FoodAnalysis } from "@/lib/api/food-photo";
import {
  logFood,
  mealSuggestions,
  previewMeal,
  type MealLogSuggestion,
  type MealPreviewLine,
  type MealPreviewResult,
} from "@/lib/api/meals";
import { Select } from "@/components/ui/select";
import {
  recipeItem,
  type MealSelection,
  type PickerItem,
  type RecipeResult,
} from "../logging";
import {
  clearDraft,
  draftItemCount,
  readDraft,
  saveDraft,
  type ManualItem,
  type ProposedItem,
} from "../mealDraft";
import { drinkRef, type LoggedRef } from "../loggedToast";
import { drinkVolume, logDrink } from "@/lib/api/hydration";
import AddBox from "./AddBox";
import MacroBalance from "./MacroBalance";
import MealLedger from "./MealLedger";
import SheetTabs, { type ManualFood, type SheetTab } from "./SheetTabs";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";

/** How long typing pauses before the sheet asks the server what the meal comes to. */
const PREVIEW_DELAY_MS = 150;
/** How long the items rest before the sheet asks what is often paired with them. */
const SUGGEST_DELAY_MS = 300;

export type LoggedMeal = {
  date: string;
  mealType: string;
  refs: LoggedRef[];
};

function suggestionItem(suggestion: MealLogSuggestion): PickerItem {
  const food = suggestion.kind === "food";
  return {
    id: (food ? suggestion.foodId : suggestion.recipeId) ?? "",
    kind: food ? "food" : "recipe",
    name: suggestion.name,
    detail: food ? "Food" : "Recipe",
    servingSize:
      (food ? suggestion.grams : suggestion.servings) ?? (food ? 100 : 1),
    calories: suggestion.calories ?? null,
    protein: suggestion.proteinGrams ?? null,
    drink: suggestion.volumeMl != null,
  };
}

function headerLine(
  preview: MealPreviewResult | null,
  date: string,
  today: string,
) {
  const day = preview?.day;
  const label =
    date === today
      ? "Today"
      : formatLogDate(date, {
          weekday: "short",
          month: "short",
          day: "numeric",
        });
  if (!day) return `${label}`;
  const kcal = day.targets.calories
    ? `${Math.round(day.eaten.calories ?? 0).toLocaleString()} of ${Math.round(day.targets.calories).toLocaleString()} kcal`
    : `${Math.round(day.eaten.calories ?? 0).toLocaleString()} kcal`;
  const protein = day.targets.proteinGrams
    ? `${Math.round(day.eaten.proteinGrams ?? 0)} of ${Math.round(day.targets.proteinGrams)} g protein`
    : `${Math.round(day.eaten.proteinGrams ?? 0)} g protein`;
  return `${label}: ${kcal} · ${protein}`;
}

/**
 * The logging sheet's meal (#245 to #250): the header with what is left today, the meal as a ledger with the
 * foods often paired with it, one add box, the Quick, Recipes and Foods tabs, and the balance above Log meal.
 * The meal is kept as a draft while it is built, so closing the sheet loses nothing.
 */
export default function MealSheet({
  userId,
  titleRef,
  initialDate,
  initialMealType,
  initialRecipe,
  timeZone = "UTC",
  onLogged,
  onBusyChange,
  onExpand,
  standalone = false,
}: {
  userId: string;
  titleRef?: RefObject<HTMLHeadingElement | null>;
  initialDate?: string;
  initialMealType?: string;
  initialRecipe?: RecipeResult;
  timeZone?: string;
  onLogged: (meal: LoggedMeal) => void;
  onBusyChange: (busy: boolean) => void;
  /** The sheet wants its full height: the person started adding food. */
  onExpand?: () => void;
  /**
   * A page of its own, not inside a dialog (the Telegram Mini App, #308): the title is a heading, the page
   * scrolls, and Log meal stays at the bottom of the screen within the thumb's reach.
   */
  standalone?: boolean;
}) {
  const id = useId();
  const router = useRouter();
  const today = dateInTimeZone(timeZone);
  // A kept draft is resumed as it was; a recipe the sheet was opened with joins it.
  const [start] = useState(() => {
    const draft = readDraft(userId);
    const recipe: MealSelection[] = initialRecipe
      ? [
          {
            key: crypto.randomUUID(),
            item: recipeItem(initialRecipe),
            amount: "1",
          },
        ]
      : [];
    if (draft)
      return {
        ...draft,
        selected: [...draft.selected, ...recipe],
        resumed: true,
      };
    return {
      date: initialDate || today,
      mealType:
        initialMealType ||
        defaultMealTypeForHour(
          Number(
            new Intl.DateTimeFormat("en-GB", {
              timeZone,
              hour: "numeric",
              hourCycle: "h23",
            }).format(new Date()),
          ),
        ),
      selected: recipe,
      proposed: [] as ProposedItem[],
      manual: [] as ManualItem[],
      resumed: false,
    };
  });
  const [date, setDate] = useState(start.date);
  const [mealType, setMealType] = useState(start.mealType.toUpperCase());
  const [selected, setSelected] = useState<MealSelection[]>(start.selected);
  const [proposed, setProposed] = useState<ProposedItem[]>(start.proposed);
  const [manual, setManual] = useState<ManualItem[]>(start.manual);
  const [resumed, setResumed] = useState(start.resumed);
  const [changing, setChanging] = useState(false);
  const [query, setQuery] = useState("");
  const [tab, setTab] = useState<SheetTab>("quick");
  const [proposal, setProposal] = useState<{
    source: "text" | "photo";
    confidence: number;
    note?: string | null;
    imageUrl?: string | null;
    photoDeleted?: boolean;
  } | null>(null);
  const [added, setAdded] = useState("");
  const [saving, setSaving] = useState(false);
  const [assistantBusy, setAssistantBusy] = useState(false);
  const [error, setError] = useState("");
  const savingRef = useRef(false);
  const count = selected.length + proposed.length + manual.length;
  // Water is no part of a meal: it goes to the hydration log, so a sheet of only water logs drinks.
  const onlyWater =
    count > 0 && proposed.filter((entry) => !entry.per100g).length === count;
  const busy = saving || assistantBusy;

  // The meal is kept as it is built; an empty meal clears it.
  useEffect(() => {
    saveDraft(userId, { date, mealType, selected, proposed, manual });
  }, [userId, date, mealType, selected, proposed, manual]);

  useEffect(() => {
    onBusyChange(busy);
  }, [busy, onBusyChange]);

  // A resumed meal opens at full height: the person is already building it.
  useEffect(() => {
    if (start.selected.length + start.proposed.length + start.manual.length > 0)
      onExpand?.();
  }, [start, onExpand]);

  // What the meal and the day come to is the server's arithmetic, by the rules logging uses.
  const previewLines = useMemo<MealPreviewLine[]>(
    () => [
      ...selected.map((entry) =>
        entry.item.kind === "food"
          ? {
              key: entry.key,
              foodId: entry.item.id,
              grams: Number(entry.amount) || 0,
            }
          : {
              key: entry.key,
              recipeId: entry.item.id,
              servings: Number(entry.amount) || 0,
            },
      ),
      ...proposed.flatMap(({ key, per100g, grams }) =>
        per100g ? [{ key, per100g, grams: Number(grams) || 0 }] : [],
      ),
      ...manual.map((entry) => ({
        key: entry.key,
        calories: entry.calories,
        proteinGrams: entry.proteinGrams,
        carbsGrams: entry.carbsGrams,
        fatGrams: entry.fatGrams,
      })),
    ],
    [selected, proposed, manual],
  );
  const [preview, setPreview] = useState<MealPreviewResult | null>(null);
  const previewRequest = useRef(0);
  useEffect(() => {
    const request = ++previewRequest.current;
    const timer = setTimeout(() => {
      previewMeal(previewLines, date)
        .then((result) => {
          if (request === previewRequest.current) setPreview(result);
        })
        .catch(() => {
          // The preview is a convenience; logging still works without it.
        });
    }, PREVIEW_DELAY_MS);
    return () => clearTimeout(timer);
  }, [previewLines, date]);
  const current = preview;

  // The slot's usual items and what is paired with the meal, from the person's own log.
  const foodIds = selected
    .filter((s) => s.item.kind === "food")
    .map((s) => s.item.id);
  const recipeIds = selected
    .filter((s) => s.item.kind === "recipe")
    .map((s) => s.item.id);
  const inMeal = `${foodIds.join(",")}|${recipeIds.join(",")}`;
  const [suggested, setSuggested] = useState<{
    key: string;
    quick: MealLogSuggestion[];
    paired: MealLogSuggestion[];
  } | null>(null);
  const suggestKey = `${date}|${mealType}|${inMeal}`;
  useEffect(() => {
    let active = true;
    const [ids, recipes] = inMeal.split("|");
    const timer = setTimeout(() => {
      mealSuggestions({
        mealType,
        date,
        foodIds: ids ? ids.split(",") : [],
        recipeIds: recipes ? recipes.split(",") : [],
      })
        .then((result) => {
          if (active)
            setSuggested({
              key: suggestKey,
              quick: result.quick,
              paired: result.paired,
            });
        })
        .catch(() => {
          if (active) setSuggested({ key: suggestKey, quick: [], paired: [] });
        });
    }, SUGGEST_DELAY_MS);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [date, mealType, inMeal, suggestKey]);
  const quick = suggested?.quick ?? [];
  const paired =
    count > 0 && suggested?.key === suggestKey ? suggested.paired : [];

  function addItem(item: PickerItem, amount = item.servingSize) {
    setError("");
    setAdded(`Added ${item.name}`);
    onExpand?.();
    setSelected((list) => {
      const existing = list.find(
        (entry) => entry.item.id === item.id && entry.item.kind === item.kind,
      );
      if (existing)
        return list.map((entry) =>
          entry.key === existing.key
            ? { ...entry, amount: String(Number(entry.amount) + amount) }
            : entry,
        );
      return [
        ...list,
        { key: crypto.randomUUID(), item, amount: String(amount) },
      ];
    });
  }

  function addSuggestion(suggestion: MealLogSuggestion) {
    const item = suggestionItem(suggestion);
    if (item.id) addItem(item);
  }

  function addManual(food: ManualFood) {
    setError("");
    setAdded(`Added ${food.name}`);
    setManual((list) => [
      ...list,
      {
        ...food,
        key: crypto.randomUUID(),
        idempotencyKey: crypto.randomUUID(),
      },
    ]);
  }

  function addProposal(analysis: FoodAnalysis, source: "text" | "photo") {
    setError("");
    onExpand?.();
    setProposal({
      source,
      confidence: analysis.confidence,
      note: analysis.note,
      imageUrl: analysis.imageUrl,
    });
    // A food the API matched to one of the person's recipes is logged as that recipe, at the servings it proposed.
    const recipes = analysis.foods.filter(
      (food) => food.source === "recipe" && food.recipeId && food.servings,
    );
    const foods = analysis.foods
      .filter((food) => !recipes.includes(food))
      .filter(
        (food) => food.hydrationOnly || (food.per100g && food.portionGrams > 0),
      );
    // The recipe holds the nutrition of a drink made from it; its volume is a line of its own.
    const volumes = recipes.filter((food) => food.volumeMl);
    setSelected((list) => [
      ...list,
      ...recipes.map((food) => ({
        key: crypto.randomUUID(),
        item: recipeItem({ id: food.recipeId!, title: food.name }),
        amount: String(food.servings),
      })),
    ]);
    setProposed((list) => [
      ...list,
      ...foods.map((food) => ({
        key: crypto.randomUUID(),
        idempotencyKey: crypto.randomUUID(),
        name: food.name,
        // A volume nobody knows is left blank for the person to give.
        grams: String(
          Math.round((food.isDrink ? food.volumeMl : food.portionGrams) ?? 0) ||
            "",
        ),
        per100g: food.hydrationOnly ? null : food.per100g!,
        drink: food.isDrink,
      })),
      ...volumes.map((food) => ({
        key: crypto.randomUUID(),
        idempotencyKey: crypto.randomUUID(),
        name: food.name,
        grams: String(food.volumeMl),
        per100g: null,
        drink: true,
      })),
    ]);
    const total = recipes.length + foods.length;
    setAdded(
      `Added ${total} ${total === 1 ? "item" : "items"} from your ${source === "photo" ? "photo" : "description"}. Check the amounts.`,
    );
  }

  async function removePhoto(imageUrl: string) {
    setError("");
    try {
      await deleteAnalysisPhoto(imageUrl);
      setProposal((value) =>
        value ? { ...value, imageUrl: null, photoDeleted: true } : value,
      );
    } catch (failure) {
      setError(getErrorMessage(failure));
    }
  }

  function startOver() {
    setSelected([]);
    setProposed([]);
    setManual([]);
    setProposal(null);
    setResumed(false);
    setAdded("");
    clearDraft(userId);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (savingRef.current || count === 0) return;
    const unclear = [
      ...selected
        .filter((entry) => entry.item.drink)
        .map((entry) => ({ name: entry.item.name, amount: entry.amount })),
      ...proposed
        .filter((entry) => entry.drink)
        .map((entry) => ({ name: entry.name, amount: entry.grams })),
    ].find((entry) => drinkVolume(entry.amount) === null);
    if (unclear) {
      setError(`Give ${unclear.name} an amount from 1 to 5,000 ml.`);
      return;
    }
    const amounts = [
      ...selected.map((entry) => entry.amount),
      ...proposed.map((entry) => entry.grams),
    ];
    if (amounts.some((amount) => !(Number(amount) > 0))) {
      setError("Give each item an amount above zero.");
      return;
    }
    savingRef.current = true;
    setSaving(true);
    setError("");
    const refs: LoggedRef[] = [];
    try {
      // Each confirmed write leaves the meal at once, so a retry never logs it twice.
      for (const entry of selected) {
        const food = entry.item.kind === "food";
        const result = await logFood({
          ...(food
            ? {
                foodId: entry.item.id,
                amountGrams: Number(entry.amount),
                volumeMl: entry.item.drink ? drinkVolume(entry.amount) : null,
              }
            : { recipeId: entry.item.id, servings: Number(entry.amount) }),
          entryDate: date,
          mealType,
        });
        publishLogFeedback(result as GamificationFeedback);
        refs.push({
          id: result.id,
          groupId: result.groupId,
          name: entry.item.name,
          amountGrams: food ? Number(entry.amount) : null,
          servings: food ? undefined : Number(entry.amount),
          volumeMl: entry.item.drink ? drinkVolume(entry.amount) : null,
          mealType,
          date,
        });
        setSelected((list) => list.filter((item) => item.key !== entry.key));
      }
      for (const entry of proposed) {
        const volumeMl = entry.drink ? drinkVolume(entry.grams) : null;
        if (!entry.per100g) {
          const { drink } = await logDrink(
            { name: entry.name.trim(), volumeMl: volumeMl!, date },
            entry.idempotencyKey,
          );
          refs.push(drinkRef(drink));
          setProposed((list) => list.filter((item) => item.key !== entry.key));
          continue;
        }
        const result = await clientApi<
          { id: string; groupId?: string | null } & GamificationFeedback
        >("/api/Meals", {
          method: "POST",
          body: {
            name: entry.name.trim(),
            entryDate: date,
            mealType,
            servings: 1,
            amountGrams: Number(entry.grams),
            volumeMl,
            per100g: entry.per100g,
          },
          headers: { "Idempotency-Key": entry.idempotencyKey },
        });
        publishLogFeedback(result);
        refs.push({
          id: result.id,
          groupId: result.groupId,
          name: entry.name.trim(),
          amountGrams: Number(entry.grams),
          volumeMl,
          mealType,
          date,
        });
        setProposed((list) => list.filter((item) => item.key !== entry.key));
      }
      for (const entry of manual) {
        const { key, idempotencyKey, ...nutrition } = entry;
        const result = await clientApi<
          { id: string; groupId?: string | null } & GamificationFeedback
        >("/api/Meals", {
          method: "POST",
          body: { ...nutrition, entryDate: date, mealType, servings: 1 },
          headers: { "Idempotency-Key": idempotencyKey },
        });
        publishLogFeedback(result);
        refs.push({
          id: result.id,
          groupId: result.groupId,
          name: entry.name,
          servings: 1,
          mealType,
          date,
        });
        setManual((list) => list.filter((item) => item.key !== key));
      }
      clearDraft(userId);
      onLogged({ date, mealType, refs });
    } catch (cause) {
      setError(
        `${refs.length ? `${refs.length} ${refs.length === 1 ? "item was" : "items were"} saved. Only the rest will be tried again. ` : ""}${getErrorMessage(cause, "Could not save your meal. Try again.")}`,
      );
      if (refs.length) router.refresh();
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  }

  const proposalNote = proposal && (
    <p className="text-xs text-muted-foreground">
      Estimated from{" "}
      {proposal.source === "photo" ? "your photo" : "your description"} at{" "}
      {Math.round(proposal.confidence * 100)}% confidence. Check the amounts.
      {proposal.note && <span className="mt-1 block">{proposal.note}</span>}
      {proposal.photoDeleted ? (
        <span className="mt-1 block">Photo deleted.</span>
      ) : (
        proposal.imageUrl && (
          <span className="mt-1 block">
            The photo is kept for 30 days.{" "}
            <button
              type="button"
              className="underline underline-offset-2"
              disabled={busy}
              onClick={() => void removePhoto(proposal.imageUrl!)}
            >
              Delete it now
            </button>
          </span>
        )
      )}
    </p>
  );

  const Title = standalone ? "h2" : Dialog.Title;
  const Description = standalone ? "p" : Dialog.Description;

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <header className="shrink-0 border-b border-border pb-3">
        <div className="flex items-start justify-between gap-3">
          <div className="min-w-0">
            <Title
              ref={titleRef}
              tabIndex={-1}
              className="text-xl font-semibold tracking-tight outline-none"
            >
              Logging {formatMealType(mealType)}
            </Title>
            <Description
              className="mt-1 text-sm text-muted-foreground tabular-nums"
              data-testid="sheet-day"
            >
              {headerLine(preview, date, today)}
            </Description>
          </div>
          <button
            type="button"
            disabled={busy}
            aria-expanded={changing}
            aria-controls={`${id}-when`}
            onClick={() => setChanging((value) => !value)}
            className="min-h-11 shrink-0 text-sm font-medium text-teal underline-offset-4 hover:underline"
          >
            {changing ? "Done" : "Change"}
          </button>
        </div>
        {changing && (
          <fieldset
            id={`${id}-when`}
            disabled={busy}
            className="mt-3 grid grid-cols-2 gap-3"
          >
            <legend className="sr-only">The meal and its day</legend>
            <Field className="space-y-1.5" label="Meal">
              <Select
                id={`${id}-type`}
                value={mealType}
                onChange={setMealType}
                options={MEAL_TYPES.map((type) => ({
                  value: type,
                  label: formatMealType(type),
                }))}
              />
            </Field>
            <Field className="space-y-1.5" label="Day">
              <input
                id={`${id}-date`}
                type="date"
                required
                max={today}
                value={date}
                onChange={(event) =>
                  event.target.value && setDate(event.target.value)
                }
                className="input min-h-11 w-full min-w-0"
              />
            </Field>
          </fieldset>
        )}
      </header>

      <div
        className={
          standalone
            ? "space-y-5 py-4"
            : "min-h-0 flex-1 space-y-5 overflow-y-auto overscroll-contain py-4"
        }
      >
        {resumed &&
          draftItemCount({
            date,
            mealType,
            selected,
            proposed,
            manual,
            updatedAt: 0,
          }) > 0 && (
            <p
              className="flex flex-wrap items-center justify-between gap-x-3 text-sm text-muted-foreground"
              role="status"
            >
              <span>
                You are back on your {formatMealType(mealType).toLowerCase()}{" "}
                draft.
              </span>
              <button
                type="button"
                disabled={busy}
                onClick={startOver}
                className="btn-ghost-destructive min-h-11"
              >
                Start over
              </button>
            </p>
          )}
        <MealLedger
          selected={selected}
          proposed={proposed}
          manual={manual}
          preview={current}
          disabled={busy}
          proposalNote={proposalNote}
          paired={paired}
          onPair={addSuggestion}
          onSelectedChange={setSelected}
          onProposedChange={setProposed}
          onManualChange={setManual}
        />
        <AddBox
          value={query}
          onChange={setQuery}
          onPick={(item) => addItem(item)}
          onProposal={addProposal}
          onBusyChange={setAssistantBusy}
          onFocus={onExpand}
          disabled={saving}
        />
        {added && (
          <p role="status" className="sr-only">
            {added}
          </p>
        )}
        {!query.trim() && !assistantBusy && (
          <SheetTabs
            tab={tab}
            onTabChange={(next) => {
              setTab(next);
              onExpand?.();
            }}
            date={date}
            mealType={formatMealType(mealType)}
            quick={quick}
            quickLoaded={suggested !== null}
            disabled={busy}
            onAddSuggestion={addSuggestion}
            onAddItem={(item) => addItem(item)}
            onAddManual={addManual}
          />
        )}
      </div>

      <form
        onSubmit={submit}
        className={`shrink-0 space-y-3 border-t border-border bg-background pt-3 pb-[calc(1rem+env(safe-area-inset-bottom,0px))] sm:pb-6 ${standalone ? "sticky bottom-0 z-10" : ""}`}
      >
        {error && <ErrorNote>{error}</ErrorNote>}
        <MacroBalance preview={current} count={count} />
        <button
          type="submit"
          disabled={busy || count === 0}
          className="btn-primary min-h-11 w-full"
        >
          {saving ? "Saving…" : onlyWater ? "Log water" : "Log meal"}
        </button>
      </form>
    </div>
  );
}
