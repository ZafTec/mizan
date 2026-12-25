import type { components } from "../types/api.generated";

type Schemas = components["schemas"];
type Drink = Schemas["DrinkDto"];

/** The hydration log as the API keeps it (#88): drinks, the person's target and the keys already answered. */
export type HydrationState = {
  drinks: Drink[];
  targetMl: number;
  answered: Record<string, string>;
};

export const initialHydration = (
  today: string,
  empty = false,
): HydrationState => ({
  drinks: empty ? [] : [newDrink("Water", 500, today)],
  targetMl: 2000,
  answered: {},
});

export const newDrink = (
  name: string,
  volumeMl: number,
  date: string,
  diaryEntryId: string | null = null,
): Drink => ({
  id: crypto.randomUUID(),
  name,
  volumeMl,
  date,
  loggedAt: `${date}T09:00:00Z`,
  diaryEntryId,
});

function dayOf(
  state: HydrationState,
  date: string,
): Schemas["HydrationDayDto"] {
  const drinks = state.drinks.filter((drink) => drink.date === date);
  const totalMl = drinks.reduce((sum, drink) => sum + drink.volumeMl, 0);
  return {
    date,
    totalMl,
    targetMl: state.targetMl,
    remainingMl: Math.max(0, state.targetMl - totalMl),
    percent: Math.min(100, Math.floor((totalMl / state.targetMl) * 100)),
    drinks,
  };
}

/** A plate with food, a glass of water of unknown size and a can that names its volume. */
export const drinksAnalysis: Schemas["FoodAnalysisResult"] = {
  foods: [
    {
      name: "Chicken and rice",
      portionGrams: 350,
      calories: 520,
      protein: 40,
      carbs: 60,
      fat: 12,
      per100g: {
        calories: 148.57,
        proteinGrams: 11.43,
        carbsGrams: 17.14,
        fatGrams: 3.43,
      },
      source: "estimate",
      isDrink: false,
      hydrationOnly: false,
    },
    {
      name: "Water",
      portionGrams: 0,
      calories: 0,
      protein: 0,
      carbs: 0,
      fat: 0,
      source: "estimate",
      isDrink: true,
      volumeMl: null,
      hydrationOnly: true,
    },
    {
      name: "Cola can",
      portionGrams: 330,
      calories: 139,
      protein: 0,
      carbs: 35,
      fat: 0,
      per100g: {
        calories: 42.12,
        proteinGrams: 0,
        carbsGrams: 10.61,
        fatGrams: 0,
      },
      source: "estimate",
      isDrink: true,
      volumeMl: 330,
      hydrationOnly: false,
    },
  ],
  totalCalories: 659,
  confidence: 0.8,
  note: "How much water is in the glass?",
  imageUrl: null,
};

export async function handleHydration(
  request: Request,
  path: string,
  method: string,
  today: string,
  state: HydrationState,
  write: (body: Record<string, unknown>) => void,
  /** The meal row of a drink that is in both logs takes the drink's new volume. */
  resizeMeal: (id: string, volumeMl: number) => void,
  json: (value: unknown, status?: number) => Response,
): Promise<Response | null> {
  if (!path.startsWith("/api/Hydration")) return null;
  if (path === "/api/Hydration" && method === "GET")
    return json(
      dayOf(state, new URL(request.url).searchParams.get("date") ?? today),
    );

  if (path === "/api/Hydration/target" && method === "PUT") {
    const { targetMl } =
      (await request.json()) as Schemas["SetHydrationTargetRequest"];
    if (targetMl != null && (targetMl < 250 || targetMl > 10_000))
      return json({ error: "A target is 250 to 10000 ml" }, 400);
    write({ targetMl });
    state.targetMl = targetMl ?? 2000;
    return json(dayOf(state, today));
  }

  if (path === "/api/Hydration/drinks" && method === "POST") {
    const body = (await request.json()) as Schemas["LogDrinkCommand"];
    const key = request.headers.get("Idempotency-Key") ?? "";
    const volumeMl = body.volumeMl ?? 0;
    if (!(volumeMl >= 1 && volumeMl <= 5000))
      return json({ error: "A drink is 1 to 5000 ml" }, 400);
    write({ ...body, key });
    const before = state.drinks.find((d) => d.id === state.answered[key]);
    const drink =
      before ?? newDrink(body.name || "Water", volumeMl, body.date ?? today);
    if (!before) state.drinks.push(drink);
    if (key) state.answered[key] = drink.id;
    return json({ drink, day: dayOf(state, drink.date) });
  }

  const id = path.split("/").at(-1);
  const drink = state.drinks.find((item) => item.id === id);
  if (!path.startsWith("/api/Hydration/drinks/")) return null;
  if (!drink) return json({ error: "Not found" }, 404);
  if (method === "DELETE") {
    write({});
    state.drinks = state.drinks.filter((item) => item !== drink);
    return json(dayOf(state, drink.date));
  }
  if (method === "PUT") {
    const body = (await request.json()) as Schemas["UpdateDrinkRequest"];
    write(body);
    drink.volumeMl = body.volumeMl ?? drink.volumeMl;
    drink.name = body.name || drink.name;
    if (drink.diaryEntryId) resizeMeal(drink.diaryEntryId, drink.volumeMl);
    return json({ drink, day: dayOf(state, drink.date) });
  }
  return null;
}
