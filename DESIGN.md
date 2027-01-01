---
name: Mizan
description: A quiet, ruled interface for daily records.
colors:
  background: "oklch(98.5% 0.004 91)"
  background-dark: "oklch(17.2% 0.005 80)"
  foreground: "oklch(21.02% 0.007 78)"
  foreground-dark: "oklch(95.53% 0.007 89)"
  card: "#ffffff"
  card-dark: "oklch(21.02% 0.007 78)"
  primary: "oklch(21.02% 0.007 78)"
  primary-dark: "oklch(95.53% 0.007 89)"
  primary-foreground: "oklch(98.5% 0.004 91)"
  primary-foreground-dark: "oklch(17.2% 0.005 80)"
  secondary: "oklch(93.47% 0.013 87)"
  secondary-dark: "oklch(21.02% 0.007 78)"
  secondary-foreground: "oklch(33.75% 0.013 88)"
  secondary-foreground-dark: "oklch(95.53% 0.007 89)"
  muted-foreground: "oklch(43.65% 0.012 82)"
  muted-foreground-dark: "oklch(76.46% 0.021 88)"
  destructive: "oklch(49.51% 0.142 31)"
  destructive-dark: "oklch(71.27% 0.13 30)"
  border: "oklch(90.43% 0.013 87)"
  border-dark: "oklch(29.97% 0.012 84)"
  input: "oklch(86.16% 0.016 86)"
  input-dark: "oklch(43.65% 0.012 82)"
  chart-5: "oklch(69.06% 0.021 88)"
  chart-5-dark: "oklch(52.54% 0.013 85)"
  danger-wash: "oklch(97.77% 0.009 45)"
  danger-wash-dark: "oklch(22.71% 0.013 26)"
  surface-inset: "oklch(96% 0.008 89)"
  surface-inset-dark: "oklch(20.5% 0.007 82)"
  scrim: "oklch(17.2% 0.005 80 / 45%)"
  scrim-dark: "oklch(0% 0 0 / 60%)"
  teal: "oklch(49.28% 0.076 187)"
  teal-dark: "oklch(77.18% 0.097 186)"
  teal-soft: "oklch(94.6% 0.017 187)"
  teal-soft-dark: "oklch(24.5% 0.028 187)"
  warning: "oklch(51.69% 0.1 74)"
  warning-dark: "oklch(74.56% 0.114 76)"
  warning-wash: "oklch(97.2% 0.014 76)"
  warning-wash-dark: "oklch(21% 0.038 74)"
  fat: "oklch(54% 0.126 39)"
  fat-dark: "oklch(71% 0.118 46)"
  hair: "oklch(93.47% 0.013 87)"
  hair-dark: "oklch(25.5% 0.009 82)"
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
  button-primary: { backgroundColor: "{colors.primary}", textColor: "{colors.primary-foreground}", rounded: "{rounded.md}", padding: "12px 20px" }
  button-secondary: { backgroundColor: "transparent", textColor: "{colors.foreground}", rounded: "{rounded.md}", padding: "12px 20px" }
  button-ghost: { backgroundColor: "transparent", textColor: "{colors.muted-foreground}", rounded: "{rounded.md}", padding: "12px 20px" }
  input: { backgroundColor: "{colors.card}", textColor: "{colors.foreground}", rounded: "{rounded.md}", padding: "12px 16px" }
  card: { backgroundColor: "{colors.card}", rounded: "{rounded.md}" }
  navigation-link: { textColor: "{colors.muted-foreground}", rounded: "{rounded.md}", padding: "0 14px", height: "46px" }
---
# Design System: Mizan

## Overview

**Creative North Star: "The daily ledger".** A warm, restrained interface built from readable type, aligned data and ruled surfaces. Hierarchy comes from weight, spacing, tone and contrast, never from shadows or gradients.

[The stylesheet](frontend/app/globals.css) is the authority for every token and shared class. The values above are its own: [design-guard.test.ts](frontend/lib/design-guard.test.ts) fails when they differ. [Language.dc.html](design/Language.dc.html) draws the same system as one board. Product context lives in [README.md](README.md).

