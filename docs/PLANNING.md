# Meal planning

This document is the design and the hand-off plan for meal planning in Mizan. It names what exists, what to build, in which order, and what is deferred. Read [architecture](ARCHITECTURE.md) first. Read [AI](AI.md) before the AI steps and [Telegram](TELEGRAM.md) before the bot steps.

## Goal

A person gets a plan they can follow. The shopping list and the cost come from that plan. The plan is strict when the person asks for strict. The same plan is visible on the web, through MCP, and in Telegram. Administrators publish templates. A coach drafts a plan for a client, and the client accepts it.

## Branch and delivery rules

- Work on a short-lived branch from `main`, one branch per step, and open each pull request against `main`.
- Each step is one vertical slice in one pull request. The slice holds the command, API, MCP tool, Telegram command, web page, documentation, and tests.
- The branch carries one EF migration. Make model changes, delete that migration with the EF tools, and generate it again. Do not edit a migration file by hand. The `main` chain stays as it is.
- Run the checks in [README](../README.md#verify) before a push.

## Domain model

### Plan

`MealPlan` gets these fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `Kind` | `Personal`, `Template` | A template has no dates and belongs to an administrator (`UserId` null) or a coach. |
| `Status` | `Draft`, `Active`, `Archived` | A plan from a coach starts as `Draft`. The client accepts it to make it `Active`. |
| `AuthoredByUserId` | Guid, nullable | The coach who drafted the plan. Null when the owner wrote it. |
| `DurationDays` | int | Number of days. A personal plan also has `StartDate`. `EndDate` is derived. |
| `People` | int, 1 to 20 | How many people eat the plan. Entries, nutrition and targets are one person's; costs, budgets and shopping amounts are for everyone. |
| `Rules` | jsonb | See below. |

Entries use a day index, not a date. `Date = StartDate + DayIndex`. A template copies into a plan without a date change.

### Entry

`PlanEntry` replaces `MealPlanRecipe` and the `meal_plan_recipes` table.

| Field | Type | Meaning |
| --- | --- | --- |
| `DayIndex` | int | 0 is the first day. Must be below `DurationDays`. |
| `Slot` | `MealTypes` constant | `BREAKFAST`, `LUNCH`, `DINNER`, `SNACK`. One vocabulary with the diary. |
| `Kind` | `Recipe`, `Food`, `Text`, `Note` | What the entry points at. A `Note` is not food ("Drink 3 L of water"). |
| `RecipeId`, `Servings` | Recipe entries | Nutrition is per serving times servings. |
| `FoodId`, `Grams` | Food entries | Nutrition is per 100 g times grams / 100. |
| `Text` | Text and Note entries, max 255 | A text line has no nutrition and is listed as unresolved. A note is not unresolved, stays off the shopping list and the cost, and cannot be logged. |
| `Notes` | nullable | Free text for the person. |
| `SortOrder` | int | Order inside a slot. |
| `PrepSessionId` | nullable | The cook session that makes this entry. |

### Rules

`PlanRules` is one owned object stored as jsonb on the plan. Code validates it. The model never does.

| Rule | Type | Effect |
| --- | --- | --- |
| `MacroMode` | `None`, `Keto`, `HighProtein`, `Custom` | Sets default targets; see effective targets below. `None` and `Custom` use only the typed targets. |
| `TargetCalories`, `TargetProtein`, `MaxCarbs`, `TargetFat` | nullable numbers | Typed daily targets. A typed value always wins over a mode default. |
| `EatingWindowStart`, `EatingWindowEnd` | time, nullable | Shown on the plan. `EatingWindowEnd` drives the evening reminder. |
| `AllowedFoodIds`, `ForbiddenFoodIds` | Guid lists | A forbidden food in an entry is a violation. An allow list makes every other food a violation. |
| `WeeklyBudget`, `Currency` | decimal, 3-letter code | What a week may cost for everyone who eats. Always optional. The currency is the price region's unless one is given. |
| `DailyBudget` | decimal, in `Currency` | The ceiling for one day's cost. A day over it is marked and is a `daily_budget_over` violation. |
| `PrepStyle`, `BatchDays` | `Daily`, `Batch`, plus day indexes | `Batch` groups entries into prep sessions on the given days. |

`MacroTargets.Resolve` in Domain turns the rules and the owner's goal into the effective targets. Each has a value and a source: `typed`, `mode`, `goal` or `derived`.

- `Keto`: carbs at most the goal's, when the goal sets 50 g or less (`goal`), else 30 g (`mode`); calories, protein and fat from the goal.
- `HighProtein`: calories from the goal; protein is the larger of the goal's protein and 30% of the calories at 4 kcal a gram, rounded to whole grams (`derived` when the share wins).
- `goalMissing` is true when the mode reads a goal and there is none the viewer may read.

The goal is the plan owner's active goal, read through `IDataAccessPolicy` on the nutrition axis (`Display` on reads, `AiContext` for the generator). Templates have no owner's goal. Body weight is not used. The plan, the plan day and `GET /api/MealPlans/rules/defaults` return `effectiveTargets`; violations, the generator's prompt and Telegram use the same values.

`PlanRuleCheck` in Domain evaluates a plan and returns violations: day, slot, rule, message. A day more than a tenth over or under its calorie target (`calories_over`, `calories_under`) or its fat target (`fat_over`, `fat_under`), more than a tenth under its protein target (`protein_under`), or over its carb ceiling (`carbs_over`) is a violation; a day with an unresolved entry is not called under a target. The web page, the MCP tool result, and Telegram show the same list.

### Budget

A budget is never required. A plan, template or list without one is planned, costed and shopped the same way; it only has nothing to compare with.

- **Before planning.** `LeastCost` in Domain is a small linear program: the least a day can cost and still reach the calorie and protein targets with the foods and recipes priced in the region, no item giving more than a third of the calories. `BudgetVerdict` compares the budget with it: `short` (below it), `tight` (within a quarter above it), `enough`, or `unknown` when there is no budget, target or price. `GET /api/MealPlans/budget-check` answers with that level, a sentence and `leastWeekly`. The form shows it while the person types and never blocks them.
- **While planning.** The plan detail carries `budget` (`PlanBudgetDto`): the budget over the plan's days, `spent`, `left`, `share` and `over`, worked out by `BudgetStanding`. `GET /api/MealPlans/{id}/swaps` lists entries that could cost less, the biggest saving first, each with the body for the entry's `PUT`. It uses the rules of `BudgetRepair`: a food or recipe of the same kind at about the same calories that keeps the day within its targets. No model is asked, so both work without an AI provider.
- **Templates.** A template's budget is for the template's people. Applying it to another number of people scales the budget with them. The person can type another budget or take it off (`budget` on the apply request; an empty one means none).
- **Changing it later.** `PUT /api/MealPlans/{id}` with rules on the web; the agent tools change the people and the budget on their own (`PatchMealPlanCommand`), and 0 takes a budget off.

### Prep session

`PrepSession` has `MealPlanId`, `DayIndex`, `Title`, `Notes`. Entries reference it. An item that only one session cooks with is listed under that session, and its uses outside any session are a second, ungrouped line, so the batch keeps everything it needs. An item that several sessions use is one line for the plan. A session can also become a preparation (`Recipe.IsPreparation`) when the person logs the cooked batch.

### Shopping list

`ShoppingList` gets `MealPlanId` (nullable) and `GeneratedAt`. `ShoppingListItem` gets `Grams` (nullable, normalized), `NeedsReview` (bool), and `SortOrder`. `FoodId` is set when aggregation resolves the food.

`ShoppingAggregator` in Domain builds the items:

1. For each recipe entry, scale each ingredient line by `Servings / Recipe.Servings`.
2. Convert each line to grams with the existing unit converter when a food is linked.
3. Group by `FoodId`, or by normalized text when no food is linked, and by prep session: an item of one session is that session's line plus an ungrouped line for its other uses, and an item of several sessions is one line for the plan. A text line named like a food on the list joins that food's line in the same session. Sum the grams. An ingredient that appears in two groups (a session's line and the ungrouped line) is intended, not a duplicate.
4. A line that cannot convert keeps its amount and unit as text and is marked `NeedsReview`. Such amounts are added when their units agree: spellings of one unit (`tbsp`, `tablespoons`) and volumes (`tsp`, `tbsp`, `cup`, `ml`, `l`) convert to the first unit written. Units that cannot be compared keep the first amount.
5. A text entry becomes one item marked `NeedsReview`. A note adds nothing.

Lists have full CRUD: create, rename, delete, add item, update item, delete item, toggle, clear checked. Household members with `CanEditShoppingList` may write to a household list.

`ShoppingAmounts` in Domain holds the one rule for amounts. The API stores a typed weight in `g`, `kg`, `lb` or `oz` as grams, so the item gets a price. Any other unit keeps the amount and the unit as typed. An edit from a weight to another unit clears the old grams. Each item comes with `amountText` ("850 g", "1.4 kg", or ounces and pounds in a `US-` region) and, when it needs a check, `reviewReason` in words. `ShoppingItemFoods` links an item added by hand to a catalogue food or one of the person's foods of the same name. The item then gets a weight and a price, and `AddedByHand` marks it. A rename links the item again.

An update from the plan (`ReplaceListId`) replaces the plan's lines. An item that is still on the list keeps its tick. An item added by hand stays, unless the plan now brings the same item. Every change to an entry, a prep session or the plan's dates sets `MealPlan.EntriesChangedAt`. The list reports `planChangedSince` when that time is after `GeneratedAt`, and `remainingCost`, the priced cost of the items not ticked yet. The plan detail carries `shoppingListId`, the newest list made from it, so the plan page opens that list and does not make a second one.

A list made from a plan follows the plan's budget (`budgetFromPlan`) until it gets one of its own or none (`ShoppingBudgetRequest`: `amount`, `currency`, `fromPlan`). `ShoppingMoney` in Domain counts the list: a line with a paid price counts at what was paid, a line marked `haveAtHome` costs nothing, a ticked line without a price counts at its expected cost, and the rest is still to buy. The list carries `paidTotal`, `remainingCostToBuy`, `expectedTotal`, `budgetLeft` and `overBudget`. Creating a plan or applying a template makes its list in the same request unless `makeShoppingList` is false; a plan without entries gets none. An update from the plan keeps ticks, at-home marks and paid prices.

`PUT /api/ShoppingLists/items/{itemId}/paid` records what was paid for the whole line and ticks it. When the line is a catalogue food with a known amount, the price is also kept in `food_purchases` as that person's own, and it comes before every other price in their next plans and lists. `DELETE` on the same route takes both back. Clearing the ticked items keeps the lines that have a paid price, so the list's total stays true.

### Diary link

`FoodDiaryEntry.PlanEntryId` (nullable) records that a diary row came from a plan entry. Adherence for a day is the share of entries with a diary row. Logging a plan entry uses the existing diary commands. A household plan may log a household recipe.

`PUT /api/Meals/{id}` (`UpdateMealEntryRequest`: `amountGrams`, `servings`, `mealType`, `entryDate`) changes a logged row. `DiaryEntryScaling` in Domain scales the row's nutrition by the new amount over the old one: grams for a row logged by weight, servings for a row logged in servings. A row logged in one unit refuses a change in the other. A new meal or day moves every row of a logged recipe together. MCP has the legacy tool `update_meal` and the task tool `edit_food_log` (kind `food`). On the web, **Today** has an edit button on each row, an **Add** button on each meal, and **Log all** on each slot of today's plan.

### Trainer drafts

`TrainerClientRelationship` gets `CanPlanMeals`. The client controls it like the other grants. A coach with the grant creates a plan for the client with `Status = Draft` and `AuthoredByUserId` set. The client gets a notification, opens the plan, and accepts or declines. Accepting makes it `Active` and archives the current active plan of the client. The coach can edit a plan only while it is a draft.

### Templates

A template is a plan with `Kind = Template`. Administrators manage global templates under `/admin/meal-plans`. A coach manages their own under `/trainer/templates`. `ApplyTemplateCommand(templateId, startDate, householdId?)` copies entries, prep sessions and rules into a new personal plan. `ApplyTemplateForClientCommand(clientId, templateId, startDate)` makes the same copy as a coach's draft for a client. Global templates are visible to everyone. Templates of a coach are visible to the coach and, when applied, to the client.

### API (step 2, as built)

Request and response records live in `Mizan.Contracts/Planning`. Enumerations travel as names (`Kind`, `Status`, entry `Kind`, `MacroMode`, `PrepStyle`); slots are the diary's `MealTypes`.

| Route | Command or query |
| --- | --- |
| `GET /api/MealPlans?status=&page=&pageSize=` | `GetMealPlansQuery`: owned plans, household plans, drafts the viewer authored. Templates are not listed here. |
| `GET /api/MealPlans/rules/defaults?macroMode=&targetCalories=&targetProtein=&maxCarbs=&targetFat=` | `GetPlanTargetsQuery`: the signed-in person's effective targets for those rules (`PlanTargetsDto`). |
| `GET /api/MealPlans/day?date=` | `GetPlanDayQuery`: the active plan's day, today by default. `404 no_active_plan` when none covers the date. |
| `GET /api/MealPlans/templates`, `POST`, `PUT|DELETE /templates/{id}`, `POST /templates/{id}/apply` | `GetTemplatesQuery`, `CreateTemplateCommand`, `UpdateTemplateCommand`, `DeleteTemplateCommand`, `ApplyTemplateCommand`. |
| `GET|PUT|DELETE /api/MealPlans/{id}`, `POST /api/MealPlans` | `GetMealPlanByIdQuery`, `UpdateMealPlanCommand`, `DeleteMealPlanCommand`, `CreateMealPlanCommand`. |
| `POST /api/MealPlans/{id}/status`, `/accept`, `/decline` | `SetMealPlanStatusCommand`, `AcceptPlanCommand`, `DeclinePlanCommand`. |
| `POST /api/MealPlans/{id}/entries`, `PUT|DELETE /entries/{entryId}`, `POST /entries/{entryId}/log` | `AddPlanEntryCommand`, `UpdatePlanEntryCommand`, `RemovePlanEntryCommand`, `LogPlanEntryCommand`. |
| `POST /api/MealPlans/{id}/prep-sessions`, `PUT|DELETE /prep-sessions/{sessionId}` | `AddPrepSessionCommand`, `UpdatePrepSessionCommand`, `RemovePrepSessionCommand`. |
| `POST /api/MealPlans/{id}/shopping-list` | `GenerateShoppingListCommand`, creating a list or replacing one's items. |
| `POST /api/Trainers/clients/{clientId}/meal-plans` | `CreatePlanForClientCommand`: a draft for a client who granted `canPlanMeals`. |
| `POST /api/Trainers/clients/{clientId}/meal-plans/from-template` | `ApplyTemplateForClientCommand`: the same draft, copied from a template the coach can read (their own or a global one). |
| `GET /api/MealPlans/budget-check`, `GET /api/MealPlans/{id}/swaps` | `GetBudgetCheckQuery`, `GetPlanSwapsQuery` ([budget](#budget)). |
| `GET /api/ShoppingLists`, `GET|PUT|DELETE /{id}`, `POST`, `POST /{id}/items`, `PUT|DELETE /items/{itemId}`, `PATCH /items/{itemId}/toggle`, `PUT|DELETE /items/{itemId}/paid`, `POST /{id}/clear-checked` | The shopping list commands and queries in `Application/Planning`. |

Where the implementation settled details the design left open:

- Entries on a create or a template carry `prepSessionIndex` into the request's `prepSessions`; on add or update they carry `prepSessionId`. Templates reuse the entry and prep session routes with the template's id.
- A plan's owner and the members of its household edit it. A coach edits a draft only while it is a draft, and the client cannot change a draft until accepting it. `canEdit` on the plan says which applies to the viewer.
- A person follows one personal plan at a time (`PlanAccess.ActivateAsync`): whenever a personal plan becomes active, by creating it, setting it active, accepting a draft or applying a template, the owner's other active personal plan is archived. A generated or coach-authored plan starts as a draft and archives nothing until it is accepted. Household plans are never archived that way. Today's plan prefers the viewer's own plan over a household plan, then the most recently changed.
- Each day and each of its slots carry `totals`, summed by `PlanNutrition.Sum`, so no surface adds entries up.
- `logged` is the viewer's own diary: a row with the entry's `PlanEntryId` on the entry's date. Logging a day more than a day away from today fills the diary but does not move the streak.
- A household plan may log a recipe shared in that household; a coach's draft may log the coach's own recipe.
- Cost fields are filled by the prices step; see below.
- Only administrators and coaches keep templates; a global one needs the admin role.
- `PlanStatus.Active` is the enumeration's first member because it is the column's database default; a value equal to the CLR default is left out of an insert.

## Prices

### Data (API owns the schema)

| Table | Fields |
| --- | --- |
| `price_regions` | `Code` (`ET-AA` for Addis Ababa, `US-SGF` for Springfield, Missouri), `Name`, `Currency`, `Enabled`. |
| `price_sources` | `Name`, `Kind` (`Manual`, `Scraper`, `Report`), `Url`, `RegionCode`, `Enabled`, `Schedule` (cron), `LastRunAt`, `LastStatus`, `LastError`, and what the last run did: `LastObservations`, `LastStored`, `LastQueued`, `LastIgnored`. |
| `price_source_aliases` | `SourceId`, `ProductName` (as the source writes it), `FoodId`, `Quantity`, `Unit`, the last price seen, `AutoMatchedAt`. What a shop's product is. A product that is plainly one food is matched by code ([matching](#matching)); the rest wait for an administrator. |
| `food_prices` | `FoodId`, `RegionCode`, `SourceId`, `Price`, `Quantity`, `Unit` (`g`, `kg`, `ml`, `l`, `piece`, `lb`, `oz`, `gal`, `fl oz`, `dozen`), `IsPack` (the price is for one whole pack of `Quantity` `Unit`, as a shop sells it), `AliasId` (the match that stored it), `ObservedAt`, `Confidence` (`Observed`, `Reported`, `Estimated`), `ReportedByUserId`. |
| `price_reports` | `FoodId`, `RegionCode`, `SuggestedPrice`, `Quantity`, `Unit`, `Note`, `Status` (`Open`, `Accepted`, `Rejected`), `UserId`, `ResolvedByUserId`. |

| `food_purchases` | `UserId`, `FoodId`, `RegionCode`, `Price`, `Quantity`, `Unit`, `PricePerKg`, `ShoppingListItemId`, `PaidAt`. What one person paid. It prices that person's plans only. Administrators see how many people paid for a food and the middle price per kg, never a name or a single amount. |

`UserProfile` gets `PriceRegionCode` (default `ET-AA`). Currency comes from the region.

`PriceBook` in Domain picks the price for a food and region. A price the person paid themselves comes first (`Paid`). Otherwise it takes the newest `Observed` price, else the newest `Reported`, else the newest `Estimated`. Where the newest is a shop product, the shop may sell the food under several brands: of those seen the same day, the one in the middle per gram stands (of two, the cheaper). A price not estimated and older than 120 days is out of date: it still costs a plan, is marked wherever it shows, and the food returns to **Needs a price**. It returns price per gram, using `Food.ServingSize` for `piece` and twelve servings for `dozen`. `PlanCostCalculator` multiplies the aggregated grams by price per gram, sums per day and per week, and lists unpriced items. The total is shown with its confidence and the share of items that are priced.

#### Matching

Accepting a match stores the product's last seen price at once, so the food is priced without waiting for the next run. `PriceMatcher` keeps the two in step: correcting a match corrects the prices it stored, and undoing or ignoring it removes them. The answer says what happened to the price: `saved`, `needs_size`, `no_price_seen` or `other_currency`.

`ProductMatch` in Domain matches a product without a person when all of these hold: its name without the package size is the food's name, or `KnownProducts` lists it (the BLS survey's item names); no other food could be meant; the size is known; and the price is within four times of the one in force. Anything less waits with the foods it could be. The size in a name is left out wherever it is written, and so is an Ethiopic name beside a Latin one. A suggestion is never offered for a toiletry or a cleaning product, and a food must share the words that say what the product was made into: "rice spices" is not rice. Only survey names no shop would write are in `KnownProducts`. Automatic matching runs when observations arrive and once after a migration, can be switched off with `Prices.AutoMatch`, and each match can be undone. An undone match is not made again by code.

#### Packs

A food is often sold only in packs: a 1 kg bag, a dozen eggs, a gallon of milk. When the price in force is for a pack (`IsPack`), `PriceBook` gives the quote `PackGrams` (the grams `Quantity` `Unit` stands for) and `PackPrice` (the quoted price). `PackCost` in Domain then costs each shopping line two ways: `Cost`, what the grams used cost, and `CostToBuy`, `ceil(grams / PackGrams)` whole packs at `PackPrice`. A line with no pack size is costed at the exact grams for both and says so with `costBasis: "amount"`; a pack line says `costBasis: "pack"` and carries `packs`, `packGrams` and `packPrice`. Budgets, day costs and entry costs stay on the amount used, so a plan is never over budget for a part pack it buys once; the list and the plan total also give what the shopping costs.

Where the unit comes from: the Arada Mart scraper marks every listing a pack (a product page is one product as it is sold). The BLS source marks the items the survey prices as a container (eggs by the dozen, milk and ice cream by the gallon, yoghurt and strawberries by the cup or box, butter by the pound pack); a price per pound is a rate. Manual prices, estimates and accepted reports are rates.

### Service

`prices/` at the repository root holds `Mizan.Prices`, a .NET worker like `Mizan.Telegram`. It has no database access. It calls the API with the service key in `X-Api-Key` and impersonates nobody. The wire records are in `backend/Mizan.Contracts/Prices/PriceContracts.cs`:

- `GET /api/internal/prices/sources` returns the enabled sources as `PriceSourceDto` (`id`, `name`, `kind`, `url`, `scraperKey`, `regionCode`, `currency`, `schedule`, `lastRunAt`, `ignoreRobots`).
- `POST /api/internal/prices/observations` takes a `PriceObservationBatch` (`sourceId`, up to 100 `PriceObservation`s: `productName`, `productKey`, `price`, `currency`, `quantity`, `unit`, `observedAt`, `url`, `pack`) and answers a `PriceObservationReceipt` (`stored`, `queued`, `ignored`). The API resolves aliases, writes `food_prices`, and queues unknown product names for review.
- `POST /api/internal/prices/sources/{id}/runs` takes a `PriceSourceRunResult` (`status` `succeeded`, `failed` or `skipped`, `error`, `observations`, `finishedAt`). The API sets `LastRunAt`, `LastStatus` and `LastError` from it.

#### Prices worker

`ScrapeScheduler` ticks every minute, reads the sources, and runs each `Scraper` source whose cron `Schedule` (five fields, UTC, Cronos) has an occurrence after `LastRunAt`, or that has never run. `SourceRunner` takes the Redis lock `prices:run:{sourceId}` (`SET NX`, one hour) first, so two worker instances never scrape the same source together; when the lock is held it records a `skipped` run. It streams observations to the API in chunks of 100 as they arrive and ends with the run result, including the error message when a run fails. One failing source never stops the others. `POST /run/{sourceId}` on the worker, guarded by the same `X-Api-Key`, starts a run without waiting for cron; the API's **Run now** action calls it and the result arrives as an ordinary run record. `GET /health` reports `{ status, configured, sources }` where `sources` lists the registered scraper keys.

Each scraper implements `IPriceScraper` (`Key`, `ScrapeAsync`) and receives a `ScrapeContext`, which owns the manners: it fetches `robots.txt` once per host and honours `Disallow` for `*` and for our user agent and `Crawl-delay`, spaces requests to one host by the `Prices.RequestDelayMs` runtime setting (default one second), sends the `Prices.UserAgent` setting as its `User-Agent` (`MizanPriceBot/1.0 (+https://mizan.zaftech.co; prices@zaftech.co)`), gives up after 30 seconds, and caps a run at `Prices.MaxProductsPerRun` pages (default 500, newest sitemap entries first). A source with **Ignore robots.txt** on skips that file and keeps the other rules. It is for an API published for programs; the migration sets it for the BLS source, whose host refuses all crawlers by that file. Scrapers parse; they hold no politeness and no pricing rules. `prices/README.md` has the configuration and the steps for adding a scraper.

Targets probed on 2026-10-22 from Addis Ababa. Check the terms of a site before you enable it.

| Source | Finding | Status |
| --- | --- | --- |
| aradamart.net | Wix store. `robots.txt` allows everything except `?lightbox=`. `store-products-sitemap.xml` lists about 357 product pages, each with a server-rendered JSON-LD `Product` (name, SKU, price in ETB, availability) and `product:price:*` metas. | Scraper `aradamart` ships. Quantity and unit are read from the end of the name (`1kg`, `500g`, `330ml`, `5l`, `10pc`); aliases supply the rest. Out-of-stock pages with a price are observations too. |
| asbeza.net | Ecwid storefront rendered in the browser; the HTML carries no prices. | Needs a headless browser. Not now. |
| numbeo.com | Answers 403 to non-browser clients. | No scraper. Enter the staples by hand as `Estimated` manual prices. |
| ecx.com.et | Unreachable during the probe. | Retry later. |
| api.bls.gov (Springfield, Missouri) | The Bureau of Labor Statistics publishes monthly average retail prices for about 40 staples, in dollars per pound, gallon or dozen. Springfield has no series of its own, so the source reads the Midwest urban average (`APU0200` series), and the US city average (`APU0000`) where the Midwest has no figure or stopped more than 120 days before it. The public API v1 needs no key and allows 25 series a request and 25 requests a day. | Scraper `bls` ships. The migration seeds the source for `US-SGF`, run on the 20th of each month. Each item carries the newest month as one observation. Map the product names to catalogue foods once in the review queue, and later runs store prices. |
| beU, Zmall | App only. | Manual prices only. |

Administrators manage regions, sources, aliases, the review queue, and manual prices under `/admin/prices`. A user reports a wrong price from the food page. The report creates a notification for administrators. Accepting a report writes a `Reported` price.

### Where prices show

- The food page (`/ingredients/[slug]`) shows the price for the user's region as the API quotes it: the listed price and amount, the price per kg, the confidence (Estimated reads as a rough guess), the source and the date. **Report a wrong price** opens a dialog (price, quantity, unit, note).
- The plan page says once what the plan costs. Without a budget, a facts strip shows the weekly cost, the share priced and the confidence. A plan shorter than seven days leads with what its days cost and names the week as a projection (`weeklyCostIsProjected`; `PlanCostWords` says it the same way in MCP and Telegram). A plan with entries and no priced item says that nothing in it has a price in the region. With one, a bar shows spent, budget and left with the same note, and stays in view in the editor. Over budget, a tick marks the budget, only the part past it is red, and **Cheaper swaps** follows with the saving on each (folded in the Mini App, where today's meals come first). Each day shows its cost, against `DailyBudget` and marked when the API says it is over, and the unpriced items are listed below the plan.
- The shopping list shows a cost after each item's amount, then **To buy**, **Paid** and **In all** with the confidence and the count without a price, and the budget bar when it has a budget.
- The region is chosen under Prices on `/profile/settings`. When the API sends a null cost, the page says so in words and shows no zero. A food without a price carries `unpricedReason`. The web does no price arithmetic: `formatMoney` in `lib/prices/format.ts` only formats the API's numbers.
- One money format everywhere: the currency code, a space, then the amount with thousands separators and two decimals, as in `ETB 1,245.50`. `formatMoney` writes it on the web and `Money.Format` in Domain writes it in violation messages, plan names, prompts, the assistant's tool text, notifications and Telegram.

### API (step 3, as built)

Records live in `Mizan.Contracts/Prices`; handlers in `Application/Prices`. `PriceBookReader` resolves the viewer's region (their `PriceRegionCode` when enabled, else `ET-AA`) and loads the newest rows per food and confidence for `PriceBook`.

| Route | Command or query |
| --- | --- |
| `GET /api/internal/prices/sources`, `POST /observations`, `POST /sources/{id}/runs` | `GetWorkerPriceSourcesQuery`, `RecordPriceObservationsCommand`, `RecordPriceSourceRunCommand`. Policy `PricesWorker` (`AuthPolicies.PricesWorker`): the worker's key, or the shared key while the worker has none, with no `X-Impersonate-User`. |
| `GET /api/Foods/{id}/price` | `GetFoodPriceQuery`. `priced: false` and null price fields when the region has none. |
| `POST /api/Foods/{id}/price-reports` | `CreatePriceReportCommand`. Records the shown price, notifies every administrator (`price_report`, opening `/admin/prices?view=reports`). Takes `Idempotency-Key`. |
| `GET /api/Prices/regions`; `PUT /api/Users/me` with `priceRegionCode` | `GetPriceRegionsQuery`; `UpdateUserCommand` refuses a region that is missing or disabled. `GET /api/Users/me` returns the region. |
| `GET|POST /api/admin/prices/regions`, `PUT /regions/{code}` | `GetPriceRegionsQuery`, `CreatePriceRegionCommand`, `UpdatePriceRegionCommand`. |
| `GET|POST /api/admin/prices/sources`, `PUT|DELETE /sources/{id}`, `POST /sources/{id}/run` | `GetPriceSourcesQuery`, `SavePriceSourceCommand`, `DeletePriceSourceCommand`, `RunPriceSourceCommand`. Run now calls the worker at `Prices:WorkerUrl` and answers 202; 409 when that is unset, 502 when the worker does not answer. |
| `GET /api/admin/prices/overview`, `GET /unpriced?regionCode=&includeEstimates=&search=` | `GetPriceOverviewQuery`: the worker's state, each region's cover, products waiting, sources ready to add. `GetUnpricedFoodsQuery`: foods that plans and lists use with no price, only an estimate or an out-of-date price, each with what would fix it. |
| `GET /api/admin/prices/aliases?status=&sourceId=&search=`, `PUT /aliases/{id}`, `POST /aliases/{id}/undo` | `GetPriceAliasesQuery` (`status` `waiting`, `matched`, `auto` or `ignored`), `UpdatePriceAliasCommand`, `UndoPriceMatchCommand`. A waiting product carries its suggestion and the other foods it could be. |
| `POST /api/admin/prices/aliases/accept-clear` | `AcceptClearPriceMatchesCommand`: matches every waiting product that is plainly one food, whatever `Prices.AutoMatch` says. |
| `POST /api/admin/prices/aliases/accept-suggestions` | `AcceptPriceAliasSuggestionsCommand` (body `{aliasIds}`, at most 200): maps each product to its suggestion, worked out again on the server; returns `accepted` and `skipped` (`not_found`, `already_reviewed`, `no_suggestion`). |
| `POST /api/admin/prices/import-starter-foods` | `ImportStarterFoodsCommand`: adds the starter foods to the shared catalogue; returns `created`, `existing`, `createdNames`. |
| `GET|POST /api/admin/prices/prices`, `DELETE /prices/{id}`, `POST /seed-staples` | `GetFoodPricesQuery` (`inForce` marks the price people see), `DeleteFoodPriceCommand`; `CreateManualPriceCommand` (Estimated or Observed, under the region's `Manual` source, created on first use); `SeedStaplePricesCommand`. |
| `GET /api/admin/prices/reports?status=`, `POST /reports/{id}/accept|reject` | `GetPriceReportsQuery`, `ResolvePriceReportCommand`. Accepting writes a `Reported` price under the region's `User reports` source; the reporter is notified either way. |

Where the implementation settled details the design left open:

- An observation finds its alias by `productKey`, then by `productName`. The alias's quantity and unit win over the listing's. A mapped alias without a usable quantity, and an unknown product, are queued; an ignored alias or a price in another currency is ignored. Every sighting updates `lastSeen*`.
- Costing runs `ShoppingAggregator` then `PlanCostCalculator` (`PlanCosting` in Domain) over the whole plan, each day and each entry, so the plan and its list agree. `weeklyCost` is the total over `durationDays` times seven. `overBudget` is null without a budget or when the budget is in another currency. A day or entry with nothing priced has a null cost.
- `GET /api/MealPlans/{id}` adds `currency`, `totalCost`, `weeklyCost`, `overBudget`, `costCoverage`, `costConfidence` (the lowest used) and `unpricedItems`. The plan day adds `currency` and `overBudget`, true when the day's cost is over `DailyBudget` (null without one, without a cost, or in another currency). A shopping list adds `currency`, `totalCost`, `totalCostToBuy`, `remainingCost`, `remainingCostToBuy`, `costCoverage`, `costConfidence`, `unpricedCount`, and per item `cost`, `costToBuy`, `costBasis`, `packs`, `packGrams`, `packPrice`, `costConfidence`, `unpricedReason` ([packs](#packs)). The plan detail adds `totalCostToBuy`; a generated draft's cost table adds `totalToBuy` and the same per-line pack fields. These reads carry the `prices` cache tag, cleared by every price write, and the viewer's `price-region` tag, cleared when they switch.
- `StarterFoods` holds about 40 shared foods per 100 g: generic foods with USDA SR Legacy values (stored verified) and Ethiopian staples (injera, berbere, niter kibbeh, ayib, shiro, misir wat, gomen, doro wat, kitfo, tibs, kolo) with estimated values (stored unverified, for an administrator to correct). Their ids are `md5('mizan-food:' || name)::uuid`, as `CatalogSeed` derives exercise ids. An import skips a food whose id exists or whose name a shared food already has. The migration step (`--migrate`, and development startup) runs the same import (`StarterFoodImport`) when the catalogue has no shared food, so a fresh deployment starts with them; a failure there is logged and does not stop the deploy. The names match `AddisAbabaStaplePrices`, so the staples can be seeded straight after. A food named dry or raw holds dry or raw values; its cooked form is a food of its own. The `OneOfEach` migration merged the raw twins of the starter foods and moved cooked values off raw names, so an import skips a food that has a raw twin (`ProductMatch.RawName`).
- Review queue suggestions: `PackageSize` in Domain reads the size anywhere in the product name (`500gm`, `1kg`, `1L`, `6pc`, `6 x 500ml`), with the worker's unit spellings; the rest of the name is matched to a shared food by `FoodNameMatch`, as the planner resolves names. A suggestion that is not a clear match ([matching](#matching)) is only a suggestion until accepted.
- There is no seed at migration time: the catalogue foods do not exist then. `POST /api/admin/prices/seed-staples` writes the 33 Addis Ababa staples in `AddisAbabaStaplePrices` as `Estimated` ETB prices for the catalogue foods whose names match, skips foods that already have an estimate, and returns the names it could not match.
- MCP: `get_food_price`, `report_food_price` (nutrition scopes) and `admin_get_price_overview`, `admin_list_unpriced_foods`, `admin_list_food_prices`, `admin_delete_food_price`, `admin_list_price_sources`, `admin_run_price_source`, `admin_list_price_review_queue`, `admin_update_price_alias`, `admin_undo_price_match`, `admin_accept_clear_price_matches`, `admin_accept_price_alias_suggestions`, `admin_import_starter_foods`, `admin_add_manual_price`, `admin_list_price_reports`, `admin_resolve_price_report`. Telegram: `PlanCostText` formats the cost lines for `/plan` and `/shop`; `/shop` shows the packs to buy on a pack line and, when whole packs cost more, the list total to buy beside what is used, then what was paid and what is left of the budget.

## AI planning

`GenerateMealPlanCommand` is one metered command, refused with `403 feature_disabled` on every surface when the `planning.generate` flag is off for the person's household ([administration](ADMIN.md#feature-flags)). Inputs: rules, `People`, `DurationDays`, `StartDate`, a free-text preference, and an optional list of budget ceilings. Without `StartDate`, the plan starts tomorrow in the person's time zone, so Telegram's `/planme` sends no date. `HoldToGoal` holds a request with no macro mode and no calorie or protein target to the goal. The goal's calories and protein become the draft's typed targets. Code then checks, scales and repairs the draft against them. The goal reaches the draft only when the person lets the assistant read their nutrition. On the web, the draft form offers **Follow my goal** (the default) and typed targets. Steps:

1. Build the context through `IDataAccessPolicy`. It holds the goal, the recipes of the user, the catalogue foods that match the allow list or the preference text, and the price book, as a price per 100 g next to the nutrition per 100 g. Each recipe line carries its cost per serving (`at least` with the priced share when some ingredients have no price, `no price` when none do).
2. Call the provider with the `meal_plan_v1` schema. The schema has days, entries, and prep sessions. An entry has slot, kind, food name or recipe id, grams or servings, and note.
3. Resolve food names to catalogue foods by exact name, then by search. An unresolved name becomes a text entry marked for review.
4. Refuse a draft with a day that has no food or recipe entry (`DraftFoodCoverage`): `422 plan_needs_foods` names the empty days and the missing foods, and nothing is saved. With no recipes and no usable foods at all, this refusal comes before the call.
5. Run `PlanRuleCheck` and `PlanCostCalculator`, and check variety (`DraftVariety`): from three days on, a food or recipe at one meal on more than a third of the days (at least two, half with batch prep) is a finding for the repair call. Variety is asked of a draft only; it is not a plan rule, so it is never a violation and a plan a person writes may repeat what it likes. What still repeats after the repairs is named in the note.
6. Repair in code first: a day over its calorie target has every portion scaled down to it (`PortionScaling`, never below half, grams to 5 g, servings to a quarter). The scaled draft is kept when it has fewer problems, or the same problems at a lower cost. Then, when the draft is over its weekly budget, `BudgetRepair` (Domain) takes the costliest lines first: a line is swapped for the cheapest offered food of the same dominant macro, or the cheapest fully priced saved recipe, at the same calories, or, with a calorie target, its portion is cut, as long as no day falls out of its calorie, protein or carb targets. It stops once the draft is within budget. A swapped entry's note says what it replaced. The repaired draft is kept when it is better. These repairs make no provider call.
7. Repair with the model up to twice. Each repair is its own metered call on the planning line, reserved and settled through `IAiQuotaService` whether it succeeds or fails. It repeats the conversation and adds the checks' findings and code's totals by day (calories, macros, cost and a running cost total, and the week's cost against the budget). Drafts compare by empty days, then violations, then unknown foods, then repeated meals. A repair that does not improve the draft ends the repairs; the better draft is kept, and a refused or failed repair keeps the draft so far.
8. Save the plan as `Draft`, even when it still breaks a rule. Return the plan, the violations, the cost table, `unmet` and `note`. One draft per budget ceiling.

`unmet` and `note` come from `DraftSummary` in Domain, never from the model: each rule the draft does not meet is one line with the amount and the target (`Budget not met: ETB 3,529.00 a week against ETB 1,500.00.`, `Day 3: 2600 kcal is over the 2000 kcal target.`), and the note counts them and names the days code scaled and counts the lines code swapped or cut for the budget. A budget still not met says why: the least the targets cost at the cheapest offered calorie or protein, when that floor is above the budget (`Meeting the 2100 kcal target with the priced foods and your recipes costs at least ETB 1,700.00 a week.`), and the two lines that cost most a week. The web draft shows them under **Not met**, Telegram `/planme` under **Not met**, and the chat tool result reads them back to the model.

The person confirms a draft to make it `Active`. Chat turns edit a draft through the entry commands. The model never writes nutrition or prices into the plan. Code computes both.

Quota: a `Planning` allowance line, separate from personal chat, so a Free account gets one plan a day. See the metering table in [AI](AI.md).

Typed cards: `AiChatTurnDto.Cards[]` carries `{ type, data }` with `type` in `plan_preview`, `day_plan`, `cost_table`, `shopping_list`. The API validates each card against its schema. The web renders a fixed component per type. Telegram renders text and a keyboard. The MCP App `meal-plan` renders the same data. No model-written markup is rendered anywhere.

Chat tools, all task tools through existing commands ([AI](AI.md#planning-tools-and-typed-cards)): `plan_meals` `generate`, `get_meal_plan` `day`, `budget_check` and `swaps`, `edit_meal_plan`, `delete` `plan_entry`, `get_shopping_list` and `update_shopping_list`. Planning tools use `DataAxis.Planning`. Consent for planning follows the nutrition write flag. MCP grants map `DataAxis.Planning` to `planning:read` and `planning:write`.

### API (step 4, as built)

| Route or surface | What it does |
| --- | --- |
| `POST /api/MealPlans/generate` | `GenerateMealPlanCommand` with `GenerateMealPlanRequest` (`Mizan.Contracts/Planning/PlanGenerationContracts.cs`). Answers `GenerateMealPlanResult`: `drafts` (each the plan detail, `budgetCeiling`, `violations`, `cost`, `unresolved`, `unmet`, `note`) and `skipped`. 429 `ai_quota_exceeded` when the planning line is spent, 503 `ai_unavailable` when the provider fails or breaks the schema. |
| `POST /api/MealPlans/{id}/accept`, `/decline` | Also decide a generated draft: accept makes it active and archives the owner's other active plan; decline archives it. |
| `GET /api/MealPlans/day?planId=&date=` | The day of a named plan, drafts included; the date defaults to its first day. `404 no_plan_day` outside it. |
| `GET /api/MealPlans`, `/{id}` | Plans carry `generatedFrom` (prompt key and version, model, budget ceiling, currency) when the assistant drafted them. |
| Chat | The six planning tools; turns carry typed `cards`. See [AI](AI.md#planning-tools-and-typed-cards). |
| MCP | `generate_meal_plan` (scope `planning:write`, may run as a task); `list_meal_plans` takes `status`; the `plan_my_week` prompt drafts through it. |
| Telegram | `/planme <words>` drafts a week from tomorrow and replies with the summary and **Confirm** (`pm:ok:{id}`) / **Discard** (`pm:no:{id}`). |

Settled details:

- Each budget ceiling is one draft named with its budget. With no ceiling, one draft is made against `Rules.WeeklyBudget`, in the rules' currency or the price region's.
- `dailyBudget` on the request (or `Rules.DailyBudget`) applies to every draft, in the same currency as the ceilings. The prompt names it, and `PlanRuleCheck` marks each day of the draft over it as it checks the week against the weekly one. MCP `generate_meal_plan` and the chat tool take `dailyBudget`; the `/plan` card's cost line says when the day is over it.
- A generated plan runs 1 to 14 days. A day keeps at most ten entries; grams are capped at 2,000 and servings at 0.25 to 20.
- The draft's cost is in the person's price region (`ET-AA` by default). The weekly figure is checked against the budget only when the currencies agree. `PlanReadModel` costs every plan read, so `GET /api/MealPlans/{id}` of a saved draft returns the same `weeklyCost`, `overBudget`, coverage and day costs as the generate response.
- The assistant's update and remove tools carry `DraftOnly`, so they cannot change a plan the person follows.

## Surfaces

### Web

Pages follow [DESIGN](../DESIGN.md): `log-page`, `facts-strip`, `ledger-row`, one empty-state sentence, one filled action.

| Route | Content |
| --- | --- |
| `/meal-plan` | Active plan first, then drafts and past plans. A draft from a coach or the assistant shows **Accept** and **Decline**; the assistant's says "Drafted by the assistant" (`generatedFrom`). |
| `/meal-plan/[slug]` | Day tabs, entries per slot, nutrition per day against targets, violations, cost. **Log** on each entry. **Make shopping list**. A generated draft is labelled and can be accepted or declined. |
| `/meal-plan/[slug]/edit` | People, budget, rules, entries, prep sessions, the budget bar and cheaper swaps. |
| `/meal-plan/new` | Start, days, people and an optional budget with its check ([budget](#budget)), then from a template or empty; a coach sends the same form as a draft from `/trainer/clients/[slug]/plan`, from their own templates, a global one, or empty. **Draft with the assistant** calls the generate route and previews the draft, which the person keeps (opens it) or discards (declines it, so it moves to past plans). A `422 plan_needs_foods` replaces the form with [PlanRefusal](../frontend/components/planning/PlanRefusal.tsx): the API's sentence, the empty days and missing foods, three ways forward (**Add foods** to `/ingredients`, **Loosen the rules** back to the same form, **Build the plan by hand** at `#manual-plan`) and the request as typed. |
| `/shopping-lists/[slug]` | Items by category or prep session, add, edit, delete, toggle, clear checked. **Tick what is at home** marks what needs no buying. **Paid** on a ticked item takes what it cost. Cost, budget and what is left. |
| `/today` | The plan entries for today with **Log**, when an active plan covers today. |
| `/trainer/clients/[slug]/plan` | Draft for a client when the client granted meal planning; the client grants it on `/trainers/my-trainer`. |
| `/admin/meal-plans`, `/admin/meal-plans/[slug]` | Global templates: count and entries in the facts strip, the list (each row opens the plan editor, **Delete** asks first), and **New template** (name, length, description, rules), which opens the new template in the editor. The editor is the plan editor without a start date: rules, entries, prep sessions. |
| `/trainer/templates`, `/trainer/templates/[slug]` | A coach's own templates, the same list and editor. Linked from the trainer dashboard. |
| `/admin/prices` | One view at a time (`?view=`). **Needs a price** (the default): foods in use without a price, or with only an estimate, each with one-press fixes: a shop's product, what people paid, or a typed price. `match`: products waiting, matched by Mizan (**Undo**), matched and ignored; **Accept the clear matches**. `book`: stored prices, new, delete, starter foods and staples. `sources`: regions, sources, **Run now** (disabled with the reason when no worker answers), what the last run did, sources ready to add. `reports`: accept, reject. |
| `/ingredients/[slug]`, `/profile/settings` | The food price and its report; the price region. |

Global templates are managed on `/admin/meal-plans` and through the admin MCP tools; a coach manages their own on `/trainer/templates` and through the coach's MCP tools.

All API calls go through `lib/api/*` modules typed from `types/api.generated.ts`. Pages do not declare their own response types. Every plan, shopping list and price write sends an `Idempotency-Key`, so `IdempotencyMiddleware` replays a retry instead of running it twice; the Playwright fixture reports a planning or price write without one as unhandled.

### MCP

Tools: `list_meal_plans`, `get_meal_plan`, `get_plan_day`, `get_plan_targets`, `create_meal_plan`, `update_meal_plan`, `delete_meal_plan`, `add_plan_entry`, `update_plan_entry`, `remove_plan_entry`, `check_budget`, `list_plan_swaps`, `generate_shopping_list`, `log_plan_entry`, `list_templates`, `apply_template`, `generate_meal_plan`, and the shopping list CRUD with `pay_shopping_list_item` and `clear_shopping_list_item_paid`. The task tools carry the same: `get_meal_plan` views `budget_check` and `swaps`, `plan_meals` with `people`, `weeklyBudget` and `dailyBudget`, `update_shopping_list` actions `set_budget` and `paid`. Everything a person can create or edit here, an agent can read back and change. Entry tools take the entry id and say so. Admin tools manage global templates and prices. Trainer tools under `trainer:write` draft for a client (`create_plan_for_client`, `apply_template_for_client`) and keep the coach's own templates (`create_template`, `update_template`, `delete_template`).

The MCP App `meal-plan` renders `get_meal_plan` and `get_plan_day`. It calls `log_plan_entry` and `generate_shopping_list` through the host. The prompt `plan_my_week` builds a plan through `create_meal_plan` and `add_plan_entry` (and `generate_meal_plan` from step 4); `grocery_run` calls `generate_shopping_list`. Neither asks the model to aggregate.

### Telegram

| Input | Behavior |
| --- | --- |
| `/plan` or `/plan tomorrow` | The entries of the day with one **Log** button per entry (`pe:{entryId}`), **Open** button to the Mini App. Violations and the eating window at the end. |
| `/shop` | The newest list, ten items per page, one toggle button per item (`sh:{itemId}`), **Open** button to the Mini App. A tick or a page change edits the card in place (`editMessageText`). When Telegram refuses the edit, the bot sends a new card. |
| Mini App | `/tg` (home: today's totals, the next planned meal with **Log**, links to log a meal, the plan and the list; main button **Log a meal** to `/tg/log`), `/tg/plan?plan=&day=` (today's plan without `plan`) and `/tg/shopping-list?list=` (the newest list without `list`); both take a slug, and an older button's `planId=` or `listId=` still opens the record render `PlanDetail` and `ShoppingListView` without the shell after the session exchange. Telegram's main button carries **Make shopping list** and **Clear checked**. A refusal shows one sentence and one action. |
| Evening reminder | An outbox job at `EatingWindowEnd` minus 30 minutes in the person's zone, once a day: "Your window closes at 20:00. Today: 1,640 of 1,800 kcal." (the diary's calories against `TargetCalories`). Everyone who follows the plan that day gets one: the owner and, for a household plan, each member without an active personal plan of their own covering the day, each with their own zone and diary. In-app notification, push, and Telegram through the bot service for a person who turned on notifications in Telegram. See [Telegram](TELEGRAM.md#evening-reminder). |

Callback data stays under 64 bytes because it carries ids only.

Setting a budget, entering what was paid and swaps are not bot commands: **Open** leads to the Mini App, which has them, and `/shop` shows what they come to.

Templates are not managed in Telegram: building one needs the plan editor, so administrators and coaches use the web or MCP. A plan made from a template shows in `/plan` like any other.

### Telegram Mini App

The Mini App is the web app. Next.js serves `/tg`, `/tg/log`, `/tg/plan` and `/tg/shopping-list`; the plan and list pages render the same components as `/meal-plan/[slug]` and the shopping list without the shell. On open, the page sends `initData` to `POST /telegram/miniapp/session` on the bot service. The bot service verifies the HMAC with the bot token and checks that `auth_date` is within five minutes. It then calls `POST /api/Telegram/sessions` with the service key for the linked user. The API applies the sign-in and Pro checks and returns an ordinary session with a 24-hour sliding life, and the page receives the `mizan_session` cookie. A chat that is not linked gets the link page (`404 not_linked` with `linkUrl`). The `/help` reply, the `/plan` card, and the `/shop` card carry a `web_app` button. See [Telegram](TELEGRAM.md#mini-app) for the wire shapes.

## Tests

- One integration test per user story, through the API, against PostgreSQL. Name it for the story: `AClientAcceptsACoachsDraft_AndItBecomesTheActivePlan`.
- Domain rules (`PlanRuleCheck`, `ShoppingAggregator`, `PriceBook`, `PlanCostCalculator`) get unit tests with tables of cases.
- MCP tests cover scope gating and one call per tool through the stubbed backend. Telegram tests feed updates to the handler through the fake HTTP world.
- The Playwright fixture API is typed from `types/api.generated.ts` and serves plans, lists, and prices. Every meal plan test asserts that the fixture saw no unhandled call.
- A test lists every `/api/...` path the frontend calls and checks each against the OpenAPI document.
- Do not add a test that restates an implementation. Delete a test when its behavior is covered by a story test.

## Steps

1. **Cleanup.** One branch migration. Fix the defects listed in the pull request. Fail-safe audit redaction and the impersonation guard. Server-side scaling of AI proposals with `Idempotency-Key`. One copy of each badge. Remove the unused planning code. CI gains type check, format checks, OpenAPI drift check, and a pinned Bun.
2. **Planning core.** Entries, rules, prep sessions, today, log from plan, list generation and CRUD, templates, trainer drafts. Web, MCP, MCP App, Telegram `/plan` and `/shop`.
3. **Prices.** Tables and admin pages. `Mizan.Prices` with the Arada Mart scraper; the numbeo staples as manual `Estimated` prices. Reports, the food page, and costing on plans and lists.
4. **AI planning.** `GenerateMealPlanCommand`, drafts, budget ceilings, typed cards, planning quota line, chat tools, MCP and Telegram wiring.
5. **Mini App.** `/tg` routes, session exchange, `web_app` buttons, evening reminder.

## Deferred

- **Decision models** (TypeSafe Jev, Microsoft-Decision-1). They return calibrated probabilities for typed questions and could route Telegram free text, score plan adherence, or tag templates. Not now. Each job is deterministic code or a small structured-output call. A second provider also needs its own metered path. Revisit when Telegram routing cost or template tagging volume justifies it.
- **Generative UI** (Thesys OpenUI). Not now. The ledger design is fixed and the planning screens have a known shape. The MCP Apps are plain HTML. Typed cards rendered by fixed components give the same result without model-written markup.
