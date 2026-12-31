import type { BodyMeasurement } from "../data/bodyMeasurement";
import type { Ingredient } from "../data/ingredient";
import type { MealEntry } from "../data/meal";
import type { WorkoutSummary } from "../data/workout";
import type { components } from "../types/api.generated";
import {
  CLIENT_ID,
  handlePlanning,
  initialPlanning,
  type PlanningOptions,
  type PlanningState,
} from "./fixture-planning";
import {
  handlePrices,
  initialPrices,
  type PricesOptions,
  type PricesState,
} from "./fixture-prices";
import {
  drinksAnalysis,
  handleHydration,
  initialHydration,
  newDrink,
  type HydrationState,
} from "./fixture-hydration";
import { handleTelegram } from "./fixture-tg";
import { handleAdminSettings } from "./fixture-admin-settings";
import {
  handleUsers,
  initialTelegram,
  type TelegramOptions,
  type TelegramState,
} from "./fixture-users";
import { handleAdminOps, isAdminOps } from "./fixture-admin-ops";
import { handleAdminFlags } from "./fixture-admin-flags";
import { handleAdminNotifications } from "./fixture-admin-notifications";
import {
  handleAiPlanning,
  initialAiPlanning,
  type AiPlanningOptions,
  type AiPlanningState,
} from "./fixture-ai-planning";

const port = Number(process.env.PLAYWRIGHT_API_PORT ?? 5100);
const webOrigin = process.env.PLAYWRIGHT_BASE_URL ?? "http://localhost:3100";
const today = new Date().toISOString().slice(0, 10);
const dateAgo = (days: number) => {
  const date = new Date(`${today}T12:00:00Z`);
  date.setUTCDate(date.getUTCDate() - days);
  return date.toISOString().slice(0, 10);
};
const food: Ingredient = {
  id: "11111111-1111-4111-8111-111111111111",
  slug: "11111111-1111-4111-8111-111111111111",
  name: "Greek yogurt",
  servingSize: 100,
  servingUnit: "g",
  caloriesPer100g: 97,
  proteinPer100g: 9,
  carbsPer100g: 4,
  fatPer100g: 5,
  fiberPer100g: 0,
  proteinCalorieRatio: 37.1,
  isVerified: true,
};
const oats: Ingredient = {
  ...food,
  id: "22222222-2222-4222-8222-222222222222",
  slug: "22222222-2222-4222-8222-222222222222",
  name: "Rolled oats",
  caloriesPer100g: 389,
  proteinPer100g: 17,
  carbsPer100g: 66,
  fatPer100g: 7,
  fiberPer100g: 11,
};
const foods = [food, oats];
/** A food with every value set. No list shows it. */
const soyMilk: Ingredient = {
  ...food,
  id: "33333333-3333-4333-8333-333333333334",
  slug: "soy-milk",
  name: "Soy milk",
  brand: "Alem",
  barcode: "6291000000017",
  servingSize: 200,
  servingUnit: "ml",
  caloriesPer100g: 42.5,
  proteinPer100g: 3.25,
  carbsPer100g: 1.75,
  fatPer100g: 1.8,
  fiberPer100g: 0,
  sugarPer100g: 0.75,
  sodiumPer100g: 38,
};
const coach = {
  relationshipId: "f4300000-0000-4000-8000-000000000004",
  trainerId: "f4300000-0000-4000-8000-000000000005",
  trainerSlug: "hana",
  trainerName: "Hana",
  trainerEmail: null,
  trainerImage: null,
  status: "active",
  canViewNutrition: true,
  canViewWorkouts: true,
  canViewMeasurements: false,
  canMessage: true,
  canPlanMeals: false,
  startedAt: "2026-01-05T09:00:00Z",
  endedAt: null,
};
const user = {
  id: "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
  email: "alex@example.test",
  name: "Alex Morgan",
  role: "user",
  emailVerified: true,
  themePreference: "light",
  compactMode: false,
  reduceAnimations: false,
  hasPassword: true,
  timeZoneId: "UTC",
  image: null,
};
const householdId = "55555555-5555-4555-8555-555555555555";
const scopeGroups = [
  {
    group: "nutrition",
    title: "Food and nutrition",
    description:
      "Food diary, foods, recipes, prices, goals and check-ins. Photo and text estimates use your AI allowance.",
    hasWrite: true,
    readScope: "nutrition:read",
    writeScope: "nutrition:write",
  },
  {
    group: "training",
    title: "Training",
    description: "Workouts, drafts, workout templates and exercises.",
    hasWrite: true,
    readScope: "training:read",
    writeScope: "training:write",
  },
  {
    group: "body",
    title: "Body measurements",
    description: "Weight and other measurements.",
    hasWrite: true,
    readScope: "body:read",
    writeScope: "body:write",
  },
  {
    group: "planning",
    title: "Plans, lists and households",
    description: "Meal plans, shopping lists, reminders and your households.",
    hasWrite: true,
    readScope: "planning:read",
    writeScope: "planning:write",
  },
  {
    group: "social",
    title: "Social and notifications",
    description:
      "Your profile page, feed, follows, comments and notifications.",
    hasWrite: true,
    readScope: "social:read",
    writeScope: "social:write",
  },
  {
    group: "coaching",
    title: "Coaching",
    description:
      "Your trainer, requests and coach chat; for coaches, their clients. Client data still follows what each client shared.",
    hasWrite: true,
    readScope: "coaching:read",
    writeScope: "coaching:write",
  },
];
type FixtureConnection = {
  id: string;
  clientName: string;
  source: string;
  verifiedHost: string | null;
  logoUri: null;
  isFirstParty: boolean;
  scopes: string[];
  householdMode: string;
  households: { id: string; name: string }[];
  createdAt: string;
  lastUsedAt: string | null;
  calls30Days: number;
  failed30Days: number;
};
const consentRequest = {
  clientName: "Claude",
  source: "dynamic",
  verifiedHost: null,
  logoUri: null,
  clientUri: null,
  redirectHost: "localhost",
  audience: "mcp",
  requestedScopes: [],
  scopeGroups,
  isFirstParty: false,
  expiresAt: `${today}T23:59:00Z`,
  households: [{ id: householdId, name: "Home" }],
  existingGrant: null,
};
type FixtureHousehold = {
  otherMembers: number;
  lists: number;
  plans: number;
  version: number;
  staleOnce: boolean;
};
// What an admin has on sale: $2.99 monthly, $24 yearly with a first-year deal.
const plans = [
  {
    id: "66666666-6666-4666-8666-666666666661",
    name: "Pro Monthly",
    description: null,
    interval: "month",
    amountCents: 299,
    currency: "USD",
    trialDays: null,
    paddlePriceId: "pri_fixture_monthly",
    deal: null,
  },
  {
    id: "66666666-6666-4666-8666-666666666662",
    name: "Pro Yearly",
    description: null,
    interval: "year",
    amountCents: 2400,
    currency: "USD",
    trialDays: 7,
    paddlePriceId: "pri_fixture_yearly",
    deal: {
      paddleDiscountId: "dsc_fixture",
      label: "Launch offer",
      type: "percentage",
      amount: 25,
      recurring: false,
      maximumRecurringIntervals: null,
      expiresAt: null,
      discountedAmountCents: 1800,
    },
  },
];
function householdPreview(household: FixtureHousehold) {
  return {
    householdId,
    householdName: "Home",
    otherMemberCount: household.otherMembers,
    shoppingListCount: household.lists,
    shoppingListItemCount: household.lists * 3,
    mealPlanCount: household.plans,
    mealPlanRecipeCount: household.plans * 5,
    pendingInvitationCount: 0,
    version: `v${household.version}`,
  };
}
/** A diary row as GET /api/Meals sends it (FoodDiaryEntryDto); a logged recipe's rows share a group. */
type DiaryRow = MealEntry;
type DiaryTotals = components["schemas"]["DailyTotalsDto"];
type MealPreviewLine = components["schemas"]["MealPreviewLine"];
type MealPreviewResult = components["schemas"]["MealPreviewResult"];
type FixtureState = {
  userId: string;
  meals: DiaryRow[];
  measurements: BodyMeasurement[];
  workouts: WorkoutSummary[];
  recipes: Record<string, unknown>[];
  empty: boolean;
  notifications: FixtureNotification[];
  notificationPreferences: FixtureNotificationPreferences;
  reminders: FixtureReminder[];
  failures: string[];
  writeFailures: Record<string, number>;
  unhandled: string[];
  household: FixtureHousehold | null;
  writes: { path: string; body: Record<string, unknown>; key?: string }[];
  /** The query string of each recipe search, so a story can see what the page asked for. */
  recipeSearches: string[];
  connections: FixtureConnection[];
  role: string;
  pro: boolean;
  /** Estimates a Free account has used today; the API allows three (AiQuotaService). */
  estimatesUsed: number;
  impersonating: boolean;
  threads: FixtureThread[];
  exercises: FixtureExercise[];
  planning: PlanningState;
  prices: PricesState;
  aiPlanning: AiPlanningState;
  telegram: TelegramState;
  goal: typeof goal | null;
  checkIns: components["schemas"]["GoalProgressEntryDto"][];
  /** Analysis photos the person deleted before their 30 days were up. */
  deletedPhotos: string[];
  hydration: HydrationState;
  /** The next photo holds a plate, a glass of water and a can (#88), not the usual plate. */
  photoWithDrinks: boolean;
  /** The person has a coach, Hana, who wrote to them. */
  coached: boolean;
};
type FixtureNotification = components["schemas"]["NotificationDto"];
type FixtureReminder = components["schemas"]["ReminderDto"];

/** A reminder as the API would answer for a request, with the API's wording fixed for the fixture. */
function fixtureReminder(
  body: components["schemas"]["CreateReminderRequest"],
): FixtureReminder {
  const schedule = body.schedule;
  const summary =
    body.kind === "pre_cook"
      ? `Once, before the prep at ${body.prepTime ?? "18:00"}`
      : schedule?.repeat === "days" && schedule.days?.length === 5
        ? `Weekdays at ${schedule.time}`
        : schedule?.repeat === "every"
          ? "Every 2 hours"
          : schedule?.repeat === "monthly"
            ? `First Sunday of the month at ${schedule.time}`
            : `Every day at ${schedule?.time ?? "07:00"}`;
  const titles: Record<string, string> = {
    workout: "Time for your workout",
    measurement: "Time to take your measurements",
    meal_log: "Log your meal",
    pre_cook: "Time to start the prep",
  };
  return {
    id: crypto.randomUUID(),
    kind: body.kind,
    kindLabel: body.kind,
    title: body.title || titles[body.kind] || "Reminder",
    repeat: schedule?.repeat ?? "once",
    time: schedule?.time ?? null,
    days: schedule?.days ?? [],
    summary,
    channels: ["inApp", "telegram", "push", "email"],
    enabled: true,
    active: true,
    nextRunAt: "2026-11-02T04:00:00Z",
    nextRunText: "Mon 2 Nov at 07:00",
    workoutTemplateId: body.workoutTemplateId ?? null,
    mealPlanId: body.mealPlanId ?? null,
    prepSessionId: body.prepSessionId ?? null,
    dayOfMonth: schedule?.dayOfMonth ?? null,
    week: schedule?.week ?? null,
    actionLabel: "Open Mizan",
    actionPath: "/today",
    createdAt: new Date().toISOString(),
  };
}
type FixtureNotificationPreferences =
  components["schemas"]["NotificationPreferencesDto"];