**Key characteristics:**

- One type family, tabular figures, and static line icons from `lucide-react`.
- Flat cream surfaces, near-black ink, and one teal accent.

## Colors

A colour is a role with a value for each theme, so a component names the role and is right in both. There is no palette of steps, no `dark:` colour pair and no hex value in a component; the design guard fails on each.

| Role | Classes | For |
| --- | --- | --- |
| Paper and ink | `bg-background`, `text-foreground` | The page and what a person reads |
| Raised | `bg-card` | Inputs, the few framed panels, popovers |
| Quiet | `bg-muted`, `text-muted-foreground` | Group headers, the active row; supporting text |
| Inset | `bg-surface-inset` | A note or preview set into the page |
| Lines | `border-border`, `border-input`, `border-foreground` | Between rows, around controls, under a section title |
| Hairline fill | `bg-hair` | The keyboard-active row, hover on an outlined button |
| Action | `bg-primary`, `text-primary-foreground` | The one filled button |
| Live | `text-teal`, `bg-teal`, `bg-teal-soft` | Links, focus, a switch that is on, progress, today |
| Warning | `text-warning`, `bg-warning-wash` | Something at risk or waiting |
| Destructive | `text-destructive`, `bg-danger-wash` | Errors, and actions that remove |
| Macros | `bg-protein`, `bg-carbs`, `bg-fat` | The three macros, the same everywhere |
| Behind a dialog | `bg-scrim` | The page stays visible, dimmed |

Teal means live, so it never fills a text button: the primary button is ink. (Filled teal is for a state or a person's own words: a completed set, a habit that is done, their chat bubble, and the assistant's round send arrow.) A wash tints a whole row that needs attention; it is not a badge. A state always has a word beside its colour.

Text and controls meet WCAG AA in both themes. [accessibility.spec.ts](frontend/e2e/accessibility.spec.ts) checks each main route in light and dark; add a new route to its list.

## Typography

**The Single Family Rule.** Use Archivo for headings, body text, controls, and numbers. Weight and tracking create hierarchy. Only codes, ids and setting keys are monospaced.

The headline steps down to (30px) below the small breakpoint. Supporting copy uses (12–14px), with medium and semibold weights for labels and emphasis. Use tabular figures for comparable counts, quantities, and measurements.

## Layout

Spacing follows the recorded steps, with thin rules separating repeated records. Content containers remain fluid within the shell's maximum width (1240px); log views use a narrower maximum (1060px).

At (1024px), navigation changes from a bottom bar to a sidebar. Below (640px), content stacks and uses side gutters (20px). Account for the bottom bar and device safe area when reserving scroll space.

**Touch.** What a thumb hits is at least (44px) high on a phone or any touch screen, and an icon control (44px) wide. The shared classes already are; a control of its own takes `tap`. The accessibility spec measures it at (375px).

**Keyboard.** The page asks the on-screen keyboard to shrink it and not to cover it (`interactiveWidget`), and drawers take their height from the visible window, so a form's save button stays above the keys. [phone-keyboard.spec.ts](frontend/e2e/phone-keyboard.spec.ts) holds the log forms to that. A number field sets `inputMode`.

## Elevation & Depth

**The Flat Sheet Rule.** Separate surfaces with borders, spacing, and tonal changes. Surfaces have no shadows or hover lift, and there are no shadow tokens.

Dialogs use a dimmed backdrop and a defined border. Interaction feedback changes color or opacity; button presses briefly scale to (0.985). Respect reduced motion.

## Motion

Motion explains a change; it never decorates. A surface moves only when it would otherwise appear, vanish or swap without a bridge, and data the person is reading (totals, charts, tabs) changes in place.

