<!-- BEGIN:nextjs-agent-rules -->

## This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` (resolved from this file's directory; in monorepos the `next` package may not be visible from the repo root) before writing any code. Heed deprecation notices.

This block is written and re-added by `next dev` — verify at `node_modules/next/dist/server/lib/generate-agent-files.js`. Removing it from a diff only re-creates the uncommitted change; committing it with your work keeps the tree clean.

<!-- END:nextjs-agent-rules -->

# Mizan's web app

The shared guide is [AGENTS.md](../AGENTS.md); how it looks and behaves is [DESIGN.md](../DESIGN.md). These are the rules for the code. Bun runs everything here: `bun install`, `bun run`, `bunx`.

## Where things go

- `app/` holds routes. A page is a server component that loads its data through `lib/api/*` and passes it down. Only a part that needs state, an effect or an event handler starts with `"use client"`.
- A part used by one route sits beside its page; a part used by several sits in `components/<area>/`. One component to a file, named for what it shows. When a file holds a second screenful of markup or a second job, split it.
- Pure logic goes in a `.ts` file beside its component, with a unit test. State that several parts share goes in a hook.
- Delete what nothing uses in the same change: components, exports, classes, tokens and packages.

## Building blocks

Use these before you write markup. Extend one when it is missing something; do not add a second.

| Need                               | Use                                                                                                        |
| ---------------------------------- | ---------------------------------------------------------------------------------------------------------- |
| Button                             | `btn-primary`, `btn-secondary`, `btn-ghost`, with `btn-sm`; `btn-danger` to confirm a removal; `text-link` |
| Label, hint and error of a control | `Field` in `components/ui/field`                                                                           |
| One of several choices             | `Select` in `components/ui/select`                                                                         |
| On or off                          | `ToggleRow` in `components/ui/toggle-row`                                                                  |
| Date                               | `DatePicker` in `components/log/DatePicker`                                                                |
| Nothing to show, or a failure      | `EmptyState`, `ErrorNote`, `PageError` in `components/ui/states`                                           |
| Loading                            | `components/ui/skeletons`, from the route's `loading.tsx`                                                  |
| Dialog, or a sheet on a phone      | `components/ui/dialog`, `components/ui/drawer`; `ConfirmDialog` before a removal                           |
| Table                              | `components/ui/data-table`                                                                                 |
| Chart                              | `components/charts`                                                                                        |
| A person without a photo           | `Initial` in `components/ui/initial`                                                                       |
| A result to announce               | `lib/toast`, with **Undo** where the API can take it back                                                  |

- Colours are roles (`bg-card`, `text-muted-foreground`, `text-teal`). No hex value, no palette step, no `dark:` colour. Durations are `duration-fast` and its siblings.
- An icon button has an `aria-label`. A control of your own takes `tap`, so a thumb can hit it.
- Escape closes only the surface that holds focus. `components/ui/dialog` and `drawer` see to that, so a component inside one does not listen for it.
- Give a number input an `inputMode`, and keep a form's save button in the drawer's or dialog's footer, above a phone's keyboard.

## What a page downloads

A signed-in page loads 300 to 330 KB of compressed script. Keep it there.

- Load what a person opens later when they open it, with `next/dynamic`: the log sheet and the assistant are in `components/Layout/onDemand.ts`, charts in `components/charts`.
- Import Zod as `import * as z from "@/lib/zod"`, which leaves its translations out.
- Before you add a package, check that the platform, Radix or a file here does not do it already.

## What checks it

`lib/design-guard.test.ts` fails on a raw colour, a `dark:` pair, a corner or duration that is not a token, and a token that DESIGN.md or the design board states differently. `e2e/accessibility.spec.ts` runs axe on the main routes in both themes and measures touch targets; add a new route there. `e2e/phone-keyboard.spec.ts` and `e2e/select-keyboard.spec.ts` cover the keyboard. After a visible change, look at the page yourself in both themes and at 375px.

<!-- BEGIN:nextjs-agent-upgrade -->

## Next.js upgrade reminders

Upgrade reminders emitted by this project's installed Next.js CLI during `next dev` or `next build` are part of the `experimental.agentUpgrade` workflow. Follow these reminders' instructions while respecting user instructions declining upgrades.

<!-- END:nextjs-agent-upgrade -->
