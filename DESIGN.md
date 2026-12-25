---
name: Mizan
description: A quiet, ruled interface for daily records.
colors:
  primary: "oklch(21.02% 0.007 78)"
  primary-hover: "oklch(33.75% 0.013 88)"
  teal: "oklch(49.28% 0.076 187)"
  teal-dark: "oklch(77.18% 0.097 186)"
  background: "oklch(98.5% 0.004 91)"
  background-dark: "oklch(17.2% 0.005 80)"
  foreground-dark: "oklch(95.53% 0.007 89)"
  card: "#ffffff"
  muted: "oklch(93.47% 0.013 87)"
  muted-foreground: "oklch(43.65% 0.012 82)"
  muted-foreground-dark: "oklch(76.46% 0.021 88)"
  border: "oklch(90.43% 0.013 87)"
  input: "oklch(86.16% 0.016 86)"
  border-dark: "oklch(29.97% 0.012 84)"
  destructive: "oklch(49.51% 0.142 31)"
  destructive-dark: "oklch(71.27% 0.13 30)"
  chart-carbs: "oklch(51.69% 0.1 74)"
  chart-carbs-dark: "oklch(74.56% 0.114 76)"
  chart-fat: "oklch(54% 0.126 39)"
  chart-fat-dark: "oklch(71% 0.118 46)"
typography:
  headline: { fontFamily: "Archivo, system-ui, sans-serif", fontSize: "34px", fontWeight: 600, lineHeight: 1.15, letterSpacing: "-0.022em" }
  title: { fontFamily: "Archivo, system-ui, sans-serif", fontSize: "20px", fontWeight: 600, lineHeight: 1.3 }
  body: { fontFamily: "Archivo, system-ui, sans-serif", fontSize: "14px", fontWeight: 400, lineHeight: "20px" }
  label: { fontFamily: "Archivo, system-ui, sans-serif", fontSize: "14px", fontWeight: 500, lineHeight: "20px" }
rounded:
  md: "3px"
spacing:
  "2": "8px"
  "3": "12px"
  "4": "16px"
  "5": "20px"
  "6": "24px"
  "8": "32px"
components:
  button-primary: { backgroundColor: "{colors.primary}", textColor: "{colors.background}", rounded: "{rounded.md}", padding: "12px 20px" }
  button-primary-hover: { backgroundColor: "{colors.primary-hover}" }
  button-secondary: { backgroundColor: "transparent", textColor: "{colors.primary-hover}", rounded: "{rounded.md}", padding: "12px 20px" }
  button-ghost: { backgroundColor: "transparent", textColor: "{colors.muted-foreground}", rounded: "{rounded.md}", padding: "12px 20px" }
  input: { backgroundColor: "{colors.card}", textColor: "{colors.primary}", rounded: "{rounded.md}", padding: "12px 16px" }
  card: { backgroundColor: "{colors.card}", rounded: "{rounded.md}" }
  navigation-link: { textColor: "{colors.muted-foreground}", rounded: "{rounded.md}", padding: "0 14px", height: "46px" }
---
# Design System: Mizan

## Overview

**Creative North Star: "Warm Precision Ledger" (Direction A, evolving "The daily ledger")**

A warm, restrained interface built from readable type, aligned data, and ruled surfaces. Hierarchy comes from weight, spacing, tonal surfaces (`--surface-inset`, `--teal-soft`), and contrast — never shadows or gradients.

Semantic role tokens live in [globals.css](frontend/app/globals.css): `--protein`, `--carbs`, `--fat`, `--surface-inset`, `--teal-soft`, and `--rule-strong`. All icons use `lucide-react` (RemixIcon is removed); navigable rows use `ChevronRight`. All dropdowns use the shared `<Select>` component (enforced by ESLint `no-restricted-syntax`). Charts are strictly single-axis with dashed target lines and 7-day rolling bodyweight averages. Workouts support an optional **Gym Focus** dark surface, explicit `Done` toggling (no hidden rep-decrement trap), segmented weight-scope controls, and a bottom-pinned rest timer bar with depleting progress.

Product context lives in [README.md](README.md). [The stylesheet](frontend/app/globals.css) is the implementation authority; keep these extracted tokens aligned with it.

**Key Characteristics:**

- One type family, tabular figures, and static line icons.
- Flat cream surfaces, near-black ink, and restrained teal interaction states.

## Colors

Primary actions use ink; teal identifies links, focus, and active states. Cream, white, and muted neutral surfaces establish grouping. Amber and clay distinguish data series; destructive red identifies errors and destructive actions.