- **Values:** `transform` and `opacity` only (a bar grows by `scaleX` from the left, never by width), durations from the tokens `duration-instant` (120ms, press and hover), `duration-fast` (160ms, controls; a bare `transition` takes it), `duration-medium` (220ms, things that enter) and `duration-slow` (300ms, progress), never a number in a class; [design-guard.test.ts](frontend/lib/design-guard.test.ts) fails on one, `--ease-out` on entering, a few pixels of travel and never from `scale(0)`. The phone sheets use `--ease-drawer` (280ms in, 200ms out). The keyframes and `animate-*` tokens live in [the stylesheet](frontend/app/globals.css).
- **Where:** the Select list and popovers grow from their trigger; dialogs and the log sheet fade in centered on a wide screen and rise from the bottom on a phone; a docked side panel fades in from its edge and closes at once; a phone panel sheet rises and falls; messages, the permission card, a plan refusal, a price accept report, a Mini App **logged** line, the bell's count and **Saved** fade in; the bell and **Ask Mizan** take the press scale; a ticked shopping item fades to muted. Prefer `@starting-style` (`starting:`) transitions for things that enter, so a repeated action retargets instead of restarting.
- **View transitions:** React `<ViewTransition>` only. The root is never snapshotted, so the shell and the side panels stay live while a boundary animates.
  - [DirectionalTransition](frontend/components/motion/DirectionalTransition.tsx) wraps a page and its `loading.tsx` where a list leads to one item (recipes, meal plans, the Telegram Mini App); links into the item carry `NAV_FORWARD`, links back up carry `NAV_BACK` (in the Mini App, Telegram's back arrow too), and every other navigation swaps without motion. A `loading.tsx` skeleton fades out under the content that replaces it.
  - `SharedTitle` carries a title into the page it opens: recipe row to recipe, plan row to plan, and the Mini App home rows to **Log a meal**, the plan and the list. Names are unique per item (`recipe-title-<id>`). The links prefetch the whole page on hover, focus or touch (`IntentLink`), and the Mini App home preloads its plan and list, because the title only travels when the page renders at once.
  - Rows the person adds, removes or clears (Today's entries, shopping list items, plan entries, arriving notifications) fade in or out and the rows around them move, through `rowMotion` and `changeList` in [list.ts](frontend/components/motion/list.ts). A new day, a refresh or a navigation changes the same list in place. In the admin price lists, which a person works through quickly, only the row that leaves fades: a row that takes part in a view transition cannot be pressed until it ends.
  - The assistant's conversation and its list of conversations replace each other with a short fade.
- **The assistant at work:** Mizan's bowls lift off and stack again beside a few words that change every 2.6 seconds with a fade, until the answer starts ([app](android/app/src/main/kotlin/com/zaftech/mizan/ui/chat/Thinking.kt), [web](frontend/components/ai/Thinking.tsx)). A screen reader hears one sentence. With reduced motion the mark is whole and still, and only the words change.
- **Pages in the Android app:** one page fades out and then the next fades in, 160ms in all, without scaling or sliding ([PageFade.kt](android/app/src/main/kotlin/com/zaftech/mizan/ui/PageFade.kt)). Opening, going back and the back swipe are the same.
- **Reduced motion:** the system setting and the **Reduce animations** appearance setting both end every animation, transition and view transition at once.

- **Frequency of use:** what a person does many times a day (a tick, a tab, a log, a page change) answers at once; expressive motion is kept for rare moments.

## Public pages

The root layout draws no chrome. Public routes (the landing page, signed-out recipes, sign-in, contact, deleting an account, OAuth consent, public profiles) wrap their pages in [PublicChrome](frontend/components/Navbar/PublicChrome.tsx): a header over a hairline rule (Recipes, Pricing, **Connected apps**, sign in or **Open app**), and a footer under an ink rule. The app and the admin console have their own shells, and the Telegram Mini App none.

## Shapes

Controls and panels use the shared corner token; structural rules are (1px). Circles remain appropriate for avatars and status dots, and switches retain their sliding pill shape. Static Lucide line icons use the shared [Icon component](frontend/components/ui/icon.tsx); avoid decorative icon containers.

## Components

- **Buttons:** classes, not a component: `btn-primary` (ink, one to a page), `btn-secondary` (outlined) and `btn-ghost` (quiet), with `btn-sm` inside rows and toolbars; `text-link` for a link that stands alone. Hover changes tone or border; disabled controls reduce opacity. Icon buttons provide targets (44px square). An action that deletes, removes, revokes or disconnects is red: `btn-ghost-destructive` in a row or toolbar, `btn-secondary-destructive` where it stands beside outlined buttons, `icon-button-destructive` for a bare trash control, and the filled `btn-danger` only for the confirming step.
- **Fields:** a labelled input, textarea or Select is a [Field](frontend/components/ui/field.tsx) around that one control. It draws the label, the hint and the error, and links them to the control for a screen reader; no form writes that markup itself. The label stays visible, or is read out only (`hideLabel`) where the layout already says it. An input is a bordered raised surface; focus turns its border to ink, and an error turns it to the destructive colour with the message under it, announced.
- **Loading, empty and error:** three shared answers and no page has its own. While it loads, a [skeleton](frontend/components/ui/skeletons.tsx) of the same rough size; a picture keeps its exact place from the start, and still keeps it when the picture is missing; with nothing to show, an [EmptyState](frontend/components/ui/states.tsx) of one sentence, or a title with the next step; when something failed, an `ErrorNote`, or a `PageError` for a whole route. Both errors are announced.
- **People:** a photo, or their [Initial](frontend/components/ui/initial.tsx) in a circle.
- **Charts:** import them from [components/charts](frontend/components/charts/index.tsx), which fetches the chart library after the page. One axis to a chart, a dashed line for a target or a goal, no animation, and the same figures as a table under it (**View data**) on Progress. Colours are the roles above.
- **Dropdowns:** every choice from a list uses [Select](frontend/components/ui/select.tsx), never a native `<select>`. A bordered trigger (44px) opens a ruled list (40px rows, 44px on touch) with a teal check on the chosen option; the keyboard-active row takes the hairline fill and a 2px ink bar on its left. Lists longer than 15 options, time zones and price regions carry a search box and an "n of total" count.
- **Dialogs and drawers:** a centred dialog is [Modal](frontend/components/ui/dialog.tsx) (title, optional description, a scrolling body, a footer of actions); a confirmation is [ConfirmDialog](frontend/components/ConfirmDialog.tsx) on it, an `alertdialog` whose focus starts on Cancel. Anything that comes from an edge is the one [Drawer](frontend/components/ui/drawer.tsx) (Vaul): up from the bottom on a phone, where it drags closed from its handle, or in from the right on a wider screen. A form that is a sheet on a phone and a dialog above the small breakpoint switches between the two (`useNarrowScreen`). Both trap focus and return it to whatever opened them. Escape closes the surface that holds focus and only that one; while something saves they cannot be dismissed. No other dialog or sheet code.
- **Select on a phone:** below the small breakpoint a Select opens its list as a bottom drawer with the same rows and search; above it, the popover. Keyboard use is the same in both and focus returns to the trigger.
- **Cards and rows:** cards have a thin border and no elevation; repeated records use separators and aligned values.
- **Navigation:** [AppShell](frontend/components/Layout/AppShell.tsx) uses a muted fill and stronger type for the active sidebar item; active mobile links use teal. Keep text labels alongside static icons. On a phone the top bar shows **Ask Mizan** as its icon; when the bar is full the name beside the logo goes first, then the household's name is cut.
- **Logging sheet:** [LogSheet](frontend/components/Layout/LogSheet.tsx) becomes a centered dialog above the small breakpoint; on a phone the meal opens at half height and takes the full height once food is added or the header is pulled up. Keep its title and close control visible, trap focus, and restore focus when it closes. The [meal sheet](frontend/components/logging/sheet/MealSheet.tsx) is, top to bottom: **Logging Lunch** with what the day holds against its targets (meal and day change from **Change**); the meal as a ruled ledger (amount in teal and editable in place, its unit a press between **g** and **ml** for a drink, the **Glass** and **Bottle** amounts under a drink whose volume is not known, a protein-share bar, one summary line past three items) with **Frequently paired with this meal** chips under it; one add box with mic and camera, whose matches replace the tabs while it has text; the **Quick**, **Recipes** (opening on **Fits what is left**) and **Foods** tabs; and a footer with the meal's energy balance (protein, carbs, fat), what is left after it, and **Log meal**. Every figure is the preview API's. A sentence, the mic and a photo go to the assistant with a timeout; when it is down the box says so and searches the same words. The meal is kept as a draft while it is built: closed unlogged, Today shows a floating bar (**Lunch draft, 4 items**, **Discard**, **Resume**). Logging, and one tap on Today's **Quick add** row, end in a toast with **Undo** and **Edit**. The Telegram Mini App's **Log a meal** is the same sheet as a page (`standalone`): its title is a heading, the page scrolls, and **Log meal** with the balance stays pinned at the bottom; logging says what it saved, with **Undo**.
- **Side panels:** the assistant and the notifications are panels beside the page, not pages, held by one [host](frontend/components/panels/SidePanel.tsx) in the shell; one is open at a time and opening the other replaces it. Each docks at 420px on the right from 1280px and leaves the page usable; below that it is a drawer that covers the page and holds focus, and on a phone it drags closed from the strip along its top. Its content keeps its state when the panel closes or the window resizes. Its launcher in the top bar carries `aria-expanded`; Escape or close returns focus to it. `/ai` and `/notifications` are links that open the panel over Today (`?panel=`).
- **Notifications:** the bell shows the unread count and opens the list: unread rows have a teal dot and stronger title, a row opens its link and marks it read, **Mark all read** sits in the header, and the empty state is one sentence. The count is polled once a minute and when the tab returns.
- **Assistant:** **Ask Mizan** opens [AiChat](frontend/components/ai/AiChat.tsx) as a side panel. The header holds the title, earlier conversations (a view inside the panel), a new conversation, and close. Until the person chooses what it may use, the permission step stands where the suggestions would; a refused tool call shows one **Allow** button under the reply. Under the reply stand a line for each thing it changed and a link to each source; what it only read is not listed. Photos open full size from the transcript and before they are sent. An administrator viewing the site as a user sees a banner on every screen with the time left and one way back.
- **Recipe page:** [the recipe](frontend/app/recipes/[slug]/page.tsx) credits its [sources](frontend/components/Recipes/RecipeSources.tsx) under the description, one `ledger-row` link each: the site's logo in the text colour, who made it, what the link does (**Watch on YouTube**), and an up-right arrow because it opens another site. With no source a reader sees nothing. An [ingredient](frontend/components/log/RecipeIngredients.tsx) shows the food and, under it, the kitchen measure or the recipe's own words when they say more; its weight and energy sit on the right. Lines of one part (sauce, dough) sit under its name, after the main list. **To taste** is only for what nobody measures.
- **Recipe steps:** [the method](frontend/components/Recipes/RecipeSteps.tsx) is numbered steps in 16px text, under the same part headings as the ingredients; the numbers go on through the parts. A muted line under a step gives the amounts it needs when its own words do not. An estimate is said in words: beside the step, or once above when every step is one. **Edit steps** opens the [steps editor](frontend/components/Recipes/StepsEditor.tsx) in place, the same one **New recipe** uses: a field for each step, Enter for the next, a pasted method split into its lines, and arrows that keep the focus while a row moves.
- **Cooking view:** [one step on a bare screen](frontend/components/Recipes/cook/CookingView.tsx), read from an arm's length with one clean finger. The step starts at the same height each time in 24 to 36px text, with its amounts and a button for each time it names. **Back** and **Next** (56px) stay at the bottom; arrow keys and a swipe do the same. Running timers stay above them on every step, and one that ended says **Time is up** and rings until it is stopped. Ingredients open over the step. A step moves in from the side it comes from; nothing else moves.
- **Secondary pages:** the pages under More share one anatomy, drawn in [design/Secondary.dc.html](design/Secondary.dc.html): a title with one line of lead, up to three numbers in a `facts-strip`, two in a row on a phone (the same ruled strip as the nutrition totals), lists as `ledger-row` rows (name left, numbers right, a chevron when the row opens something) or the [DataTable](frontend/components/ui/data-table/DataTable.tsx) when the page sorts and pages, an empty state that is one sentence, and one filled action. No icon tiles, stat cards, badge pills or mascot illustrations.
- **Android workout:** one exercise to a page. The worked muscles are drawn in teal and named in words, the set to do has large figures between less and more, and one filled button says the next step. The list of all exercises is one tap away. Actions in a toolbar are icons, each with a name for a screen reader. The unfilled part of a bar or a body drawing uses `hair` in the light theme and `input-dark` in the dark one, where `hair-dark` is too faint.
- **A badge folds once:** opening an earned badge on [/achievements](frontend/app/%28dashboard%29/achievements/page.tsx) plays its paper folding for about two seconds and rests on the finished badge. It is the one long movement in the app, for a rare moment; with reduced motion the finished badge shows at once. **Fold it in paper** opens the guide in the same dialog: the video, then its steps, each of which plays from where it starts.
- **Settings:** [/profile/settings](frontend/app/%28dashboard%29/profile/settings/page.tsx) is one ruled page of sections (account, your day and prices, assistant, connected apps, appearance, sign-in and security, your data) with an anchor list that marks the section in view. Each setting is a `setting-row` (label column, control column) or a [ToggleRow](frontend/components/ui/toggle-row.tsx) switch; changes save as they are made and say **Saved** beside the control (`useSaveStatus`). `#assistant` holds the assistant's switches in the same words as the panel's permission step.
- **Profile:** [/profile](frontend/app/%28dashboard%29/profile/page.tsx) is the avatar, the name, "Member since" and the plan, **Edit profile**, a three-part strip (streak, goal, achievements), the Manage rows and **Sign out**.
- **Coaching:** [/trainer](frontend/app/%28dashboard%29/trainer/page.tsx) is a page like the others: requests that wait for an answer, then clients as rows. A [client](frontend/components/trainer/ClientHeader.tsx) has one header with their name, what they share in words, and what the coach can do from there. In the Android app a person finds a coach, chooses what the coach sees and writes to them under **More → Coach**.
- **More in the Android app:** four tabs, Food, Training, Progress and Account, so that no list is longer than a screen. The search above them finds a page by its name or another word for it, and forgives typing errors. A new page gets a tab and its words in `MorePage`. Ask Mizan and the bell are icons at the top; the bell opens one page with two tabs, Received and Reminders.
- **Training circle:** the Android app has it under **More → Training circle**: posts with their exercises, reactions and comments, one page for the profile, its private link and the followers. A post is on the page itself, between hairlines, not in a card.
- **Set entry:** [WorkoutLogForm](frontend/components/logging/WorkoutLogForm.tsx) logs a workout already done, in the logging sheet: name, date and minutes, then each exercise with its sets in ruled rows (weight and reps, reps, seconds, or distance and minutes). A new set starts from the last one. **Log workout** stays pinned at the bottom of the sheet. **Edit** on `/workouts` opens the same form as **Edit workout**. The website has no timer, set ticking or templates; those are the app's.

## Do's and Don'ts

- **Do** reuse the semantic theme variables and existing component styles.
- **Do** write a colour as its role and check both themes.
- **Do** pair color states with readable labels or explicit control states.
- **Do** keep numeric columns aligned and actions reachable on small screens.
- **Don't** add display typefaces, gradients, surface shadows, or looping icon motion. The one exception is the assistant's thinking mark, because it says that work goes on.
- **Don't** add a second version of something in `components/ui`, `components/charts` or the shared classes; extend the one that is there.
- **Don't** turn every record into a card or every label into a badge.
- **Don't** add an icon that only decorates. An icon stays when it is the control and its meaning is universal: close, delete on a row, paging and date chevrons, the magnifier in a search field, a dropdown chevron, the checkbox tick, a provider logo, the primary Log entry plus, and a chevron on a row that opens something. Glyphs beside headings or button labels, empty-state and alert glyphs, icon tiles, category glyphs in lists and arrows inside buttons are removed.
- **Do** use an icon for a common action in the Android app (back, edit, copy, delete, add, ask, speak, take a photo), with a name that a screen reader says and a 48dp target. Keep a word where a drawing would leave a doubt, on the main button of a page, and in dialogs.
