"use client";

import { useRouter } from "next/navigation";
import { useId, useState, ViewTransition } from "react";
import Link from "next/link";
import {
  type MealPlanDetail,
  type PlanEntry,
  type PrepSession,
  getMealPlan,
  updateTemplate,
  updateMealPlan,
  updatePlanEntry,
  addPlanEntry,
  removePlanEntry,
  updatePrepSession,
  addPrepSession,
  removePrepSession,
} from "@/lib/api/mealPlans";
import {
  type RulesFormValues,
  rulesToForm,
  type PlanFormErrors,
  type RulesFormErrors,
  parseTemplateForm,
  parseRules,
  parsePlanForm,
  entryTitle,
  dayLabel,
  slotLabel,
  entryQuantity,
  formatPlanDate,
} from "@/lib/planning/rules";
import { slugOf } from "@/lib/slug";
import { changeList } from "@/components/motion/changeList";
import { appToast, getErrorMessage } from "@/lib/toast";
import { Field } from "@/components/ui/field";
import { ErrorNote, EmptyState } from "@/components/ui/states";
import { rowMotion } from "@/components/motion/list";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { type EntryDraft, toRequest, draftFrom } from "./entryDraft";
import PlanBasics from "./PlanBasics";
import RulesFields from "./RulesFields";
import { BudgetBar, CheaperSwaps } from "./PlanMoney";
import { EntryForm } from "./EntryForm";
import { SessionForm } from "./SessionForm";

/**
 * Everything on a plan a person may change: its name and dates, its rules,
 * the entries of each day and the cooking sessions. Each write goes to the
 * API and the plan is read back, so totals and violations stay the API's.
 * A template is edited here too: it has no start date, and its name, length
 * and rules go through the templates route, while its entries and sessions
 * use the same routes as a plan's. `back` is where the title links to.
 */