/** The kinds GET /api/Notifications/preferences lists, with the API's defaults: news and offers off. */
function initialNotificationPreferences(
  telegram?: Pick<TelegramState, "linked" | "notifyByTelegram">,
): FixtureNotificationPreferences {
  const kinds: [string, string, string][] = [
    [
      "achievements",
      "Achievements and streaks",
      "Badges you earn, streak milestones and goal targets you reach.",
    ],
    [
      "reminders",
      "Reminders",
      "Reminders you set, and the evening reminder before your eating window closes.",
    ],
    [
      "planning",
      "Meal plans",
      "Plans drafted for you, and answers to plans you sent.",
    ],
    [
      "marketing",
      "News and offers",
      "Product news and offers from Mizan. Off until you turn it on.",
    ],
  ];
  return {
    kinds: kinds.map(([kind, label, description]) => {
      const on = kind !== "marketing";
      return {
        kind,
        label,
        description,
        inApp: on,
        telegram: on,
        push: on,
        email: false,
      };
    }),
    quietHoursStart: null,
    quietHoursEnd: null,
    timeZoneId: "Africa/Addis_Ababa",
    telegramLinked: Boolean(telegram?.linked),
    telegramEnabled: Boolean(telegram?.notifyByTelegram),
  };
}
type FixtureThread = {
  /** The name the queue will write after the first answer. */
  shortName?: string;
  id: string;
  slug: string;
  title: string;
  updatedAt: string;
  messages: {
    id: string;
    fromUser: boolean;
    content: string;
    createdAt: string;
    imageUrl?: string | null;
  }[];
};
type FixtureExercise = {
  id: string;
  name: string;
  category: string;
  muscleGroup?: string | null;
  equipment?: string | null;
  description?: string | null;
  videoUrl?: string | null;
  imageUrl?: string | null;
  modelUrl?: string | null;
  isCustom: boolean;
  isApproved: boolean;
};
// A one-pixel PNG, so a "stored" picture really renders.
const pixel = `data:image/svg+xml;utf8,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="240" height="160"><rect width="240" height="160" fill="#c9d6cf"/><circle cx="120" cy="80" r="50" fill="#e8dcc4"/></svg>')}`;
const analysis = {
  foods: [
    {
      name: "Scrambled eggs",
      portionGrams: 120,
      calories: 180,
      protein: 12,
      carbs: 2,
      fat: 14,
      per100g: {
        calories: 150,
        proteinGrams: 10,
        carbsGrams: 1.67,
        fatGrams: 11.67,
      },
    },
    {
      name: "Toast with butter",
      portionGrams: 60,
      calories: 190,
      protein: 4,
      carbs: 22,
      fat: 9,
      per100g: {
        calories: 316.67,
        proteinGrams: 6.67,
        carbsGrams: 36.67,
        fatGrams: 15,
      },
    },
  ],
  totalCalories: 370,
  confidence: 0.7,
  note: "Assumed two eggs and one slice.",
};
// A photo estimate as POST /api/Nutrition/ai/analyze-image answers it: one food the API matched to the
// person's recipe (logged as that recipe), one estimate, and the stored photo's address.
const plateUrl = "https://files.fixture.test/meals/plate.jpg";
const photoAnalysis: components["schemas"]["FoodAnalysisResult"] = {
  foods: [
    {
      name: "Yogurt and oats",
      recipeId: "33333333-3333-4333-8333-333333333333",
      servings: 1.5,
      source: "recipe",
      portionGrams: 375,
      calories: 584,
      protein: 40,
      carbs: 62,
      fat: 20,
      isDrink: false,
      hydrationOnly: false,
    },
    {
      ...analysis.foods[1],
      source: "estimate",
      isDrink: false,
      hydrationOnly: false,
    },
  ],
  totalCalories: 774,
  confidence: 0.8,
  note: null,
  imageUrl: plateUrl,
};
// GET /api/Trainers/available: the other people with the trainer role, without their email.
const trainers: components["schemas"]["TrainerPublicDto"][] = [
  {
    id: "7a000000-0000-4000-8000-000000000001",
    name: "Sam Rivera",
    image: null,
    bio: null,
    specialties: "Strength",
    clientCount: 3,
  },
  {
    id: "7a000000-0000-4000-8000-000000000002",
    name: null,
    image: null,
    bio: null,
    specialties: null,
    clientCount: 0,
  },
];
// GET /api/Trainers/clients/{id}/nutrition: the day a client shares with their coach.
const coachedDay = (
  date: string,
): components["schemas"]["ClientNutritionDto"] => ({
  clientId: CLIENT_ID,
  date,
  foodLogs: [
    {
      id: "7b000000-0000-4000-8000-000000000003",
      foodName: "Shiro with injera",
      servingSize: 1,
      servingUnit: "serving",
      calories: 612,
      protein: 24,
      carbs: 92,
      fat: 16,
      loggedAt: `${date}T10:15:00Z`,
    },
    {
      id: "7b000000-0000-4000-8000-000000000004",
      foodName: "Greek yogurt",
      servingSize: 200,
      servingUnit: "g",
      calories: 194,
      protein: 18,
      carbs: 8,
      fat: 10,
      loggedAt: `${date}T05:40:00Z`,
    },
  ],
  summary: {
    totalCalories: 806,
    totalProtein: 42,
    totalCarbs: 100,
    totalFat: 26,
  },
});
const states = new Map<string, FixtureState>();
/** A recipe copied from a video (#355 to #357): sources, parts, kitchen measures and one line to taste. */
const copiedLine = (
  id: string | null,
  foodName: string,
  grams: number | null,
  calories: number | null,
  proteinGrams: number | null,
  ingredientText: string,
  shown: {
    name?: string;
    detail?: string;
    section?: string;
    note?: string;
  } = {},
) => ({
  foodId: id,
  foodName,
  ingredientText,
  amount: grams,
  unit: grams === null ? "" : "g",
  grams,
  calories,
  proteinGrams,
  name: shown.name ?? foodName,
  detail: shown.detail ?? null,
  section: shown.section ?? null,
  note: shown.note ?? null,
});
/** What the API answers for the sources it was sent: the site worked out from the address. */
const sourcesOf = (sent: unknown) =>
  ((sent ?? []) as { url: string; label?: string | null }[]).map((source) => {
    const host = new URL(source.url).hostname.replace(/^www\./, "");
    const youtube = ["youtu.be", "youtube.com"].includes(host);
    return {
      url: source.url,
      label: source.label ?? null,
      site: youtube ? "youtube" : "web",
      siteName: youtube ? "YouTube" : host,
    };
  });
type SentStep = { text: string; section?: string | null; estimated?: boolean };
/** A step as the API returns it. The amounts and times are the API's to find, so a test gives them. */
const methodStep = (
  step: SentStep,
  ingredients: { name: string; amount: string }[] = [],
  timers: { seconds: number; label: string }[] = [],
) => ({ section: null, estimated: false, ...step, ingredients, timers });
/** What the API keeps of a method it was sent: the steps, the notes and both as one text. */
const methodOf = (body: Record<string, unknown>) => {
  const steps = ((body.steps ?? []) as SentStep[]).map((step) =>
    methodStep(step),
  );
  const notes = (body.notes ?? []) as string[];
  return {
    steps,
    notes,
    instructions:
      [...steps.map((step) => step.text), ...notes].join("\n") || null,
  };
};
const foodId = (n: number) => `f0000000-0000-4000-8000-00000000000${n}`;
const copiedRecipe = {
  id: "55555555-5555-4555-8555-555555555555",
  slug: "espinacas-con-garbanzos",
  title: "Espinacas con garbanzos",
  servings: 4,
  prepTimeMinutes: 5,
  cookTimeMinutes: 25,
  isFavorited: false,
  isOwner: true,
  timesLogged: 0,
  isPublic: true,
  createdAt: "2026-12-24T18:14:00Z",
  updatedAt: "2026-12-24T18:14:00Z",
  description: "An iconic tapa from Sevilla, for four people.",
  instructions:
    "Wilt the spinach in a dry pan, then drain it.\nSauce:\nFry the garlic in the olive oil for 2 minutes.\nStir in the paprika off the heat.\nTo finish:\nAdd the chickpeas and the spinach, and simmer for 10 to 12 minutes. (est.)\nNotes:\nKeeps for 3 days in the fridge.",
  steps: [
    methodStep({ text: "Wilt the spinach in a dry pan, then drain it." }, [
      { name: "fresh spinach", amount: "400 g" },
    ]),
    methodStep(
      {
        text: "Fry the garlic in the olive oil for 2 minutes.",
        section: "Sauce",
      },
      [
        { name: "garlic", amount: "3 cloves" },
        { name: "olive oil", amount: "50 ml" },
      ],
      [{ seconds: 120, label: "2 minutes" }],
    ),
    methodStep(
      { text: "Stir in the paprika off the heat.", section: "Sauce" },
      [{ name: "paprika", amount: "1 generous tsp" }],
    ),
    methodStep(
      {
        text: "Add the chickpeas and the spinach, and simmer for 10 to 12 minutes.",
        section: "To finish",
        estimated: true,
      },
      [{ name: "chickpeas", amount: "500 g" }],
      [{ seconds: 600, label: "10 to 12 minutes" }],
    ),
  ],
  notes: ["Keeps for 3 days in the fridge."],
  sources: [
    {
      url: "https://youtube.com/shorts/d-RPec0cA2g",
      label: "Cooking from Spain (@cookingfromspain)",
      site: "youtube",
      siteName: "YouTube",
    },
    {
      url: "https://www.spanishfood.example/espinacas-con-garbanzos",
      label: null,
      site: "web",
      siteName: "spanishfood.example",
    },
  ],
  lastUsedAt: null,
  nutritionSource: "calculated",
  nutrition: {
    caloriesPerServing: 374.2,
    proteinGrams: 16.6,
    carbsGrams: 45.4,
    fatGrams: 15.8,
    fiberGrams: 12.5,
    proteinCalorieRatio: 17.8,
  },
  ingredients: [
    copiedLine(
      foodId(1),
      "Chickpeas, cooked",
      500,
      820,
      44.5,
      "500 g chickpeas",
    ),
    copiedLine(
      foodId(2),
      "Spinach (raw)",
      400,
      92,
      11.6,
      "400 g fresh spinach",
      {
        detail: "Fresh spinach",
      },
    ),
    copiedLine(foodId(3), "Olive oil", 45, 398, 0, "Sauce: 50 ml olive oil", {
      detail: "50 ml",
      section: "Sauce",
    }),
    copiedLine(foodId(4), "Garlic", 12, 18, 0.8, "Sauce: 3 cloves garlic", {
      detail: "3 cloves",
      section: "Sauce",
    }),
    copiedLine(
      foodId(5),
      "Paprika",
      3,
      8,
      0.4,
      "Sauce: 3 g pimentón de la Vera (1 generous tsp)",
      {
        detail: "Pimentón de la Vera (1 generous tsp)",
        section: "Sauce",
      },
    ),
    copiedLine(null, "", null, null, null, "salt to taste", {
      name: "Salt",
      note: "To taste",
    }),
  ],
  unmeasuredIngredients: ["salt to taste"],
  unresolvedIngredients: [],
};