Dark mode retains the same hierarchy with dark paper, lighter ink, teal, and data colors. Use the existing semantic CSS variables to inherit the theme.

## Typography

**The Single Family Rule.** Use Archivo for headings, body text, controls, and numbers. Weight and tracking create hierarchy.

The headline steps down to (30px) below the small breakpoint. Supporting copy uses (12–14px), with medium and semibold weights for labels and emphasis. Use tabular figures for comparable counts, quantities, and measurements.

## Layout

Spacing follows the recorded steps, with thin rules separating repeated records. Content containers remain fluid within the shell's maximum width (1240px); log views use a narrower maximum (1060px).

At (1024px), navigation changes from a bottom bar to a sidebar. Below (640px), content stacks and uses side gutters (20px). Account for the bottom bar and device safe area when reserving scroll space.

## Elevation & Depth

**The Flat Sheet Rule.** Separate surfaces with borders, spacing, and tonal changes. Surfaces have no shadows or hover lift.

Dialogs use a dimmed backdrop and a defined border. Interaction feedback changes color or opacity; button presses briefly scale to (0.985). Respect reduced motion.

## Motion

Motion explains a change; it never decorates. A surface moves only when it would otherwise appear, vanish or swap without a bridge, and data the person is reading (totals, charts, tabs) changes in place.