export default function PlanEditor({
  plan: initialPlan,
  today,
  foodNames,
  back,
}: {
  plan: MealPlanDetail;
  today: string;
  foodNames: Record<string, string>;
  back?: { href: string; label: string };
}) {
  const router = useRouter();
  const id = useId();
  const [plan, setPlan] = useState(initialPlan);
  const [name, setName] = useState(plan.name ?? "");
  const [description, setDescription] = useState(plan.description ?? "");
  const [startDate, setStartDate] = useState(plan.startDate ?? today);
  const [durationDays, setDurationDays] = useState(String(plan.durationDays));
  const [people, setPeople] = useState(String(plan.people));
  const [rules, setRules] = useState<RulesFormValues>(() =>
    rulesToForm(plan.rules, foodNames),
  );
  const [planErrors, setPlanErrors] = useState<PlanFormErrors>({});
  const [rulesErrors, setRulesErrors] = useState<RulesFormErrors>({});
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [dayIndex, setDayIndex] = useState(0);
  const [editing, setEditing] = useState<
    { kind: "new" } | { kind: "entry"; entry: PlanEntry } | null
  >(null);
  const [sessionEditing, setSessionEditing] = useState<
    { kind: "new" } | { kind: "session"; session: PrepSession } | null
  >(null);
  const [removing, setRemoving] = useState<
    | { kind: "entry"; entry: PlanEntry }
    | { kind: "session"; session: PrepSession }
    | null
  >(null);
  const day = plan.days.find((d) => d.dayIndex === dayIndex) ?? plan.days[0];
  const isTemplate = plan.kind === "Template";
  const planName = plan.name || (isTemplate ? "Template" : "Meal plan");
  const backLink = back ?? {
    href: `/meal-plan/${slugOf(plan)}`,
    label: planName,
  };

  // Added and removed entries and sessions arrive and leave as a list change.
  const reload = async () => {
    const next = await getMealPlan(plan.id);
    changeList(() => {
      setPlan(next);
      router.refresh();
    });
  };

  const saveTemplate = async () => {
    const parsed = parseTemplateForm({ name, durationDays, people });
    const parsedRules = parseRules(rules);
    setPlanErrors(parsed.errors ?? {});
    setRulesErrors(parsedRules.errors ?? {});
    if (parsed.errors || parsedRules.errors) return;
    setSaving(true);
    setSaveError(null);
    try {
      await updateTemplate(plan.id, {
        name: parsed.template.name,
        description: description.trim() || null,
        durationDays: parsed.template.durationDays,
        people: parsed.template.people,
        rules: parsedRules.rules,
      });
      appToast.success("Template saved");
      await reload();
    } catch (error) {
      setSaveError(getErrorMessage(error, "Could not save the template"));
    } finally {
      setSaving(false);
    }
  };

  const savePlan = async (event: React.FormEvent) => {
    event.preventDefault();
    if (isTemplate) {
      await saveTemplate();
      return;
    }
    const parsedPlan = parsePlanForm({
      name,
      startDate,
      durationDays,
      people,
    });
    const parsedRules = parseRules(rules);
    setPlanErrors(parsedPlan.errors ?? {});
    setRulesErrors(parsedRules.errors ?? {});
    if (parsedPlan.errors || parsedRules.errors) return;
    setSaving(true);
    setSaveError(null);
    try {
      await updateMealPlan(plan.id, {
        name: parsedPlan.plan.name || null,
        description: description.trim() || null,
        startDate: parsedPlan.plan.startDate,
        durationDays: parsedPlan.plan.durationDays,
        people: parsedPlan.plan.people,
        rules: parsedRules.rules,
      });
      appToast.success("Plan saved");
      await reload();
    } catch (error) {
      setSaveError(getErrorMessage(error, "Could not save the plan"));
    } finally {
      setSaving(false);
    }
  };

  const submitEntry = async (draft: EntryDraft) => {
    const sortOrder =
      editing?.kind === "entry"
        ? editing.entry.sortOrder
        : (day?.slots.find((slot) => slot.slot === draft.slot)?.entries
            .length ?? 0);
    const request = toRequest(draft, sortOrder);
    if (typeof request === "string") throw new Error(request);
    if (editing?.kind === "entry")
      await updatePlanEntry(plan.id, editing.entry.id, request);
    else await addPlanEntry(plan.id, request);
    appToast.success(editing?.kind === "entry" ? "Entry saved" : "Entry added");
    setEditing(null);
    await reload();
  };

  // The confirmation dialog shows a failure itself and stays open.
  const removeEntry = async (entry: PlanEntry) => {
    await removePlanEntry(plan.id, entry.id);
    appToast.success(`${entryTitle(entry)} removed`);
    await reload();
  };

  const submitSession = async (value: {
    dayIndex: number;
    title: string;
    notes: string;
  }) => {
    const body = {
      dayIndex: value.dayIndex,
      title: value.title.trim(),
      notes: value.notes.trim() || null,
    };
    if (sessionEditing?.kind === "session")
      await updatePrepSession(plan.id, sessionEditing.session.id, body);
    else await addPrepSession(plan.id, body);
    appToast.success("Session saved");
    setSessionEditing(null);
    await reload();
  };

  const removeSession = async (session: PrepSession) => {
    await removePrepSession(plan.id, session.id);
    appToast.success(`${session.title} removed`);
    await reload();
  };

  const dayDate = day?.date ?? today;

  return (
    <div className="log-page space-y-10" data-testid="meal-plan-edit-page">
      <header className="log-page-header block!">
        <p className="text-sm">
          <Link href={backLink.href} className="text-link">
            {backLink.label}
          </Link>
        </p>
        <h1 className="mt-1">
          {isTemplate ? `Edit ${planName}` : "Edit plan"}
        </h1>
      </header>

      <form onSubmit={savePlan} className="space-y-6" noValidate>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field label="Name" error={planErrors.name}>
            <input
              id={`${id}-name`}
              type="text"
              className="input w-full"
              value={name}
              onChange={(event) => setName(event.target.value)}
            />
          </Field>
          <Field label="Description">
            <input
              id={`${id}-description`}
              type="text"
              className="input w-full"
              value={description}
              onChange={(event) => setDescription(event.target.value)}
            />
          </Field>
        </div>
        <PlanBasics
          values={{
            startDate: isTemplate ? undefined : startDate,
            durationDays,
            people,
            weeklyBudget: rules.weeklyBudget,
            dailyBudget: rules.dailyBudget,
          }}
          errors={{
            ...planErrors,
            weeklyBudget: rulesErrors.weeklyBudget,
            dailyBudget: rulesErrors.dailyBudget,
          }}
          onChange={(key, value) => {
            if (key === "startDate") setStartDate(value);
            else if (key === "durationDays") setDurationDays(value);
            else if (key === "people") setPeople(value);
            else setRules((current) => ({ ...current, [key]: value }));
          }}
          targets={rules}
          currency={rules.currency}
        />
        <RulesFields
          values={rules}
          errors={rulesErrors}
          durationDays={Number(durationDays) || plan.durationDays}
          onChange={setRules}
        />
        {saveError && <ErrorNote>{saveError}</ErrorNote>}
        <button
          type="submit"
          className="btn-primary min-h-11 w-full sm:w-auto"
          disabled={saving}
        >
          {isTemplate ? "Save template" : "Save plan"}
        </button>
      </form>

      <section aria-labelledby="entries-title">
        <header className="log-section-header">
          <h2 id="entries-title">Entries</h2>
          <button
            type="button"
            className="text-link text-sm"
            onClick={() => setEditing({ kind: "new" })}
          >
            Add entry
          </button>
        </header>
        <BudgetBar plan={plan} sticky />
        <div
          role="tablist"
          aria-label="Days"
          className="-mx-1 flex gap-1 overflow-x-auto border-b border-border px-1"
        >
          {plan.days.map((candidate) => (
            <button
              key={candidate.dayIndex}
              type="button"
              role="tab"
              aria-selected={candidate.dayIndex === dayIndex}
              className={`min-h-11 shrink-0 whitespace-nowrap border-b-2 px-3 text-sm ${candidate.dayIndex === dayIndex ? "border-foreground font-semibold" : "border-transparent text-muted-foreground"}`}
              onClick={() => setDayIndex(candidate.dayIndex)}
            >
              {dayLabel(candidate)}
            </button>
          ))}
        </div>
        {editing?.kind === "new" && (
          <EntryForm
            plan={plan}
            date={dayDate}
            title="New entry"
            initial={{
              dayIndex,
              slot: "DINNER",
              kind: "Recipe",
              item: null,
              amount: "",
              text: "",
              notes: "",
              prepSessionId: "",
            }}
            onSubmit={submitEntry}
            onCancel={() => setEditing(null)}
          />
        )}
        {day && day.entryCount === 0 && editing?.kind !== "new" && (
          <EmptyState>Nothing planned for this day.</EmptyState>
        )}
        {day?.slots.map((slot) => (
          <div className="mt-6" key={slot.slot}>
            <div className="meal-group-header">
              <h3>{slotLabel(slot.slot)}</h3>
            </div>
            <ul>
              {slot.entries.map((entry) => (
                <ViewTransition key={entry.id} {...rowMotion}>
                  {editing?.kind === "entry" &&
                  editing.entry.id === entry.id ? (
                    <li>
                      <EntryForm
                        plan={plan}
                        date={dayDate}
                        title={`Edit ${entryTitle(entry)}`}
                        initial={draftFrom(entry)}
                        onSubmit={submitEntry}
                        onCancel={() => setEditing(null)}
                      />
                    </li>
                  ) : (
                    <li className="ledger-row">
                      <span className="min-w-0 flex-1">
                        <span className="block font-medium break-words">
                          {entryTitle(entry)}
                        </span>
                        <span className="mt-0.5 block text-xs text-muted-foreground">
                          {[
                            entryQuantity(entry),
                            entry.nutrition
                              ? `${Math.round(entry.nutrition.calories)} kcal`
                              : null,
                            entry.notes,
                          ]
                            .filter(Boolean)
                            .join(" · ")}
                        </span>
                      </span>
                      <button
                        type="button"
                        className="btn-ghost btn-sm min-h-11"
                        aria-label={`Edit ${entryTitle(entry)}`}
                        onClick={() => setEditing({ kind: "entry", entry })}
                      >
                        Edit
                      </button>
                      <button
                        type="button"
                        className="btn-ghost-destructive btn-sm min-h-11"
                        aria-label={`Remove ${entryTitle(entry)}`}
                        onClick={() => setRemoving({ kind: "entry", entry })}
                      >
                        Remove
                      </button>
                    </li>
                  )}
                </ViewTransition>
              ))}
            </ul>
          </div>
        ))}
      </section>

      <CheaperSwaps plan={plan} onChanged={reload} />

      <section aria-labelledby="sessions-title">
        <header className="log-section-header">
          <h2 id="sessions-title">Cooking sessions</h2>
          <button
            type="button"
            className="text-link text-sm"
            onClick={() => setSessionEditing({ kind: "new" })}
          >
            Add session
          </button>
        </header>
        {sessionEditing?.kind === "new" && (
          <SessionForm
            plan={plan}
            title="New cooking session"
            initial={{ dayIndex, title: "", notes: "" }}
            onSubmit={submitSession}
            onCancel={() => setSessionEditing(null)}
          />
        )}
        {plan.prepSessions.length === 0 && sessionEditing?.kind !== "new" && (
          <EmptyState>
            No cooking sessions. Add one to group entries you cook at once.
          </EmptyState>
        )}
        <ul>
          {plan.prepSessions.map((session) =>
            sessionEditing?.kind === "session" &&
            sessionEditing.session.id === session.id ? (
              <li key={session.id}>
                <SessionForm
                  plan={plan}
                  title={`Edit ${session.title}`}
                  initial={{
                    dayIndex: session.dayIndex,
                    title: session.title,
                    notes: session.notes ?? "",
                  }}
                  onSubmit={submitSession}
                  onCancel={() => setSessionEditing(null)}
                />
              </li>
            ) : (
              <li key={session.id} className="ledger-row">
                <span className="min-w-0 flex-1">
                  <span className="block font-medium">{session.title}</span>
                  <span className="mt-0.5 block text-xs text-muted-foreground">
                    {session.date
                      ? formatPlanDate(session.date, {
                          weekday: "short",
                          day: "numeric",
                          month: "short",
                        })
                      : `Day ${session.dayIndex + 1}`}{" "}
                    · {session.entryCount}{" "}
                    {session.entryCount === 1 ? "entry" : "entries"}
                  </span>
                </span>
                <button
                  type="button"
                  className="btn-ghost btn-sm min-h-11"
                  aria-label={`Edit ${session.title}`}
                  onClick={() =>
                    setSessionEditing({ kind: "session", session })
                  }
                >
                  Edit
                </button>
                <button
                  type="button"
                  className="btn-ghost-destructive btn-sm min-h-11"
                  aria-label={`Remove ${session.title}`}
                  onClick={() => setRemoving({ kind: "session", session })}
                >
                  Remove
                </button>
              </li>
            ),
          )}
        </ul>
      </section>

      <ConfirmDialog
        open={removing !== null}
        onClose={() => setRemoving(null)}
        title={
          removing?.kind === "session"
            ? `Remove ${removing.session.title}?`
            : `Remove ${removing ? entryTitle(removing.entry) : "this entry"}?`
        }
        description={
          removing?.kind === "session"
            ? "The prep session is removed from this plan."
            : "The entry is removed from this day of the plan."
        }
        confirmLabel="Remove"
        pendingLabel="Removing…"
        errorFallback={
          removing?.kind === "session"
            ? "Could not remove the session"
            : "Could not remove the entry"
        }
        onConfirm={() =>
          removing?.kind === "session"
            ? removeSession(removing.session)
            : removing
              ? removeEntry(removing.entry)
              : undefined
        }
      />
    </div>
  );
}