function initialState(empty = false): FixtureState {
  return {
    planning: initialPlanning(user.id, today, { none: empty }),
    prices: initialPrices(today),
    aiPlanning: initialAiPlanning(),
    telegram: initialTelegram(),
    role: "user",
    pro: false,
    estimatesUsed: 0,
    impersonating: false,
    threads: empty
      ? []
      : [
          {
            id: "thread-1",
            slug: "thread-1",
            title: "Protein ideas",
            updatedAt: `${dateAgo(1)}T09:00:00Z`,
            messages: [
              {
                id: "m1",
                fromUser: true,
                content: "How is my protein this week?",
                createdAt: `${dateAgo(1)}T09:00:00Z`,
              },
              {
                id: "m2",
                fromUser: false,
                content:
                  "You averaged **128 g** a day, close to your 140 g goal.",
                createdAt: `${dateAgo(1)}T09:00:05Z`,
              },
              {
                id: "m3",
                fromUser: true,
                content: "What about this plate?",
                createdAt: `${dateAgo(1)}T09:01:00Z`,
                imageUrl: pixel,
              },
              {
                id: "m4",
                fromUser: false,
                content: "It looks like rice and chicken, about 520 kcal.",
                createdAt: `${dateAgo(1)}T09:01:06Z`,
              },
            ],
          },
        ],
    exercises: [
      {
        id: "exercise-bench",
        name: "Bench press",
        category: "Strength",
        muscleGroup: "Chest",
        equipment: "Barbell",
        description: null,
        videoUrl: null,
        imageUrl: null,
        modelUrl: null,
        isCustom: false,
        isApproved: true,
      },
      {
        id: "exercise-row",
        name: "Barbell row",
        category: "Strength",
        muscleGroup: "Back",
        equipment: "Barbell",
        description: "Pull to the belly.",
        videoUrl: null,
        imageUrl: null,
        modelUrl: null,
        isCustom: true,
        isApproved: true,
      },
    ],
    userId: user.id,
    empty,
    goal: empty ? null : goal,
    checkIns: empty
      ? []
      : [1, 0].map((ago) => ({
          id: `c4ec0000-0000-4000-8000-00000000000${ago}`,
          date: dateAgo(ago),
          actualCalories: ago ? 2140 : 1820,
          actualProteinGrams: 120,
          actualCarbsGrams: 230,
          actualFatGrams: 60,
          actualWeight: ago ? 74.2 : null,
          notes: null,
        })),
    notifications: [],
    notificationPreferences: initialNotificationPreferences(),
    reminders: [],
    household: null,
    failures: [],
    writeFailures: {},
    unhandled: [],
    deletedPhotos: [],
    hydration: initialHydration(today, empty),
    photoWithDrinks: false,
    coached: false,
    writes: [],
    recipeSearches: [],
    connections: empty
      ? []
      : [
          {
            id: "c0000000-0000-4000-8000-000000000001",
            clientName: "Claude",
            source: "metadata",
            verifiedHost: "claude.ai",
            logoUri: null,
            isFirstParty: false,
            scopes: [
              "nutrition:read",
              "nutrition:write",
              "training:read",
              "body:read",
            ],
            householdMode: "selected",
            households: [{ id: householdId, name: "Home" }],
            createdAt: `${dateAgo(9)}T08:00:00Z`,
            lastUsedAt: `${today}T07:30:00Z`,
            calls30Days: 42,
            failed30Days: 2,
          },
          {
            id: "c0000000-0000-4000-8000-000000000002",
            clientName: "Gemini CLI",
            source: "dynamic",
            verifiedHost: null,
            logoUri: null,
            isFirstParty: false,
            scopes: ["nutrition:read"],
            householdMode: "none",
            households: [],
            createdAt: `${dateAgo(2)}T08:00:00Z`,
            lastUsedAt: null,
            calls30Days: 0,
            failed30Days: 0,
          },
        ],
    recipes: empty
      ? []
      : [
          {
            id: "33333333-3333-4333-8333-333333333333",
            title: "Yogurt and oats",
            servings: 1,
            isFavorited: true,
            isOwner: true,
            timesLogged: 6,
            isPublic: true,
            createdAt: "2026-09-01T12:00:00Z",
            updatedAt: "2026-11-20T08:30:00Z",
            description: "A breakfast to come back to.",
            instructions: "Stir the yogurt and oats together.\nServe chilled.",
            steps: [
              methodStep({ text: "Stir the yogurt and oats together." }),
              methodStep({ text: "Serve chilled." }),
            ],
            notes: [],
            ingredients: [
              {
                foodId: food.id,
                foodName: food.name,
                ingredientText: food.name,
                amount: 200,
                unit: "g",
              },
              {
                foodId: oats.id,
                foodName: oats.name,
                ingredientText: oats.name,
                amount: 50,
                unit: "g",
              },
            ],
            lastUsedAt: `${dateAgo(1)}T08:00:00Z`,
            nutrition: {
              caloriesPerServing: 389,
              proteinGrams: 26.5,
              carbsGrams: 41,
              fatGrams: 13.5,
              fiberGrams: 5.5,
            },
            unmeasuredIngredients: [],
            unresolvedIngredients: [],
          },
          {
            id: "44444444-4444-4444-8444-444444444444",
            title: "Imported lentil stew",
            servings: 4,
            isFavorited: false,
            isOwner: true,
            timesLogged: 0,
            isPublic: true,
            createdAt: "2026-09-01T12:00:00Z",
            updatedAt: "2026-11-20T08:30:00Z",
            description: null,
            instructions: null,
            steps: [],
            notes: [],
            lastUsedAt: null,
            nutrition: null,
            ingredients: [
              {
                foodId: oats.id,
                foodName: oats.name,
                ingredientText: "200g oats",
                amount: 200,
                unit: "g",
              },
              {
                foodId: null,
                foodName: "",
                ingredientText: "1 lemon (50g)",
                amount: 50,
                unit: "g",
              },
              {
                foodId: null,
                foodName: "",
                ingredientText: "salt to taste",
                amount: null,
                unit: "",
              },
            ],
            unmeasuredIngredients: ["salt to taste"],
            unresolvedIngredients: ["1 lemon (50g)"],
          },
          structuredClone(copiedRecipe),
        ],
    meals: empty
      ? []
      : [
          {
            id: "meal-yogurt",
            foodId: food.id,
            name: "Greek yogurt",
            mealType: "BREAKFAST",
            servings: 2,
            calories: 194,
            proteinGrams: 18,
            carbsGrams: 8,
            fatGrams: 10,
            fiberGrams: 0,
            loggedAt: `${today}T08:15:00Z`,
          },
          {
            id: "meal-oats",
            foodId: oats.id,
            name: "Rolled oats",
            mealType: "BREAKFAST",
            servings: 0.5,
            calories: 195,
            proteinGrams: 8.5,
            carbsGrams: 33,
            fatGrams: 3.5,
            fiberGrams: 5.5,
            loggedAt: `${today}T08:15:00Z`,
          },
          {
            id: "meal-yesterday",
            name: "Chicken and rice",
            mealType: "LUNCH",
            servings: 1,
            calories: 620,
            proteinGrams: 42,
            carbsGrams: 65,
            fatGrams: 19,
            fiberGrams: 4,
            loggedAt: `${dateAgo(1)}T12:30:00Z`,
          },
        ],
    measurements: empty
      ? []
      : [0, 4, 8, 12, 16, 20, 24, 28].map((days, index) => ({
          id: `weight-${index}`,
          date: dateAgo(days),
          weightKg: 74.2 + index * 0.2,
          waistCm: 80.5,
        })),
    workouts: empty
      ? []
      : [0, 7, 14, 21].map((days, index) => ({
          id: `workout-${index}`,
          name: "Upper body",
          workoutDate: dateAgo(days),
          durationMinutes: 45,
          caloriesBurned: null,
          notes: null,
          createdAt: `${dateAgo(days)}T17:00:00Z`,
          completedSets: 3,
          volumeKg: 3 * 8 * (60 - index * 2.5),
          exercises: [
            {
              id: "exercise-bench",
              exerciseId: "exercise-bench",
              exerciseName: "Bench press",
              category: "STRENGTH",
              muscleGroup: "Chest",
              tracking: "WeightReps",
              sortOrder: 0,
              sets: [1, 2, 3].map((setNumber) => ({
                setNumber,
                reps: 8,
                weightKg: 60 - index * 2.5,
                durationSeconds: null,
                distanceMeters: null,
                completed: true,
                kind: "Working",
              })),
            },
          ],
        })),
  };
}
/** EntryNutrition.Sum on the server: added up, then rounded to a tenth. */
/** ExerciseTracking.For on the server: bodyweight moves count reps. */
function trackingOf(exercise?: FixtureExercise) {
  return exercise?.equipment === "Bodyweight" || exercise?.equipment === "None"
    ? "Reps"
    : "WeightReps";
}

type WorkoutBody = components["schemas"]["LogWorkoutCommand"];

/** What LogWorkout and UpdateWorkout both store: the body replaces the workout whole. */
function storedWorkout(body: WorkoutBody, catalogue: FixtureExercise[]) {
  const exercises = body.exercises.map((exercise, sortOrder) => {
    const known = catalogue.find((item) => item.id === exercise.exerciseId);
    return {
      id: crypto.randomUUID(),
      exerciseId: exercise.exerciseId,
      exerciseName: known?.name ?? "Bench press",
      category: known?.category ?? "Strength",
      muscleGroup: known?.muscleGroup ?? "Chest",
      tracking: trackingOf(known),
      sortOrder,
      sets: exercise.sets.map((set, index) => ({
        setNumber: index + 1,
        reps: set.reps ?? null,
        weightKg: set.weightKg ?? null,
        durationSeconds: set.durationSeconds ?? null,
        distanceMeters: set.distanceMeters ?? null,
        completed: set.completed,
        kind: set.kind ?? "Working",
        rpe: set.rpe ?? null,
      })),
    };
  });
  const done = exercises
    .flatMap((exercise) => exercise.sets)
    .filter((set) => set.completed);
  return {
    name: body.name ?? null,
    workoutDate: body.workoutDate,
    durationMinutes: body.durationMinutes ?? null,
    notes: body.notes ?? null,
    completedSets: done.length,
    volumeKg: done.reduce(
      (sum, set) => sum + (set.weightKg ?? 0) * (set.reps ?? 0),
      0,
    ),
    exercises,
  };
}