- **Values:** `transform` and `opacity` only (a bar grows by `scaleX` from the left, never by width), durations from the tokens `duration-instant` (120ms, press and hover), `duration-fast` (160ms, controls; a bare `transition` takes it), `duration-medium` (220ms, things that enter) and `duration-slow` (300ms, progress), never a number in a class; [design-guard.test.ts](frontend/lib/design-guard.test.ts) fails on one, `--ease-out` on entering, a few pixels of travel and never from `scale(0)`. The phone sheets use `--ease-drawer` (280ms in, 200ms out). The keyframes and `animate-*` tokens live in [the stylesheet](frontend/app/globals.css).
- **Where:** the Select list and popovers grow from their trigger; dialogs and the log sheet fade in centered on a wide screen and rise from the bottom on a phone; a docked side panel fades in from its edge and closes at once; a phone panel sheet rises and falls; messages, the permission card, a plan refusal, a price accept report, a Mini App **logged** line, the bell's count and **Saved** fade in; the bell and **Ask Mizan** take the press scale; a ticked shopping item fades to muted. Prefer `@starting-style` (`starting:`) transitions for things that enter, so a repeated action retargets instead of restarting.
- **View transitions:** React `<ViewTransition>` only. The root is never snapshotted, so the shell and the side panels stay live while a boundary animates.
  - [DirectionalTransition](frontend/components/motion/DirectionalTransition.tsx) wraps a page and its `loading.tsx` where a list leads to one item (recipes, meal plans, the Telegram Mini App); links into the item carry `NAV_FORWARD`, links back up carry `NAV_BACK` (in the Mini App, Telegram's back arrow too), and every other navigation swaps without motion. A `loading.tsx` skeleton fades out under the content that replaces it.
  - `SharedTitle` carries a title into the page it opens: recipe row to recipe, plan row to plan, and the Mini App home rows to **Log a meal**, the plan and the list. Names are unique per item (`recipe-title-<id>`). The links prefetch the whole page on hover, focus or touch (`IntentLink`), and the Mini App home preloads its plan and list, because the title only travels when the page renders at once.
  - Rows the person adds, removes or clears (Today's entries, shopping list items, plan entries, arriving notifications, price review rows) fade in or out and the rows around them move, through `rowMotion` and `changeList` in [list.ts](frontend/components/motion/list.ts). A new day, a refresh or a navigation changes the same list in place.
  - The assistant's conversation and its list of conversations replace each other with a short fade.
- **Reduced motion:** the system setting and the **Reduce animations** appearance setting both end every animation, transition and view transition at once.

- **Frequency of use:** what a person does many times a day (a tick, a tab, a log, a page change) answers at once; expressive motion is kept for rare moments.

## Public pages

The root layout draws no chrome. Public routes (the landing page, signed-out recipes, sign-in, contact, OAuth consent, public profiles) wrap their pages in [PublicChrome](frontend/components/Navbar/PublicChrome.tsx): a header over a hairline rule (Recipes, Pricing, **Connected apps**, sign in or **Open app**), and a footer under an ink rule. The app and the admin console have their own shells, and the Telegram Mini App none.

## Shapes

Controls and panels use the shared corner token; structural rules are (1px). Circles remain appropriate for avatars and status dots, and switches retain their sliding pill shape. Static Lucide line icons use the shared [Icon component](frontend/components/ui/icon.tsx); avoid decorative icon containers.

## Components

- **Buttons:** ink primary, outlined secondary, and quiet ghost controls share spacing and corners. Hover changes tone or border; disabled controls reduce opacity. Icon buttons provide targets (44px square). An action that deletes, removes, revokes or disconnects is red: `btn-ghost-destructive` in a row or toolbar, `btn-secondary-destructive` where it stands beside outlined buttons, `icon-button-destructive` for a bare trash control, and the filled `btn-danger` only for the confirming step.
- **Fields:** bordered white surfaces become ink surfaces in dark mode. Labels remain visible; focus strengthens the border, and keyboard focus uses a teal outline (2px, offset 3px). Errors use destructive color with text.
- **Dropdowns:** every choice from a list uses [Select](frontend/components/ui/select.tsx), never a native `<select>`. A bordered trigger (44px) opens a ruled list (40px rows) with a teal check on the chosen option; the keyboard-active row takes the hairline fill and a 2px ink bar on its left. Lists longer than 15 options, time zones and price regions carry a search box and an "n of total" count.
- **Dialogs and drawers:** a centred dialog is [Modal](frontend/components/ui/dialog.tsx) (title, optional description, a scrolling body, a footer of actions); a confirmation is [ConfirmDialog](frontend/components/ConfirmDialog.tsx) on it, an `alertdialog` whose focus starts on Cancel. Anything that comes from an edge is the one [Drawer](frontend/components/ui/drawer.tsx) (Vaul): up from the bottom on a phone, where it drags closed from its handle, or in from the right on a wider screen. A form that is a sheet on a phone and a dialog above the small breakpoint switches between the two (`useNarrowScreen`). Both trap focus, close on Escape and return focus to whatever opened them; while something saves they cannot be dismissed. No other dialog or sheet code.
- **Select on a phone:** below the small breakpoint a Select opens its list as a bottom drawer with the same rows and search; above it, the popover. Keyboard use is the same in both and focus returns to the trigger.
- **Cards and rows:** cards have a thin border and no elevation; repeated records use separators and aligned values.
- **Navigation:** [AppShell](frontend/components/Layout/AppShell.tsx) uses a muted fill and stronger type for the active sidebar item; active mobile links use teal. Keep text labels alongside static icons.
- **Logging sheet:** [LogSheet](frontend/components/Layout/LogSheet.tsx) becomes a centered dialog above the small breakpoint; on a phone the meal opens at half height and takes the full height once food is added or the header is pulled up. Keep its title and close control visible, trap focus, and restore focus when it closes. The [meal sheet](frontend/components/logging/sheet/MealSheet.tsx) is, top to bottom: **Logging Lunch** with what the day holds against its targets (meal and day change from **Change**); the meal as a ruled ledger (amount in teal and editable in place, a protein-share bar, one summary line past three items) with **Frequently paired with this meal** chips under it; one add box with mic and camera, whose matches replace the tabs while it has text; the **Quick**, **Recipes** (opening on **Fits what is left**) and **Foods** tabs; and a footer with the meal's energy balance (protein, carbs, fat), what is left after it, and **Log meal**. Every figure is the preview API's. A sentence, the mic and a photo go to the assistant with a timeout; when it is down the box says so and searches the same words. The meal is kept as a draft while it is built: closed unlogged, Today shows a floating bar (**Lunch draft, 4 items**, **Discard**, **Resume**). Logging, and one tap on Today's **Quick add** row, end in a toast with **Undo** and **Edit**. The Telegram Mini App's **Log a meal** is the same sheet as a page (`standalone`): its title is a heading, the page scrolls, and **Log meal** with the balance stays pinned at the bottom; logging says what it saved, with **Undo**.
- **Side panels:** the assistant and the notifications are panels beside the page, not pages, held by one [host](frontend/components/panels/SidePanel.tsx) in the shell; one is open at a time and opening the other replaces it. Each docks at 420px on the right from 1280px and leaves the page usable; below that it is a drawer that covers the page and holds focus, and on a phone it drags closed from the strip along its top. Its content keeps its state when the panel closes or the window resizes. Its launcher in the top bar carries `aria-expanded`; Escape or close returns focus to it. `/ai` and `/notifications` are links that open the panel over Today (`?panel=`).
- **Notifications:** the bell shows the unread count and opens the list: unread rows have a teal dot and stronger title, a row opens its link and marks it read, **Mark all read** sits in the header, and the empty state is one sentence. The count is polled once a minute and when the tab returns.
- **Assistant:** **Ask Mizan** opens [AiChat](frontend/components/ai/AiChat.tsx) as a side panel. The header holds the title, earlier conversations (a view inside the panel), a new conversation, and close. Until the person chooses what it may use, the permission step stands where the suggestions would; a refused tool call shows one **Allow** button under the reply. Photos open full size from the transcript and before they are sent. An administrator viewing the site as a user sees a banner on every screen with the time left and one way back.
- **Recipe page:** [the recipe](frontend/app/recipes/[slug]/page.tsx) credits its [sources](frontend/components/Recipes/RecipeSources.tsx) under the description, one `ledger-row` link each: the site's logo in the text colour, who made it, what the link does (**Watch on YouTube**), and an up-right arrow because it opens another site. With no source a reader sees nothing. An [ingredient](frontend/components/log/RecipeIngredients.tsx) shows the food and, under it, the kitchen measure or the recipe's own words when they say more; its weight and energy sit on the right. Lines of one part (sauce, dough) sit under its name, after the main list. **To taste** is only for what nobody measures.
- **Recipe steps:** [the method](frontend/components/Recipes/RecipeSteps.tsx) is numbered steps in 16px text, under the same part headings as the ingredients; the numbers go on through the parts. A muted line under a step gives the amounts it needs when its own words do not. An estimate is said in words: beside the step, or once above when every step is one. **Edit steps** opens the [steps editor](frontend/components/Recipes/StepsEditor.tsx) in place, the same one **New recipe** uses: a field for each step, Enter for the next, a pasted method split into its lines, and arrows that keep the focus while a row moves.
- **Cooking view:** [one step on a bare screen](frontend/components/Recipes/cook/CookingView.tsx), read from an arm's length with one clean finger. The step starts at the same height each time in 24 to 36px text, with its amounts and a button for each time it names. **Back** and **Next** (56px) stay at the bottom; arrow keys and a swipe do the same. Running timers stay above them on every step, and one that ended says **Time is up** and rings until it is stopped. Ingredients open over the step. A step moves in from the side it comes from; nothing else moves.
- **Secondary pages:** the pages under More share one anatomy, drawn in [design/Secondary.dc.html](design/Secondary.dc.html): a title with one line of lead, up to three numbers in a `facts-strip`, two in a row on a phone (the same ruled strip as the nutrition totals), lists as `ledger-row` rows (name left, numbers right, a chevron when the row opens something) or the [DataTable](frontend/components/ui/data-table/DataTable.tsx) when the page sorts and pages, an empty state that is one sentence, and one filled action. No icon tiles, stat cards, badge pills or mascot illustrations.
- **Settings:** [/profile/settings](frontend/app/%28dashboard%29/profile/settings/page.tsx) is one ruled page of sections (account, your day and prices, assistant, connected apps, appearance, sign-in and security, your data) with an anchor list that marks the section in view. Each setting is a `setting-row` (label column, control column) or a [ToggleRow](frontend/components/ui/toggle-row.tsx) switch; changes save as they are made and say **Saved** beside the control (`useSaveStatus`). `#assistant` holds the assistant's switches in the same words as the panel's permission step.
- **Profile:** [/profile](frontend/app/%28dashboard%29/profile/page.tsx) is the avatar, the name, "Member since" and the plan, **Edit profile**, a three-part strip (streak, goal, achievements), the Manage rows and **Sign out**.
- **Set entry:** [ActiveWorkout](frontend/app/%28dashboard%29/workouts/ActiveWorkout.tsx) aligns set, weight, reps, and completion controls in ruled rows. Completion uses a teal wash and an explicit control state.

## Do's and Don'ts

- **Do** reuse the semantic theme variables and existing component styles.
- **Do** pair color states with readable labels or explicit control states.
- **Do** keep numeric columns aligned and actions reachable on small screens.
- **Don't** add display typefaces, gradients, surface shadows, or looping icon motion.
- **Don't** turn every record into a card or every label into a badge.
- **Don't** add an icon that only decorates. An icon stays when it is the control and its meaning is universal: close, delete on a row, paging and date chevrons, the magnifier in a search field, a dropdown chevron, the checkbox tick, a provider logo, the primary Log entry plus, and a chevron on a row that opens something. Glyphs beside headings or button labels, empty-state and alert glyphs, icon tiles, category glyphs in lists and arrows inside buttons are removed.