function subtotal(entries: MealEntry[]): DiaryTotals {
  const sum = totals(entries);
  const tenth = (value: number) => Math.round(value * 10) / 10;
  return {
    calories: tenth(sum.calories),
    protein: tenth(sum.protein),
    carbs: tenth(sum.carbs),
    fat: tenth(sum.fat),
    fiber: tenth(sum.fiber),
    entriesWithoutFiber: entries.filter((entry) => entry.fiberGrams == null)
      .length,
  };
}
function totals(entries: MealEntry[]) {
  return entries.reduce(
    (sum, entry) => ({
      calories: sum.calories + (entry.calories ?? 0),
      protein: sum.protein + (entry.proteinGrams ?? 0),
      carbs: sum.carbs + (entry.carbsGrams ?? 0),
      fat: sum.fat + (entry.fatGrams ?? 0),
      fiber: sum.fiber + (entry.fiberGrams ?? 0),
    }),
    { calories: 0, protein: 0, carbs: 0, fat: 0, fiber: 0 },
  );
}
const achievements = [
  {
    id: "ac000000-0000-0000-0000-000000000001",
    slug: "first-meal",
    name: "First Meal",
    description: "Log your first meal",
    iconUrl: "/badges/128/achievement-first-meal.png",
    largeIconUrl: "/badges/512/achievement-first-meal.png",
    foldingIconUrl: "/badges/fold/achievement-first-meal.webp",
    hasFoldGuide: true,
    points: 10,
    category: "nutrition",
    criteriaType: "meals_logged",
    threshold: 1,
    progress: 1,
    isEarned: true,
    earnedAt: `${dateAgo(3)}T12:00:00Z`,
  },
  {
    id: "ac000000-0000-0000-0000-000000000002",
    slug: "getting-started",
    name: "Getting Started",
    description: "Log 10 meals",
    iconUrl: "/badges/128/achievement-getting-started.png",
    largeIconUrl: "/badges/512/achievement-getting-started.png",
    foldingIconUrl: "/badges/fold/achievement-getting-started.webp",
    hasFoldGuide: true,
    points: 25,
    category: "nutrition",
    criteriaType: "meals_logged",
    threshold: 10,
    progress: 3,
    isEarned: false,
    earnedAt: null,
  },
  {
    // Added by an administrator, without a badge.
    id: "ac000000-0000-0000-0000-0000000000f1",
    slug: "two-month-habit",
    name: "Two-Month Habit",
    description: "Log meals 60 days in a row",
    iconUrl: null,
    hasFoldGuide: false,
    points: 350,
    category: "consistency",
    criteriaType: "streak_nutrition",
    threshold: 60,
    progress: 0,
    isEarned: false,
    earnedAt: null,
  },
];
const goal = {
  id: "goal-1",
  targetCalories: 2200,
  targetProteinGrams: 140,
  targetCarbsGrams: 250,
  targetFatGrams: 70,
  targetWeight: 73,
  goalType: "maintenance",
  isActive: true,
  createdAt: `${dateAgo(30)}T12:00:00Z`,
};
function parameter(url: URL, name: string) {
  return [...url.searchParams].find(
    ([key]) => key.toLowerCase() === name.toLowerCase(),
  )?.[1];
}
function page<T>(items: T[], url: URL) {
  const currentPage = Number(parameter(url, "page") ?? 1);
  const pageSize = Number(parameter(url, "pageSize") ?? 20);
  return {
    items: items.slice((currentPage - 1) * pageSize, currentPage * pageSize),
    totalCount: items.length,
    page: currentPage,
    pageSize,
    totalPages: Math.ceil(items.length / pageSize),
  };
}
function inRange(date: string, url: URL) {
  const from = parameter(url, "from");
  const to = parameter(url, "to");
  return (!from || date >= from) && (!to || date <= to);
}
function json(data: unknown, status = 200, headers: HeadersInit = {}) {
  return new Response(status === 204 ? null : JSON.stringify(data), {
    status,
    headers: {
      "Content-Type": "application/json",
      "Access-Control-Allow-Origin": webOrigin,
      "Access-Control-Allow-Credentials": "true",
      "Access-Control-Allow-Headers":
        "Content-Type,Idempotency-Key,ngrok-skip-browser-warning",
      "Access-Control-Allow-Methods": "GET,POST,PUT,PATCH,DELETE,OPTIONS",
      ...headers,
    },
  });
}
const server = Bun.serve({
  hostname: "127.0.0.1",
  port,
  async fetch(request) {
    const url = new URL(request.url);
    const path = url.pathname;
    const method = request.method;
    if (method === "OPTIONS") return json(null, 204);
    if (path === "/health") return json({ status: "fixture", today });
    if (path === "/__fixture/session" && method === "POST") {
      const options = (await request.json()) as {
        role?: string;
        pro?: boolean;
        estimatesUsed?: number;
        photoWithDrinks?: boolean;
        /** A coach, Hana, with one message that was not read yet. */
        coached?: boolean;
        /** A second client of the coach, and 40 messages, "note 1" to "note 40", with each. */
        clientChats?: boolean;
        userId?: string;
        empty?: boolean;
        unread?: number;
        failures?: string[];
        writeFailures?: Record<string, number>;
        household?: Partial<FixtureHousehold>;
        planning?: PlanningOptions;
        prices?: PricesOptions;
        aiPlanning?: AiPlanningOptions;
        /** A conversation of 120 short messages, "line 1" to "line 120". */
        longChat?: boolean;
        telegram?: TelegramOptions;
        /** Changes to the copied recipe, "Espinacas con garbanzos". */
        recipe?: Record<string, unknown>;
        /** A recipe logged at dinner today, as two ingredient rows in one group. */
        recipeGroup?: boolean;
        /** An achievement notification as the writer stores it: badge, facts and two actions. */
        card?: boolean;
      };
      const token = crypto.randomUUID();
      const state = initialState(options.empty);
      if (options.longChat)
        state.threads.push({
          id: "thread-long",
          slug: "thread-long",
          title: "A long talk",
          updatedAt: `${dateAgo(2)}T09:00:00Z`,
          messages: Array.from({ length: 120 }, (_, index) => ({
            id: `long-${index + 1}`,
            fromUser: index % 2 === 0,
            content: `line ${index + 1}`,
            createdAt: new Date(
              Date.parse(`${dateAgo(2)}T07:00:00Z`) + index * 60_000,
            ).toISOString(),
          })),
        });
      if (options.recipe)
        Object.assign(
          state.recipes.find((item) => item.id === copiedRecipe.id)!,
          options.recipe,
        );
      // `unread` seeds that many unread notifications above one already read, newest first.
      if (options.unread)
        state.notifications = [
          ...Array.from({ length: options.unread }, (_, index) => ({
            id: `f4100000-0000-4000-8000-${String(index + 1).padStart(12, "0")}`,
            type: "achievement",
            title: `Achievement ${index + 1} unlocked`,
            body: null,
            linkUrl: null,
            createdAt: `${today}T0${Math.min(index, 7) + 1}:00:00Z`,
            readAt: null,
            kind: "achievements",
            actions: [],
            facts: [],
          })).reverse(),
          {
            id: "f4100000-0000-4000-8000-000000000000",
            type: "household_invite",
            title: "You joined the Abebe household",
            body: null,
            linkUrl: null,
            createdAt: `${today}T00:30:00Z`,
            readAt: `${today}T00:45:00Z`,
            kind: "household",
            actions: [],
            facts: [],
          },
        ];
      // What CreatePriceReportCommand writes for every administrator.
      if ((options.role ?? "user") === "admin")
        state.notifications = [
          {
            id: "f4000000-0000-4000-8000-000000000001",
            type: "price_report",
            title: "Price report for Greek yogurt",
            body: "200 ETB for 500 g.",
            linkUrl: "/admin/prices?view=reports",
            createdAt: `${today}T08:30:00Z`,
            readAt: null,
            kind: "account",
            actions: [],
            facts: [],
          },
        ];
      if (options.card)
        state.notifications.unshift(
          {
            id: "f4200000-0000-4000-8000-000000000001",
            type: "achievement_unlocked",
            kind: "achievements",
            title: "Achievement unlocked: First Meal",
            body: "Log your first meal",
            linkUrl: "/achievements?badge=first-meal",
            imageUrl: "/badges/128/achievement-first-meal.png",
            createdAt: `${today}T09:00:00Z`,
            readAt: null,
            actions: [
              {
                label: "See how to fold it",
                path: "/achievements?badge=first-meal",
              },
              { label: "See achievements", path: "/achievements" },
            ],
            facts: [
              { label: "Points", value: "+10" },
              { label: "Category", value: "Nutrition" },
            ],
          },
          {
            id: "f4200000-0000-4000-8000-000000000002",
            type: "achievement_unlocked",
            kind: "achievements",
            title: "Achievement unlocked: Gold Badge",
            body: "Reach a 100-day streak",
            linkUrl: "/achievements?badge=gold-badge",
            imageUrl: "/badges/128/achievement-gold-badge.png",
            createdAt: `2026-01-05T09:00:00Z`,
            readAt: null,
            actions: [
              {
                label: "See how to fold it",
                path: "/achievements?badge=gold-badge",
              },
              { label: "See achievements", path: "/achievements" },
            ],
            facts: [
              { label: "Points", value: "+50" },
              { label: "Category", value: "Nutrition" },
            ],
          },
          {
            id: "f4200000-0000-4000-8000-000000000003",
            type: "achievement_unlocked",
            kind: "achievements",
            title: "Achievement unlocked: Century Club",
            body: "Log 100 meals",
            linkUrl: "/achievements?badge=century-club",
            imageUrl: "/badges/128/achievement-century-club.png",
            createdAt: `2026-01-05T08:00:00Z`,
            readAt: null,
            actions: [
              {
                label: "See how to fold it",
                path: "/achievements?badge=century-club",
              },
              { label: "See achievements", path: "/achievements" },
            ],
            facts: [
              { label: "Points", value: "+20" },
              { label: "Category", value: "Nutrition" },
            ],
          },
          {
            id: "f4200000-0000-4000-8000-000000000004",
            type: "goal_reached",
            kind: "achievements",
            title: "You reached your target weight",
            body: "You logged 74.8 kg, which meets your target weight of 75 kg.",
            linkUrl: "/goal",
            createdAt: "2026-01-04T08:00:00Z",
            readAt: null,
            actions: [{ label: "Open goal", path: "/goal" }],
            facts: [
              { label: "Target", value: "75 kg" },
              { label: "Logged", value: "74.8 kg" },
            ],
          },
        );
      state.failures = options.failures ?? [];
      state.writeFailures = options.writeFailures ?? {};
      state.userId = options.userId ?? user.id;
      state.role = options.role ?? "user";
      state.pro = options.pro ?? false;
      state.estimatesUsed = options.estimatesUsed ?? 0;
      state.photoWithDrinks = options.photoWithDrinks ?? false;
      state.coached = options.coached ?? false;
      if (state.coached)
        state.notifications.unshift({
          id: "f4300000-0000-4000-8000-000000000001",
          type: "coach_message",
          kind: "coaching",
          title: "Hana sent you a message",
          body: "How was the long run?",
          linkUrl: "/messaging?with=hana",
          createdAt: `${today}T09:30:00Z`,
          readAt: null,
          actions: [],
          facts: [],
        });
      state.planning = initialPlanning(state.userId, today, {
        none: options.empty,
        ...options.planning,
      });
      if (options.clientChats) {
        const [sam] = state.planning.trainerClients;
        state.planning.trainerClients.push({
          ...sam,
          relationshipId: "re000000-0000-4000-8000-000000000003",
          clientId: "ffffffff-ffff-4fff-8fff-fffffffffff3",
          clientSlug: "ruth-bekele",
          clientName: "Ruth Bekele",
          clientEmail: "ruth@example.test",
        });
      }
      state.prices = initialPrices(today, options.prices);
      state.aiPlanning = initialAiPlanning(options.aiPlanning);
      state.telegram = initialTelegram(options.telegram);
      state.notificationPreferences = initialNotificationPreferences(
        state.telegram,
      );
      if (options.recipeGroup)
        state.meals.push(
          ...[
            ["Red lentils", 180.25, 13],
            ["Onion and berbere", 95.5, 2],
          ].map(([name, calories, proteinGrams]) => ({
            id: crypto.randomUUID(),
            name: String(name),
            mealType: "DINNER",
            servings: 1,
            calories: Number(calories),
            proteinGrams: Number(proteinGrams),
            carbsGrams: 0,
            fatGrams: 0,
            fiberGrams: 0,
            loggedAt: `${today}T19:00:00Z`,
            groupId: "9a000000-0000-4000-8000-000000000001",
            groupName: "Misir wat",
          })),
        );
      if (options.household)
        state.household = {
          otherMembers: 0,
          lists: 0,
          plans: 0,
          version: 1,
          staleOnce: false,
          ...options.household,
        };
      states.set(token, state);
      return json({ user: { ...user, id: state.userId }, today }, 200, {
        "Set-Cookie": `mizan_session=${token}; Path=/; HttpOnly; SameSite=Lax`,
      });
    }
    const telegram = await handleTelegram(
      request,
      url,
      { self: `http://127.0.0.1:${port}`, webOrigin },
      json,
    );
    if (telegram) return telegram;
    if (isAdminOps(request, url)) return handleAdminOps(request, url, json);
    // Public, like the real endpoint: the landing page reads it signed out.
    if (method === "GET" && path === "/api/Subscriptions/plans")
      return json(plans);
    if (method === "GET" && path === "/api/Subscriptions/checkout-settings")
      return json({ clientToken: null, environment: "sandbox" });
    const token = request.headers
      .get("cookie")
      ?.match(/(?:^|;\s*)mizan_session=([^;]+)/)?.[1];
    const state = token ? states.get(token) : undefined;
    if (!state) {
      if (method === "GET" && path === "/api/Recipes")
        return json(
          page(
            initialState().recipes.map((recipe) => ({
              ...recipe,
              isOwner: false,
              isFavorited: false,
            })),
            url,
          ),
        );
      if (
        method === "GET" &&
        path === "/api/Recipes/33333333-3333-4333-8333-333333333333"
      )
        return json({
          ...initialState().recipes[0],
          isOwner: false,
          isFavorited: false,
        });
      return json({ error: "Fixture session required" }, 401);
    }
    if (path === "/__fixture/state") return json(state);
    if (state.failures.includes(path))
      return json({ error: "This service is temporarily unavailable." }, 503);
    if (method !== "GET" && state.writeFailures[path] > 0) {
      state.writeFailures[path] -= 1;
      return json(
        { error: "Could not save this entry. Please try again." },
        503,
      );
    }
    const flagged = await handleAdminFlags(
      request,
      url,
      token!,
      state.role,
      json,
    );
    if (flagged) return flagged;
    const campaigns = await handleAdminNotifications(
      request,
      url,
      token!,
      state.role,
      json,
    );
    if (campaigns) return campaigns;
    const assisted = await handleAiPlanning(
      request,
      url,
      {
        ai: state.aiPlanning,
        planning: {
          userId: state.userId,
          role: state.role,
          planning: state.planning,
          writes: state.writes,
          unhandled: state.unhandled,
          recipes: state.recipes,
          meals: state.meals,
          foods,
          prices: state.prices,
        },
        threads: state.threads,
      },
      today,
      json,
    );
    if (assisted) return assisted;
    const hydration = await handleHydration(
      request,
      path,
      method,
      today,
      state.hydration,
      (body) => state.writes.push({ path, body }),
      (id, volumeMl) => {
        const row = state.meals.find((meal) => meal.id === id);
        if (!row?.amountGrams) return;
        row.calories = ((row.calories ?? 0) * volumeMl) / row.amountGrams;
        row.amountGrams = volumeMl;
      },
      json,
    );
    if (hydration) return hydration;
    if (path === "/api/Auth/me")
      return json({
        ...user,
        id: state.userId,
        role: state.impersonating ? "user" : state.role,
        impersonation: state.impersonating
          ? {
              impersonatorId: "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb",
              impersonatorName: "Ada Admin",
              expiresAt: new Date(Date.now() + 55 * 60000).toISOString(),
            }
          : null,
      });
    if (path === "/api/Auth/logout")
      return json(null, 204, {
        "Set-Cookie": "mizan_session=; Path=/; Max-Age=0",
      });
    if (path === "/api/Subscriptions/me")
      return json({
        isPro: state.pro,
        plan: state.pro ? "Pro" : "Free",
        status: state.pro ? "active" : "none",
        isLifetime: false,
      });
    if (path === "/api/Households/mine") {
      const household = state.household;
      return json(
        household
          ? {
              households: [
                {
                  id: householdId,
                  name: "Home",
                  myRole: "admin",
                  memberCount: household.otherMembers + 1,
                  joinedAt: `${today}T08:00:00Z`,
                  isActive: true,
                },
              ],
              activeHouseholdId: householdId,
              pendingInvitations: [],
            }
          : { households: [], activeHouseholdId: null, pendingInvitations: [] },
      );
    }
    if (
      state.household &&
      path === `/api/Households/${householdId}` &&
      method === "GET"
    )
      return json({
        id: householdId,
        name: "Home",
        createdBy: state.userId,
        createdAt: `${today}T08:00:00Z`,
        members: [
          {
            userId: state.userId,
            name: user.name,
            email: user.email,
            role: "admin",
            joinedAt: `${today}T08:00:00Z`,
          },
          ...Array.from(
            { length: state.household.otherMembers },
            (_, index) => ({
              userId: `member-${index}`,
              name: `Member ${index + 1}`,
              email: `member${index + 1}@example.test`,
              role: "member",
              joinedAt: `${today}T09:00:00Z`,
            }),
          ),
        ],
      });
    if (
      state.household &&
      path === `/api/Households/${householdId}/invitations`
    )
      return json([]);
    if (state.household && path === `/api/Households/${householdId}/deletion`)
      return json({
        status: state.household.otherMembers > 0 ? "HasOtherMembers" : "Ready",
        preview: householdPreview(state.household),
      });
    if (
      state.household &&
      path === `/api/Households/${householdId}` &&
      method === "DELETE"
    ) {
      const household = state.household;
      const body = (await request.json()) as {
        version: string;
        deletePlans: boolean;
      };
      if (household.staleOnce) {
        household.staleOnce = false;
        household.lists += 1;
        household.version += 1;
        return json(
          {
            status: "Stale",
            message:
              "This household changed after you opened the confirmation. Review it again.",
            preview: householdPreview(household),
          },
          409,
        );
      }
      if (body.version !== `v${household.version}`)
        return json(
          {
            status: "Stale",
            message: "Stale",
            preview: householdPreview(household),
          },
          409,
        );
      if (household.lists + household.plans > 0 && !body.deletePlans)
        return json(
          { status: "PlansNotConfirmed", preview: householdPreview(household) },
          409,
        );
      state.writes.push({ path, body });
      state.household = null;
      return json({ status: "Deleted" });
    }
    if (path === "/api/McpConnections" && method === "GET")
      return json(state.connections);
    if (path === "/api/McpConnections/scopes") return json(scopeGroups);
    if (path === "/api/McpConnections/analytics")
      return json({
        overview: {
          totalCalls: 42,
          successfulCalls: 40,
          failedCalls: 2,
          successRate: 95.2,
          averageExecutionTimeMs: 180,
          uniqueClientsUsed: 1,
        },
        toolUsage: [
          {
            toolName: "log_food",
            callCount: 30,
            successCount: 28,
            failureCount: 2,
            averageExecutionTimeMs: 210,
          },
        ],
        clientUsage: [
          {
            grantId: state.connections[0]?.id,
            clientName: "Claude",
            callCount: 42,
            failureCount: 2,
            lastUsed: `${today}T07:30:00Z`,
          },
        ],
        dailyUsage: [
          {
            date: dateAgo(1),
            callCount: 12,
            successCount: 12,
            failureCount: 0,
          },
          { date: today, callCount: 30, successCount: 28, failureCount: 2 },
        ],
      });
    const connection = path.match(/^\/api\/McpConnections\/([^/]+)$/);
    if (connection && method === "PATCH") {
      const target = state.connections.find(
        (item) => item.id === connection[1],
      );
      if (!target) return json({ error: "Connection not found" }, 404);
      const body = (await request.json()) as {
        scopes?: string[];
        householdMode?: string;
        householdIds?: string[];
      };
      if (body.scopes?.some((scope) => !target.scopes.includes(scope)))
        return json({ error: "A connection can only lose access here." }, 400);
      if (body.scopes) target.scopes = body.scopes;
      if (body.householdMode) target.householdMode = body.householdMode;
      state.writes.push({ path, body });
      return json(null, 204);
    }
    if (connection && method === "DELETE") {
      state.connections = state.connections.filter(
        (item) => item.id !== connection[1],
      );
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    if (
      path === "/api/oauth/authorization-requests/view" &&
      method === "POST"
    ) {
      const body = (await request.json()) as { request: string };
      if (body.request === "first-party")
        return json({
          ...consentRequest,
          clientName: "Mizan for Android",
          source: "first_party",
          isFirstParty: true,
          requestedScopes: ["full"],
        });
      if (body.request === "asks-for-little")
        return json({
          ...consentRequest,
          clientName: "Notes helper",
          requestedScopes: ["nutrition:read"],
        });
      return body.request === "fixture-request"
        ? json(consentRequest)
        : json({ error: "This connection request has expired." }, 404);
    }
    if (
      path === "/api/oauth/authorization-requests/decision" &&
      method === "POST"
    ) {
      const body = (await request.json()) as Record<string, unknown>;
      state.writes.push({ path, body });
      return json({
        redirectUrl: body.approve
          ? "http://localhost:8123/callback?code=fixture-code&state=s1&iss=fixture"
          : "http://localhost:8123/callback?error=access_denied&state=s1",
      });
    }
    if (path === "/api/Nutrition/ai/analyze-text" && method === "POST") {
      if (!state.pro && state.estimatesUsed >= 3)
        return json(
          {
            errorCode: "ai_quota_exceeded",
            error: "You have used today's AI requests.",
            retryAfterSeconds: 3600,
          },
          429,
        );
      if (!state.pro) state.estimatesUsed += 1;
      const body = (await request.json()) as { description?: string };
      state.writes.push({ path, body });
      return body.description?.trim()
        ? json(analysis)
        : json(
            { errorCode: "no_description", error: "Describe what you ate." },
            400,
          );
    }
    if (path === "/api/Nutrition/ai/analyze-image" && method === "POST") {
      if (!state.pro && state.estimatesUsed >= 3)
        return json(
          {
            errorCode: "ai_quota_exceeded",
            error: "You have used today's AI requests.",
            retryAfterSeconds: 3600,
          },
          429,
        );
      if (!state.pro) state.estimatesUsed += 1;
      const form = await request.formData();
      state.writes.push({ path, body: { image: Boolean(form.get("image")) } });
      return json(state.photoWithDrinks ? drinksAnalysis : photoAnalysis);
    }
    if (path === "/api/Nutrition/ai/photo" && method === "DELETE") {
      // DeleteAnalysisPhotoCommand: the caller's own photo, once; anything else is a 404.
      const imageUrl = parameter(url, "imageUrl");
      if (imageUrl !== plateUrl || state.deletedPhotos.includes(imageUrl))
        return json({ error: "Photo not found" }, 404);
      state.deletedPhotos.push(imageUrl);
      state.writes.push({ path, body: { imageUrl } });
      return json(null, 204);
    }
    if (path === "/api/Ai/threads" && method === "GET") {
      // AiChatNaming: the queue has written the short name by the time the list is read again.
      for (const item of state.threads)
        if (item.shortName) {
          item.title = item.shortName;
          item.shortName = undefined;
        }
      return json(
        state.threads.map(({ id, title, updatedAt }) => ({
          id,
          title,
          updatedAt,
        })),
      );
    }
    const thread = path.match(/^\/api\/Ai\/threads\/([^/]+)$/);
    if (thread && method === "GET") {
      const found = state.threads.find((item) => item.id === thread[1]);
      if (!found)
        return json({ errorCode: "not_found", error: "Not found" }, 404);
      // GetAiChatThreadQuery: the newest 50, or the 50 before a message.
      const before = url.searchParams.get("before");
      const end = before
        ? found.messages.findIndex((message) => message.id === before)
        : found.messages.length;
      const start = Math.max(0, end - 50);
      return json({
        ...found,
        messages: found.messages.slice(start, end),
        hasOlder: start > 0,
      });
    }
    if (thread && method === "PUT") {
      // RenameAiChatThreadCommand: a name on one line, at most 80 characters.
      const found = state.threads.find((item) => item.id === thread[1]);
      if (!found)
        return json({ errorCode: "not_found", error: "Not found" }, 404);
      const body = (await request.json()) as { title: string };
      found.title = body.title.trim().replace(/\s+/g, " ");
      state.writes.push({ path, body });
      const { id, title, updatedAt } = found;
      return json({ id, title, updatedAt, slug: "" });
    }
    if (thread && method === "DELETE") {
      state.threads = state.threads.filter((item) => item.id !== thread[1]);
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    const reported = path.match(/^\/api\/Ai\/messages\/([^/]+)\/report$/);
    if (reported && method === "PUT") {
      // ReportAiAnswerCommand: one of the person's own stored answers.
      const answer = state.threads
        .flatMap((item) => item.messages)
        .find((message) => message.id === reported[1] && !message.fromUser);
      if (!answer)
        return json({ errorCode: "not_found", error: "Not found" }, 404);
      state.writes.push({
        path,
        body: (await request.json()) as Record<string, unknown>,
      });
      return json(null, 204);
    }
    if (
      (path === "/api/Ai/chat" || path === "/api/Ai/chat/image") &&
      method === "POST"
    ) {
      let message = "";
      let threadId: string | null = null;
      let image = false;
      if (path.endsWith("/image")) {
        const form = await request.formData();
        message = String(form.get("message") ?? "");
        threadId = (form.get("threadId") as string | null) ?? null;
        image = true;
      } else {
        const body = (await request.json()) as {
          message: string;
          threadId: string | null;
        };
        message = body.message;
        threadId = body.threadId;
      }
      if (message.includes("fail please"))
        return json(
          {
            errorCode: "ai_quota_exceeded",
            error:
              "You have used today's assistant allowance. It resets at midnight.",
          },
          429,
        );
      const now = new Date().toISOString();
      const target = state.threads.find((item) => item.id === threadId) ?? {
        id: `thread-${state.threads.length + 1}`,
        slug: `thread-${state.threads.length + 1}`,
        title: message.slice(0, 40) || "Photo",
        updatedAt: now,
        messages: [],
        shortName: image
          ? "Rice and chicken"
          : `About ${message.split(" ").at(-1)?.replace(/\W/g, "")}`,
      };
      if (!state.threads.includes(target)) state.threads.unshift(target);
      // "log ..." asks for a write; without the switch on, the turn comes back with the typed
      // refusal, as AiToolRunner answers it.
      const consent = state.aiPlanning.consent;
      const refused =
        /^log /i.test(message) &&
        !(consent.allowWrites && consent.writeNutrition);
      const reply = {
        id: crypto.randomUUID(),
        fromUser: false,
        content: refused
          ? "Logging meals is switched off, so I could not add that."
          : image
            ? "That looks like **rice and chicken**."
            : /^log /i.test(message)
              ? `Logged: ${message.slice(4)}`
              : `You asked: ${message}`,
        createdAt: now,
      };
      const stored = {
        id: crypto.randomUUID(),
        fromUser: true,
        content: message,
        createdAt: now,
        imageUrl: image ? pixel : null,
      };
      target.messages.push(stored, reply);
      state.writes.push({ path, body: { message, image } });
      return json({
        threadId: target.id,
        title: target.title,
        message: stored,
        reply,
        performed: refused
          ? [
              {
                tool: "log_food",
                summary: "",
                succeeded: false,
                error:
                  "The user has not given permission to change their food and goals.",
              },
            ]
          : [],
        cards: [],
        consentRequired: refused
          ? [
              {
                errorCode: "ai_consent_required",
                axis: "nutrition",
                access: "write",
              },
            ]
          : [],
        sources: [],
      } satisfies components["schemas"]["AiChatTurnDto"]);
    }
    if (path === "/api/Uploads/image" && method === "POST") {
      state.writes.push({ path, body: {} });
      return json({ key: "exercises/picture.png", url: pixel });
    }
    if (path === "/api/Uploads/model" && method === "POST") {
      const form = await request.formData();
      const file = form.get("file") as File | null;
      if (!file || !file.name.endsWith(".glb"))
        return json(
          {
            errorCode: "domain_validation_failed",
            error: "That file is not a glTF 2 binary (.glb) model.",
          },
          400,
        );
      state.writes.push({ path, body: { name: file.name, size: file.size } });
      return json({
        key: "models/figure.glb",
        url: `http://localhost:${port}/files/models/figure.glb`,
      });
    }
    if (path === "/api/Exercises" && method === "POST") {
      const body = (await request.json()) as Record<string, string>;
      const created: FixtureExercise = {
        id: crypto.randomUUID(),
        name: body.name,
        category: body.category,
        muscleGroup: body.muscleGroup ?? null,
        equipment: body.equipment ?? null,
        description: body.description ?? null,
        videoUrl: body.videoUrl ?? null,
        imageUrl: body.imageUrl ?? null,
        modelUrl: null,
        isCustom: true,
        isApproved: true,
      };
      state.exercises.unshift(created);
      state.writes.push({ path, body });
      return json({ id: created.id, name: created.name, success: true }, 201);
    }
    const exercise = path.match(
      /^\/api\/Exercises\/([^/]+)(?:\/(promote|model))?$/,
    );
    if (exercise) {
      const found = state.exercises.find((item) => item.id === exercise[1]);
      if (!found)
        return json(
          { errorCode: "not_found", error: "Exercise not found" },
          404,
        );
      const body =
        method === "POST" || method === "DELETE"
          ? {}
          : ((await request.json()) as Record<string, string | null>);
      if (exercise[2] === "promote" && method === "POST") {
        found.isCustom = false;
        state.writes.push({ path, body: {} });
        return json(null, 204);
      }
      if (exercise[2] === "model" && method === "PUT") {
        found.modelUrl = body.modelUrl ?? null;
        state.writes.push({ path, body });
        return json(null, 204);
      }
      if (!exercise[2] && method === "PUT") {
        Object.assign(found, {
          name: body.name,
          category: body.category,
          muscleGroup: body.muscleGroup,
          equipment: body.equipment,
          description: body.description,
          videoUrl: body.videoUrl,
          imageUrl: body.imageUrl,
        });
        state.writes.push({ path, body });
        return json(null, 204);
      }
      if (!exercise[2] && method === "DELETE") {
        state.exercises = state.exercises.filter((item) => item !== found);
        state.writes.push({ path, body: {} });
        return json(null, 204);
      }
    }
    const adminUser = path.match(
      /^\/api\/admin\/users\/([^/]+)(\/impersonate)?$/,
    );
    if (adminUser && state.role === "admin") {
      if (adminUser[2] && method === "POST") {
        state.impersonating = true;
        state.writes.push({ path, body: {} });
        return json({ ...user, id: adminUser[1] });
      }
      if (!adminUser[2] && method === "GET")
        return json({
          user: {
            id: adminUser[1],
            email: "sam@example.test",
            name: "Sam Rivera",
            role: "user",
            emailVerified: true,
            banned: false,
            createdAt: `${dateAgo(40)}T08:00:00Z`,
            updatedAt: `${dateAgo(2)}T08:00:00Z`,
          },
          activeSessionCount: 1,
          recentSessions: [],
        });
    }
    if (path === "/api/Auth/impersonation/stop" && method === "POST") {
      if (!state.impersonating)
        return json(
          {
            errorCode: "forbidden",
            error: "This is not an administrator's view of the site.",
          },
          403,
        );
      state.impersonating = false;
      state.writes.push({ path, body: {} });
      return json({ restored: true });
    }
    if (path === "/api/Notifications/unread-count")
      return json({
        unreadCount: state.notifications.filter((item) => !item.readAt).length,
      });
    if (path === "/api/Reminders" && method === "GET") {
      const active = state.reminders.filter((r) => r.enabled).length;
      return json({
        items: state.reminders,
        activeCount: active,
        activeLimit: state.pro ? 30 : 3,
        isPro: state.pro,
      });
    }
    if (path === "/api/Reminders" && method === "POST") {
      const body =
        (await request.json()) as components["schemas"]["CreateReminderRequest"];
      state.writes.push({
        path,
        body: body as Record<string, unknown>,
        key: request.headers.get("Idempotency-Key") ?? undefined,
      });
      const reminder = fixtureReminder(body);
      state.reminders.push(reminder);
      return json(reminder);
    }
    const reminderPath = /^\/api\/Reminders\/([0-9a-f-]+)$/.exec(path);
    if (reminderPath && (method === "PUT" || method === "DELETE")) {
      const reminder = state.reminders.find((r) => r.id === reminderPath[1]);
      if (!reminder)
        return json(
          { errorCode: "not_found", error: "Reminder not found." },
          404,
        );
      const body =
        method === "PUT"
          ? ((await request.json()) as components["schemas"]["UpdateReminderRequest"])
          : {};
      state.writes.push({
        path,
        body: { method, ...body },
        key: request.headers.get("Idempotency-Key") ?? undefined,
      });
      if (method === "DELETE") {
        state.reminders = state.reminders.filter((r) => r !== reminder);
        return json(null, 204);
      }
      if ("enabled" in body && typeof body.enabled === "boolean")
        reminder.enabled = reminder.active = body.enabled;
      return json(reminder);
    }
    if (path === "/api/Notifications/preferences" && method === "GET")
      return json(state.notificationPreferences);
    if (path === "/api/Notifications/preferences" && method === "PUT") {
      const body =
        (await request.json()) as components["schemas"]["UpdateNotificationPreferencesRequest"];
      const current = state.notificationPreferences;
      for (const change of body.kinds ?? []) {
        const kind = current.kinds.find((item) => item.kind === change.kind);
        if (!kind)
          return json({ errorCode: "validation", error: "Unknown kind" }, 400);
        kind.inApp = change.inApp ?? kind.inApp;
        kind.telegram = change.telegram ?? kind.telegram;
        kind.push = change.push ?? kind.push;
        kind.email = change.email ?? kind.email;
      }
      if (body.clearQuietHours) {
        current.quietHoursStart = null;
        current.quietHoursEnd = null;
      } else if (body.quietHoursStart && body.quietHoursEnd) {
        current.quietHoursStart = body.quietHoursStart;
        current.quietHoursEnd = body.quietHoursEnd;
      }
      state.writes.push({
        path,
        body: body as Record<string, unknown>,
        key: request.headers.get("Idempotency-Key") ?? undefined,
      });
      return json(current);
    }
    if (path === "/api/Notifications" && method === "GET")
      return json({
        ...page(state.notifications, url),
        unreadCount: state.notifications.filter((item) => !item.readAt).length,
      });
    const readNotification = path.match(
      /^\/api\/Notifications\/([^/]+)\/read$/,
    );
    if (readNotification && method === "POST") {
      const found = state.notifications.find(
        (item) => item.id === readNotification[1],
      );
      if (!found)
        return json({ errorCode: "not_found", error: "Not found" }, 404);
      found.readAt ??= new Date().toISOString();
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    if (path === "/api/Notifications/read-all" && method === "POST") {
      const now = new Date().toISOString();
      for (const item of state.notifications) item.readAt ??= now;
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    // The settings page reads these beside the price region.
    if (path === "/api/Auth/sessions" && method === "GET")
      return json([
        {
          id: "session-current",
          createdAt: `${dateAgo(2)}T08:00:00Z`,
          lastSeenAt: `${today}T08:00:00Z`,
          expiresAt: `${today}T23:00:00Z`,
          ipAddress: "127.0.0.1",
          userAgent: "Playwright",
          isCurrent: true,
        },
      ]);
    const profile = await handleUsers(
      request,
      url,
      {
        user: { ...user, id: state.userId },
        prices: state.prices,
        telegram: state.telegram,
        writes: state.writes,
      },
      json,
    );
    if (profile) return profile;
    if (path.startsWith("/api/admin/settings"))
      return handleAdminSettings(request, url, state, json);
    const priced = await handlePrices(
      request,
      url,
      {
        user: { ...user, id: state.userId },
        role: state.role,
        prices: state.prices,
        foods,
        writes: state.writes,
        unhandled: state.unhandled,
      },
      json,
    );
    if (priced) return priced;
    const planned = await handlePlanning(
      request,
      url,
      {
        userId: state.userId,
        role: state.role,
        planning: state.planning,
        writes: state.writes,
        unhandled: state.unhandled,
        recipes: state.recipes,
        meals: state.meals,
        foods,
        prices: state.prices,
      },
      today,
      json,
    );
    if (planned) return planned;
    if (path === `/api/Trainers/clients/${CLIENT_ID}/nutrition`) {
      const day = parameter(url, "date") ?? today;
      return day === today
        ? json(coachedDay(day))
        : json({ ...coachedDay(day), foodLogs: [] });
    }
    if (path === "/api/Trainers/available" && method === "GET")
      return json({
        items: trainers,
        totalCount: trainers.length,
        page: 1,
        pageSize: 20,
        totalPages: 1,
      });
    if (path === "/api/Recipes/fit" && method === "GET") {
      // RankRecipesForDayQuery, as fixed numbers: the fixture ranks nothing itself.
      const ranked: components["schemas"]["RecipeFitResult"] = {
        date: parameter(url, "date") ?? today,
        caloriesLeft: 640,
        proteinLeft: 40,
        carbsLeft: null,
        fatLeft: null,
        note: state.recipes.length ? null : "You have no recipes to rank yet.",
        // Only a recipe with known nutrition can be ranked; the imported stew has none.
        recipes: state.recipes.length
          ? [
              {
                rank: 1,
                recipeId: "33333333-3333-4333-8333-333333333333",
                title: "Yogurt and oats",
                score: 0.6,
                calories: 389,
                protein: 26.5,
                carbs: 41,
                fat: 13.5,
                caloriesLeftAfter: 251,
                proteinLeftAfter: 13.5,
                overTarget: false,
              },
            ]
          : [],
      };
      return json(ranked);
    }
    // As LookAtConversationCommand: the person has the conversation on screen, so its notice is read.
    if (state.coached && path === `/api/Chat/${coach.relationshipId}/look`) {
      for (const item of state.notifications)
        if (item.type === "coach_message")
          item.readAt ??= new Date().toISOString();
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    if (state.coached && path === `/api/Chat/${coach.relationshipId}`)
      return json({
        id: "f4300000-0000-4000-8000-000000000002",
        relationshipId: coach.relationshipId,
        messages: [
          {
            id: "f4300000-0000-4000-8000-000000000003",
            senderId: coach.trainerId,
            content: "How was the long run?",
            sentAt: `${today}T09:30:00Z`,
          },
        ],
        hasOlder: false,
      });
    const chat = path.match(/^\/api\/Chat\/([^/]+?)(\/look)?$/);
    const chatClient = state.planning.trainerClients.find(
      (item) => item.relationshipId === chat?.[1],
    );
    if (chat && chatClient && state.role === "trainer") {
      if (chat[2]) {
        state.writes.push({ path, body: {} });
        return json(null, 204);
      }
      return json({
        id: `chat-${chatClient.relationshipId}`,
        relationshipId: chatClient.relationshipId,
        messages: Array.from({ length: 40 }, (_, index) => ({
          id: `note-${index + 1}`,
          senderId: index % 2 === 0 ? chatClient.clientId : state.userId,
          content: `note ${index + 1}`,
          sentAt: new Date(
            Date.parse(`${today}T07:00:00Z`) + index * 60_000,
          ).toISOString(),
        })),
        hasOlder: false,
      });
    }
    if (state.coached && path === "/api/Trainers/my-trainer")
      return json(coach);
    if (path === "/api/Trainers/my-trainer")
      return json({ error: "No active trainer relationship found" }, 404);
    if (path === "/api/Goals" && method === "GET")
      return state.goal ? json(state.goal) : json(null, 204);
    if (path === "/api/Goals/split" && method === "GET") {
      // The backend's GoalHints.Split, for the goal form's bar: 4/4/9 kcal per gram.
      const number = (name: string) => {
        const raw = url.searchParams.get(name);
        return raw === null ? null : Number(raw);
      };
      const calories = number("calories");
      const share = (grams: number | null, factor: number) =>
        calories && calories > 0 && grams !== null && grams >= 0
          ? Math.round(((grams * factor) / calories) * 10000) / 100
          : null;
      const proteinPercent = share(number("protein"), 4);
      const carbsPercent = share(number("carbs"), 4);
      const fatPercent = share(number("fat"), 9);
      const split: components["schemas"]["MacroSplit"] = {
        proteinPercent,
        carbsPercent,
        fatPercent,
        over:
          (proteinPercent ?? 0) + (carbsPercent ?? 0) + (fatPercent ?? 0) >
          100.5,
      };
      return json(split);
    }
    if (path === "/api/Goals/estimate" && method === "POST") {
      // The formula is the backend's (EnergyEstimate). Here the answer is its result for the one person
      // the spec types in, and none for anyone else.
      const typed =
        (await request.json()) as components["schemas"]["EnergyEstimateInput"];
      const known =
        typed.sex === "male" &&
        typed.age === 30 &&
        typed.weight === 70 &&
        typed.weightUnit === "kg" &&
        typed.heightCm === 175 &&
        typed.activity === "moderate";
      const estimate: components["schemas"]["EnergyEstimateResult"] = {
        caloriesPerDay: known ? 2556 : null,
      };
      return json(estimate);
    }
    if (path === "/api/Goals/history")
      return json(state.goal ? [state.goal] : []);
    if (path === "/api/Goals/progress" && method === "GET")
      return json({
        goal: state.goal ?? undefined,
        progressEntries: state.goal ? state.checkIns : [],
      });
    const goalDelete = path.match(/^\/api\/Goals\/(progress\/)?([^/]+)$/);
    if (goalDelete && method === "DELETE") {
      state.writes.push({ path, body: {} });
      if (goalDelete[1]) {
        state.checkIns = state.checkIns.filter((c) => c.id !== goalDelete[2]);
      } else if (state.goal?.id === goalDelete[2]) {
        state.goal = null;
        state.checkIns = [];
      } else return json({ error: "Not found" }, 404);
      return json(null, 204);
    }
    if (path === "/api/Nutrition/habits")
      return json({
        date: today,
        done: state.empty ? 0 : 2,
        habits: [
          { key: "breakfast", done: !state.empty },
          { key: "lunch", done: false },
          { key: "dinner", done: false },
          { key: "calories", done: false, amount: 520, target: 2000 },
          { key: "protein", done: !state.empty, amount: 124, target: 140 },
        ],
      } satisfies components["schemas"]["DailyHabitsDto"]);
    if (path === "/api/Nutrition/week-report/image")
      return new Response(Bun.file(`${import.meta.dir}/week-report.png`), {
        headers: { "Content-Type": "image/png" },
      });
    // How to fold a badge, for an earned one only.
    if (path === "/api/Achievements/first-meal/fold-guide")
      return json({
        achievement: "First Meal",
        slug: "first-meal",
        model: "Paper cup",
        paper: "one square sheet, 15 cm",
        traditional: true,
        seconds: 12,
        steps: [
          {
            text: "Lay the sheet with a corner towards you, coloured side down. Fold the bottom corner up to the top.",
            startsAt: 2,
          },
          {
            text: "Fold the left corner across to the right edge.",
            startsAt: 5,
          },
          { text: "Squeeze the sides to open the cup.", startsAt: 9 },
        ],
      } satisfies components["schemas"]["FoldGuideDto"]);
    if (path === "/api/Achievements/first-meal/fold-guide/video")
      // WebM, because the test browser has no H.264; the API sends MP4.
      return new Response(Bun.file(`${import.meta.dir}/fold-guide.webm`), {
        headers: { "Content-Type": "video/webm" },
      });
    if (path === "/api/Achievements/streak")
      return json({
        currentStreak: 4,
        longestStreak: 12,
        isActiveToday: !state.empty,
      });
    if (path === "/api/Achievements")
      return json({
        items: state.empty
          ? achievements.map((item) => ({
              ...item,
              isEarned: false,
              earnedAt: null,
            }))
          : achievements,
        totalCount: achievements.length,
        totalPages: 1,
        totalPoints: state.empty ? 0 : 10,
        earnedCount: state.empty ? 0 : 1,
        level: 1,
        levelName: state.empty ? "Rookie" : "Bronze",
        levelIconUrl: `/badges/128/level-${state.empty ? "rookie" : "bronze"}.png`,
        levelFloor: 0,
        nextLevelAt: state.empty ? 100 : 500,
        nextLevelName: state.empty ? "Bronze" : "Silver",
        pointsToNextLevel: state.empty ? 100 : 490,
      });
    if (path === "/api/Foods/search") {
      const query = parameter(url, "searchTerm")?.toLowerCase() ?? "";
      return json(
        page(
          foods.filter((item) => item.name.toLowerCase().includes(query)),
          url,
        ),
      );
    }
    if (path === `/api/Foods/${soyMilk.id}` && method === "PUT") {
      state.writes.push({
        path,
        body: (await request.json()) as Record<string, unknown>,
      });
      return json({ success: true });
    }
    if (path.startsWith("/api/Foods/"))
      return json(
        [...foods, soyMilk].find((item) =>
          [item.id, item.slug].includes(path.split("/").at(-1)!),
        ) ?? null,
      );
    if (path === "/api/Recipes" && method === "POST") {
      // CreateRecipeCommand: nutrition is summed from the lines that name a
      // food and grams; a note such as "salt to taste" is left out (#213).
      const body = (await request.json()) as Record<string, unknown>;
      const ingredients = (body.ingredients ?? []) as {
        foodId?: string;
        amount?: number;
        ingredientText: string;
        unit?: string;
      }[];
      const servings = Number(body.servings);
      if (
        !String(body.title ?? "").trim() ||
        !(servings > 0) ||
        !ingredients.length
      )
        return json(
          { error: "Title, servings and ingredients are required" },
          400,
        );
      const sum = { calories: 0, protein: 0, carbs: 0, fat: 0, fiber: 0 };
      for (const ingredient of ingredients) {
        const item = foods.find(
          (candidate) => candidate.id === ingredient.foodId,
        );
        if (!item || ingredient.amount == null) continue;
        const factor = ingredient.amount / 100 / servings;
        sum.calories += item.caloriesPer100g * factor;
        sum.protein += item.proteinPer100g * factor;
        sum.carbs += item.carbsPer100g * factor;
        sum.fat += item.fatPer100g * factor;
        sum.fiber += (item.fiberPer100g ?? 0) * factor;
      }
      const recipe = {
        id: crypto.randomUUID(),
        title: String(body.title).trim(),
        servings,
        ...methodOf(body),
        sources: sourcesOf(body.sources),
        isOwner: true,
        isFavorited: false,
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
        nutritionSource: "calculated",
        ingredients: ingredients.map((ingredient) => ({
          ...ingredient,
          foodName:
            foods.find((item) => item.id === ingredient.foodId)?.name ??
            ingredient.ingredientText,
        })),
        nutrition: {
          caloriesPerServing: Math.round(sum.calories * 10) / 10,
          proteinGrams: Math.round(sum.protein * 10) / 10,
          carbsGrams: Math.round(sum.carbs * 10) / 10,
          fatGrams: Math.round(sum.fat * 10) / 10,
          fiberGrams: Math.round(sum.fiber * 10) / 10,
        },
      };
      state.recipes.push(recipe);
      state.writes.push({ path, body });
      return json({ id: recipe.id, title: recipe.title }, 201);
    }
    if (path === "/api/Recipes") {
      state.recipeSearches.push(url.search);
      const query = parameter(url, "searchTerm")?.toLowerCase() ?? "";
      const favoritesOnly = parameter(url, "favoritesOnly") === "true";
      const frequent = parameter(url, "sortBy") === "frequent";
      const matching = state.recipes.filter(
        (item) =>
          String(item.title).toLowerCase().includes(query) &&
          (!favoritesOnly || item.isFavorited) &&
          (!frequent || Number(item.timesLogged) > 0),
      );
      return json(
        page(
          frequent
            ? matching.sort(
                (a, b) => Number(b.timesLogged) - Number(a.timesLogged),
              )
            : matching,
          url,
        ),
      );
    }
    if (path === "/api/Nutrition/log" && method === "POST") {
      const body = (await request.json()) as Record<string, unknown>;
      const selectedFood = foods.find((item) => item.id === body.foodId);
      const selectedRecipe = state.recipes.find(
        (item) => item.id === body.recipeId,
      );
      // LogFoodCommand: a food by amountGrams (or servings of its serving
      // size), a recipe by servings. The fixture converts, as the API does.
      const grams =
        selectedFood && body.amountGrams != null
          ? Number(body.amountGrams)
          : null;
      const servings =
        grams !== null && selectedFood
          ? grams / selectedFood.servingSize
          : Number(body.servings ?? 1);
      if (
        !(servings > 0) ||
        !body.entryDate ||
        (!selectedFood && !selectedRecipe) ||
        (selectedRecipe && body.amountGrams != null)
      )
        return json(
          { error: "Choose a food or recipe and a positive quantity" },
          400,
        );
      // Per 100 g for a food, per serving for a recipe.
      const multiplier = selectedFood
        ? (grams ?? servings * selectedFood.servingSize) / 100
        : servings;
      const nutrition = selectedRecipe?.nutrition as
        Record<string, number> | undefined;
      const entry: MealEntry = {
        id: crypto.randomUUID(),
        name: selectedFood?.name ?? String(selectedRecipe?.title),
        foodId: selectedFood?.id,
        recipeId: selectedRecipe ? String(selectedRecipe.id) : undefined,
        servings,
        amountGrams: selectedFood
          ? (grams ?? servings * selectedFood.servingSize)
          : null,
        mealType: String(body.mealType),
        loggedAt: `${body.entryDate}T12:00:00Z`,
        calories:
          (selectedFood?.caloriesPer100g ??
            nutrition?.caloriesPerServing ??
            0) * multiplier,
        proteinGrams:
          (selectedFood?.proteinPer100g ?? nutrition?.proteinGrams ?? 0) *
          multiplier,
        carbsGrams:
          (selectedFood?.carbsPer100g ?? nutrition?.carbsGrams ?? 0) *
          multiplier,
        fatGrams:
          (selectedFood?.fatPer100g ?? nutrition?.fatGrams ?? 0) * multiplier,
        fiberGrams:
          (selectedFood?.fiberPer100g ?? nutrition?.fiberGrams ?? 0) *
          multiplier,
      };
      state.meals.push(entry);
      // A drink with calories: its row holds the nutrition, and its volume joins the day's water.
      if (body.volumeMl)
        state.hydration.drinks.push(
          newDrink(
            entry.name,
            Number(body.volumeMl),
            String(body.entryDate),
            entry.id,
          ),
        );
      state.writes.push({ path, body });
      return json({ id: entry.id, success: true, warnings: [] });
    }
    if (path === "/api/Recipes/promote" && method === "POST") {
      const body = (await request.json()) as Record<string, unknown>;
      const entries = state.meals.filter(
        (item) =>
          item.loggedAt.startsWith(String(body.entryDate)) &&
          item.mealType === body.mealType,
      );
      if (entries.length < 2 || !String(body.title ?? "").trim())
        return json(
          { error: "A recipe needs at least two meal entries and a title." },
          400,
        );
      const nutrition = totals(entries);
      const recipe = {
        id: crypto.randomUUID(),
        title: body.title,
        servings: 1,
        isOwner: true,
        isFavorited: false,
        nutrition: {
          caloriesPerServing: nutrition.calories,
          proteinGrams: nutrition.protein,
          carbsGrams: nutrition.carbs,
          fatGrams: nutrition.fat,
          fiberGrams: nutrition.fiber,
        },
      };
      state.recipes.push(recipe);
      state.writes.push({ path, body });
      return json({ recipeId: recipe.id, id: recipe.id, success: true });
    }
    const recipePath = path.match(
      /^\/api\/Recipes\/([^/]+)(?:\/(favorite|preparation|steps))?$/,
    );
    if (recipePath) {
      const recipe = state.recipes.find(
        (item) => item.id === recipePath[1] || item.slug === recipePath[1],
      );
      if (!recipe) return json({ error: "Recipe not found" }, 404);
      if (method === "GET") return json(recipe);
      if (method === "POST" && recipePath[2] === "favorite") {
        recipe.isFavorited = !recipe.isFavorited;
        return json({ isFavorited: recipe.isFavorited });
      }
      const body = (await request.json()) as Record<string, unknown>;
      if (method === "PUT" && recipePath[2] === "steps") {
        Object.assign(recipe, methodOf(body));
        state.writes.push({ path, body });
        return json({ id: recipe.id, slug: recipe.slug, title: recipe.title });
      }
      if (method === "PUT") {
        const ingredients = body.ingredients as {
          foodId: string;
          amount: number;
          ingredientText: string;
          unit: string;
        }[];
        if (!body.title || !(Number(body.servings) > 0) || !ingredients?.length)
          return json(
            { error: "Title, servings and ingredients are required" },
            400,
          );
        // Sources left out stay as they are; lines keep their name and part.
        const before = (recipe.ingredients ?? []) as Record<string, unknown>[];
        Object.assign(recipe, body, {
          sources: body.sources ? sourcesOf(body.sources) : recipe.sources,
          ingredients: ingredients.map((ingredient, index) => ({
            ...before[index],
            ...ingredient,
            foodName:
              foods.find((item) => item.id === ingredient.foodId)?.name ??
              before[index]?.foodName ??
              ingredient.ingredientText,
          })),
        });
        state.writes.push({ path, body });
        // The copied recipe's foods are not in the fixture's catalogue: its nutrition stays.
        if (
          !ingredients.every((line) => foods.some((f) => f.id === line.foodId))
        )
          return json({ success: true });
        const nutrition = ingredients.reduce(
          (sum, ingredient) => {
            const item = foods.find(
              (candidate) => candidate.id === ingredient.foodId,
            )!;
            const factor = ingredient.amount / 100 / Number(body.servings);
            return {
              caloriesPerServing:
                sum.caloriesPerServing + item.caloriesPer100g * factor,
              proteinGrams: sum.proteinGrams + item.proteinPer100g * factor,
              carbsGrams: sum.carbsGrams + item.carbsPer100g * factor,
              fatGrams: sum.fatGrams + item.fatPer100g * factor,
            };
          },
          {
            caloriesPerServing: 0,
            proteinGrams: 0,
            carbsGrams: 0,
            fatGrams: 0,
          },
        );
        recipe.nutrition = nutrition;
        return json({ success: true });
      }
      if (method === "POST" && recipePath[2] === "preparation") {
        if (!(Number(body.yieldGrams) > 0))
          return json({ error: "Finished batch weight is required" }, 400);
        state.writes.push({ path, body });
        return json({
          foodId: "44444444-4444-4444-8444-444444444444",
          success: true,
        });
      }
    }
    if (path === "/api/Meals/range") {
      const endDate = parameter(url, "endDate") ?? today;
      const days = Number(parameter(url, "days") ?? 7);
      const logged = Array.from({ length: days }, (_, index) => {
        const date = new Date(`${endDate}T12:00:00Z`);
        date.setUTCDate(date.getUTCDate() - days + index + 1);
        return date.toISOString().slice(0, 10);
      })
        .filter((day) =>
          state.meals.some((entry) => entry.loggedAt.startsWith(day)),
        )
        .map((day) => ({
          date: day,
          ...totals(
            state.meals.filter((meal) => meal.loggedAt.startsWith(day)),
          ),
          standing: day === today ? "InProgress" : "OnTarget",
        }));
      return json({
        days: logged,
        targetCalories: state.goal?.targetCalories ?? null,
        targetProteinGrams: state.goal?.targetProteinGrams ?? null,
        // Given, not worked out: the pages show what the API says.
        averageCalories: logged.length ? 1987 : null,
        averageProteinGrams: logged.length ? 123 : null,
        averageLeavesOutToday: logged.length > 1,
        proteinTargetDays: state.goal && logged.length ? 1 : null,
      } satisfies components["schemas"]["DailyNutritionRangeResult"]);
    }
    if (path === "/api/Meals" && method === "GET") {
      const date = parameter(url, "date") ?? today;
      const entries = state.meals.filter((meal) =>
        meal.loggedAt.startsWith(date),
      );
      const mealTypes = [
        ...new Set(entries.map((entry) => entry.mealType.toUpperCase())),
      ];
      const groupIds = [
        ...new Set(entries.flatMap((entry) => entry.groupId ?? [])),
      ];
      return json({
        date,
        entries,
        totals: totals(entries),
        meals: mealTypes.map((mealType) => ({
          mealType,
          totals: subtotal(
            entries.filter(
              (entry) => entry.mealType.toUpperCase() === mealType,
            ),
          ),
        })),
        groups: groupIds.map((groupId) => ({
          groupId,
          totals: subtotal(
            entries.filter((entry) => entry.groupId === groupId),
          ),
        })),
      });
    }
    // PreviewMealQuery: a food by grams, a recipe by servings, an estimate by
    // its per-100 g figures, a custom line as typed. A read, so not a write.
    if (path === "/api/Meals/preview" && method === "POST") {
      const body = (await request.json()) as {
        lines: MealPreviewLine[];
        date?: string | null;
      };
      const cents = (value: number) => Math.round(value * 100) / 100;
      const tenth = (value: number) => Math.round(value * 10) / 10;
      const unknown = {
        calories: null,
        proteinGrams: null,
        carbsGrams: null,
        fatGrams: null,
      };
      const scaled = (
        per: { calories: number; protein: number; carbs: number; fat: number },
        factor: number,
      ) => ({
        calories: cents(per.calories * factor),
        proteinGrams: cents(per.protein * factor),
        carbsGrams: cents(per.carbs * factor),
        fatGrams: cents(per.fat * factor),
      });
      const figures = body.lines.map((line) => {
        const food = foods.find((item) => item.id === line.foodId);
        const recipe = state.recipes.find((item) => item.id === line.recipeId);
        const nutrition = recipe?.nutrition as
          Record<string, number | null> | undefined;
        if (line.foodId)
          return food && line.grams != null
            ? scaled(
                {
                  calories: food.caloriesPer100g,
                  protein: food.proteinPer100g,
                  carbs: food.carbsPer100g,
                  fat: food.fatPer100g,
                },
                line.grams / 100,
              )
            : unknown;
        if (line.recipeId)
          return nutrition?.caloriesPerServing != null && line.servings != null
            ? scaled(
                {
                  calories: nutrition.caloriesPerServing ?? 0,
                  protein: nutrition.proteinGrams ?? 0,
                  carbs: nutrition.carbsGrams ?? 0,
                  fat: nutrition.fatGrams ?? 0,
                },
                line.servings,
              )
            : unknown;
        if (line.per100g && line.grams != null)
          return scaled(
            {
              calories: line.per100g.calories,
              protein: line.per100g.proteinGrams,
              carbs: line.per100g.carbsGrams,
              fat: line.per100g.fatGrams,
            },
            line.grams / 100,
          );
        return line.calories != null
          ? {
              calories: line.calories,
              proteinGrams: line.proteinGrams ?? 0,
              carbsGrams: line.carbsGrams ?? 0,
              fatGrams: line.fatGrams ?? 0,
            }
          : unknown;
      });
      const sum = (pick: (line: (typeof figures)[number]) => number | null) =>
        tenth(figures.reduce((total, line) => total + (pick(line) ?? 0), 0));
      const protein = sum((line) => line.proteinGrams);
      const carbs = sum((line) => line.carbsGrams);
      const fat = sum((line) => line.fatGrams);
      const calories = sum((line) => line.calories);
      // MacroBalance.Of: energy shares by 4, 4 and 9 kcal a gram, by largest remainder.
      const energy = [protein * 4, carbs * 4, fat * 9];
      const whole = energy.reduce((a, b) => a + b, 0);
      let balance: MealPreviewResult["balance"] = undefined;
      if (whole > 0) {
        const exact = energy.map((part) => (part / whole) * 100);
        const floors = exact.map(Math.floor);
        const order = exact
          .map((value, index) => ({ rest: value - Math.floor(value), index }))
          .sort((a, b) => b.rest - a.rest || a.index - b.index);
        for (let i = 0; i < 100 - floors.reduce((a, b) => a + b, 0); i++)
          floors[order[i].index]++;
        balance = { protein: floors[0], carbs: floors[1], fat: floors[2] };
      }
      let day: MealPreviewResult["day"] = undefined;
      if (body.date) {
        const eaten = subtotal(
          state.meals.filter((meal) =>
            meal.loggedAt.startsWith(String(body.date)),
          ),
        );
        const target = state.goal;
        const left = (t: number | null | undefined, value: number) =>
          t ? tenth(t - value) : null;
        day = {
          date: body.date,
          eaten: {
            calories: eaten.calories,
            proteinGrams: eaten.protein,
            carbsGrams: eaten.carbs,
            fatGrams: eaten.fat,
          },
          targets: {
            calories: target?.targetCalories ?? null,
            proteinGrams: target?.targetProteinGrams ?? null,
            carbsGrams: target?.targetCarbsGrams ?? null,
            fatGrams: target?.targetFatGrams ?? null,
          },
          leftNow: {
            calories: left(target?.targetCalories, eaten.calories),
            proteinGrams: left(target?.targetProteinGrams, eaten.protein),
            carbsGrams: left(target?.targetCarbsGrams, eaten.carbs),
            fatGrams: left(target?.targetFatGrams, eaten.fat),
          },
          leftAfterMeal: {
            calories: left(target?.targetCalories, eaten.calories + calories),
            proteinGrams: left(
              target?.targetProteinGrams,
              eaten.protein + protein,
            ),
            carbsGrams: left(target?.targetCarbsGrams, eaten.carbs + carbs),
            fatGrams: left(target?.targetFatGrams, eaten.fat + fat),
          },
        };
      }
      return json({
        lines: body.lines.map((line, index) => ({
          key: line.key,
          ...figures[index],
          proteinShare:
            protein > 0
              ? Math.round(
                  Math.min(1, (figures[index].proteinGrams ?? 0) / protein) *
                    100,
                )
              : 0,
        })),
        calories,
        proteinGrams: protein,
        carbsGrams: carbs,
        fatGrams: fat,
        complete: figures.every((line) => line.calories != null),
        balance,
        day,
      } satisfies MealPreviewResult);
    }
    // GetMealSuggestionsQuery, as fixed answers: yogurt is the usual, oats go with it.
    if (path === "/api/Meals/suggestions" && method === "GET") {
      const inMeal = url.searchParams.getAll("foodIds");
      const yogurt = {
        kind: "food",
        foodId: food.id,
        name: food.name,
        grams: 150,
        calories: 145.5,
        proteinGrams: 13.5,
        timesLogged: 4,
      };
      const oatsSuggestion = {
        kind: "food",
        foodId: oats.id,
        name: oats.name,
        grams: 40,
        calories: 155.6,
        proteinGrams: 6.8,
        timesLogged: 2,
      };
      return json({
        mealType: String(parameter(url, "mealType") ?? "SNACK").toUpperCase(),
        quick: state.empty ? [] : [yogurt, oatsSuggestion],
        paired:
          inMeal.includes(food.id) && !inMeal.includes(oats.id)
            ? [oatsSuggestion]
            : [],
      } satisfies components["schemas"]["MealLogSuggestionsResult"]);
    }
    if (path === "/api/Meals" && method === "POST") {
      const body = (await request.json()) as Record<string, unknown>;
      if (
        !body.name ||
        !(Number(body.servings) > 0) ||
        !/^\d{4}-\d{2}-\d{2}$/.test(String(body.entryDate))
      )
        return json(
          { error: "Name, servings and entryDate are required" },
          400,
        );
      const entry: MealEntry = {
        ...(body as unknown as MealEntry),
        id: crypto.randomUUID(),
        loggedAt: `${body.entryDate}T12:00:00Z`,
      };
      const per100g = body.per100g as components["schemas"]["NutritionPer100g"];
      if (per100g) {
        const factor = Number(body.amountGrams) / 100;
        entry.calories = per100g.calories * factor;
        entry.proteinGrams = per100g.proteinGrams * factor;
        entry.carbsGrams = per100g.carbsGrams * factor;
        entry.fatGrams = per100g.fatGrams * factor;
      }
      state.meals.push(entry);
      // A drink with calories: its row holds the nutrition, and its volume joins the day's water.
      if (body.volumeMl)
        state.hydration.drinks.push(
          newDrink(
            entry.name,
            Number(body.volumeMl),
            String(body.entryDate),
            entry.id,
          ),
        );
      state.writes.push({ path, body });
      return json({ id: entry.id, success: true, warnings: [] });
    }
    if (path === "/api/BodyMeasurements" && method === "GET")
      return json(
        page(
          state.measurements.filter((item) => inRange(item.date, url)),
          url,
        ),
      );
    if (path === "/api/BodyMeasurements" && method === "POST") {
      const body = (await request.json()) as Record<string, unknown>;
      if (
        !body.date ||
        !Object.entries(body).some(
          ([key, value]) =>
            key !== "date" && key !== "notes" && Number(value) > 0,
        )
      )
        return json(
          { error: "Date and a positive measurement are required" },
          400,
        );
      const entry = {
        ...(body as unknown as BodyMeasurement),
        id: crypto.randomUUID(),
      };
      state.measurements.unshift(entry);
      state.writes.push({ path, body });
      return json({ id: entry.id, success: true });
    }
    if (path === "/api/Workouts/stats" && method === "GET")
      return json({
        workoutsPerWeek: state.workouts.length / 4,
        setsPerWeek: (state.workouts.length * 3) / 4,
        averageSessionMinutes: 45,
        totalVolumeKg: state.workouts.reduce(
          (sum, workout) => sum + (workout.volumeKg ?? 0),
          0,
        ),
        personalRecordCount: state.workouts.length ? 1 : 0,
        maxSessionVolume: 1440,
        perExercise: state.workouts.length
          ? [
              {
                exerciseId: "exercise-bench",
                name: "Bench press",
                muscleGroup: "Chest",
                points: state.workouts
                  .map((workout, index) => {
                    const top = workout.exercises[0]?.sets[0]?.weightKg ?? 0;
                    return {
                      date: workout.workoutDate,
                      topWeightKg: top,
                      estimatedOneRepMax: Math.round(top * (1 + 8 / 30)),
                      isPersonalRecord: index === 0,
                      measure: "Weight",
                      best: top,
                    };
                  })
                  .reverse(),
              },
            ]
          : [],
        perMuscleGroup: state.workouts.length
          ? [{ muscleGroup: "Chest", sets: 12, setsPerWeek: 3 }]
          : [],
        from: dateAgo(28),
        to: dateAgo(0),
      });
    const loggedWorkout = path.match(
      /^\/api\/Workouts\/([0-9a-f-]+|workout-\d+)$/,
    );
    if (loggedWorkout && method === "PUT") {
      const found = state.workouts.find((item) => item.id === loggedWorkout[1]);
      if (!found) return json({ error: "Not found" }, 404);
      const body = (await request.json()) as WorkoutBody;
      Object.assign(found, storedWorkout(body, state.exercises));
      state.writes.push({ path, body });
      return json({ success: true });
    }
    if (path === "/api/Workouts" && method === "GET")
      return json(
        page(
          state.workouts.filter((item) => inRange(item.workoutDate, url)),
          url,
        ),
      );
    if (path === "/api/Workouts" && method === "POST") {
      const body = (await request.json()) as WorkoutBody;
      if (!body.workoutDate || !body.exercises?.length)
        return json({ error: "A workout date and exercise are required" }, 400);
      const workout: WorkoutSummary = {
        id: crypto.randomUUID(),
        caloriesBurned: null,
        createdAt: new Date().toISOString(),
        ...storedWorkout(body, state.exercises),
      };
      state.workouts.unshift(workout);
      state.writes.push({ path, body });
      return json({
        id: workout.id,
        totalExercises: workout.exercises.length,
        totalSets: workout.exercises.reduce(
          (sum, exercise) =>
            sum + exercise.sets.filter((set) => set.completed).length,
          0,
        ),
        personalRecords: [],
      });
    }
    if (path === "/api/Exercises" && method === "GET") {
      const query = parameter(url, "searchTerm")?.toLowerCase() ?? "";
      const muscle = parameter(url, "muscleGroup")?.toLowerCase();
      return json(
        page(
          state.exercises
            .filter(
              (item) =>
                item.name.toLowerCase().includes(query) &&
                (!muscle || item.muscleGroup?.toLowerCase() === muscle),
            )
            .map((item) => ({ ...item, tracking: trackingOf(item) })),
          url,
        ),
      );
    }
    if (path === "/api/Social/profile")
      return json({ error: "No social profile" }, 404);
    if (method === "DELETE") {
      const id = path.split("/").at(-1);
      if (path.startsWith("/api/Meals/groups/")) {
        // DeleteDiaryGroupCommand: every row of one logged recipe.
        const rows = state.meals.filter((item) => item.groupId === id);
        if (!rows.length) return json({ error: "Not found" }, 404);
        state.meals = state.meals.filter((item) => item.groupId !== id);
        state.writes.push({ path, body: {} });
        return json({ deleted: rows.length, groupName: rows[0].groupName });
      }
      if (path.startsWith("/api/Meals/")) {
        state.meals = state.meals.filter((item) => item.id !== id);
        state.hydration.drinks = state.hydration.drinks.filter(
          (item) => item.diaryEntryId !== id,
        );
      } else if (path.startsWith("/api/Workouts/"))
        state.workouts = state.workouts.filter((item) => item.id !== id);
      else if (path.startsWith("/api/BodyMeasurements/"))
        state.measurements = state.measurements.filter(
          (item) => item.id !== id,
        );
      else {
        state.unhandled.push(`${method} ${path}`);
        return json({ error: "Unsupported delete" }, 501);
      }
      state.writes.push({ path, body: {} });
      return json(null, 204);
    }
    state.unhandled.push(`${method} ${path}`);
    return json({ error: `Fixture does not implement ${method} ${path}` }, 501);
  },
});
console.log(`UI fixture API listening on http://localhost:${server.port}`);
