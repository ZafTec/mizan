"use client";

import { useId, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  applyTemplate,
  applyTemplateForClient,
  createMealPlan,
  createPlanForClient,
  type Template,
} from "@/lib/api/mealPlans";
import {
  emptyRulesForm,
  parseBudget,
  parsePlanForm,
  parseRules,
  type PlanFormErrors,
  type RulesFormErrors,
  type RulesFormValues,
} from "@/lib/planning/rules";
import { appToast, getErrorMessage } from "@/lib/toast";
import PlanBasics, { type PlanBasicsValues } from "./PlanBasics";
import RulesFields from "./RulesFields";
import { slugOf } from "@/lib/slug";

const budgetErrors = (errors: RulesFormErrors) => ({
  weeklyBudget: errors.weeklyBudget,
  dailyBudget: errors.dailyBudget,
});

/** The template's own targets, so its budget is checked against what its days are held to. */
function targetsOf(template: Template) {
  const text = (value: number | null | undefined) =>
    value == null ? "" : String(value);
  return {
    macroMode: template.rules.macroMode,
    targetCalories: text(template.rules.targetCalories),
    targetProtein: text(template.rules.targetProtein),
    maxCarbs: text(template.rules.maxCarbs),
    targetFat: text(template.rules.targetFat),
  };
}

/**
 * A new plan: from a template with a start date, or empty with its own rules.
 * The same form drafts a plan for a client when `clientId` is set, from the
 * coach's templates (their own and the global ones) or empty; households do
 * not apply there, since the draft belongs to the client.
 */
export default function NewPlanForm({
  templates,
  household,
  today,
  clientId,
  clientSlug,
  clientName,
}: {
  templates: Template[];
  household: { id: string; name: string } | null;
  today: string;
  clientId?: string;
  /** Names the client in the link back (#284). */
  clientSlug?: string;
  clientName?: string;
}) {
  const router = useRouter();
  const id = useId();
  const forClient = Boolean(clientId);
  const [mode, setMode] = useState<"template" | "empty">(
    templates.length > 0 ? "template" : "empty",
  );
  const [templateId, setTemplateId] = useState(templates[0]?.id ?? "");
  const [name, setName] = useState("");
  const [startDate, setStartDate] = useState(today);
  const [durationDays, setDurationDays] = useState("7");
  // Null until typed: a template says how many it was written for.
  const [people, setPeople] = useState<string | null>(null);
  // A template's budget is used unless the person plans without one or types their own.
  const [declined, setDeclined] = useState(false);
  const [shared, setShared] = useState(false);
  const [rules, setRules] = useState<RulesFormValues>(emptyRulesForm);
  const [planErrors, setPlanErrors] = useState<PlanFormErrors>({});
  const [rulesErrors, setRulesErrors] = useState<RulesFormErrors>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);
  const template = templates.find((item) => item.id === templateId);
  const peopleValue =
    people ?? String((mode === "template" && template?.people) || 1);
  const templateHasBudget =
    template?.rules.weeklyBudget != null || template?.rules.dailyBudget != null;

  const setBasic = (key: keyof PlanBasicsValues, value: string) => {
    if (key === "startDate") setStartDate(value);
    else if (key === "durationDays") setDurationDays(value);
    else if (key === "people") setPeople(value);
    else setRules((current) => ({ ...current, [key]: value }));
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    if (mode === "template") {
      if (!template) {
        setError("Choose a template.");
        return;
      }
      const parsed = parsePlanForm({
        name,
        startDate,
        durationDays: 1,
        people: peopleValue,
      });
      const parsedBudget = parseBudget(rules);
      setPlanErrors(parsed.errors ?? {});
      setRulesErrors(parsedBudget.errors ?? {});
      if (parsed.errors || !parsedBudget.budget) return;
      const { weekly, daily } = parsedBudget.budget;
      // Left out, the API takes the template's budget for these people; an empty one means none.
      const budget =
        weekly !== null || daily !== null || declined
          ? { weekly, daily }
          : undefined;
      setBusy(true);
      try {
        if (clientId) {
          await applyTemplateForClient(clientId, {
            templateId: template.id,
            startDate: parsed.plan.startDate,
            name: parsed.plan.name || null,
            people: parsed.plan.people,
            budget,
          });
          appToast.success(`Draft sent to ${clientName ?? "your client"}`);
          setSent(true);
          return;
        }
        const created = await applyTemplate(template.id, {
          startDate: parsed.plan.startDate,
          householdId: shared && household ? household.id : null,
          name: parsed.plan.name || null,
          people: parsed.plan.people,
          budget,
          makeShoppingList: true,
        });
        appToast.success(
          created.shoppingListId
            ? `${created.name ?? "Plan"} and its shopping list are ready`
            : `${created.name ?? "Plan"} created`,
        );
        router.push(`/meal-plan/${slugOf(created)}`);
      } catch (caught) {
        setError(getErrorMessage(caught, "Could not create the plan"));
        setBusy(false);
      }
      return;
    }
    const parsedPlan = parsePlanForm({
      name,
      startDate,
      durationDays,
      people: peopleValue,
    });
    const parsedRules = parseRules(rules);
    setPlanErrors(parsedPlan.errors ?? {});
    setRulesErrors(parsedRules.errors ?? {});
    if (parsedPlan.errors || parsedRules.errors) return;
    setBusy(true);
    try {
      const body = {
        name: parsedPlan.plan.name || null,
        startDate: parsedPlan.plan.startDate,
        durationDays: parsedPlan.plan.durationDays,
        people: parsedPlan.plan.people,
        makeShoppingList: true,
        householdId: shared && household ? household.id : null,
        rules: parsedRules.rules,
        entries: [],
        prepSessions: [],
      };
      const created = clientId
        ? await createPlanForClient(clientId, body)
        : await createMealPlan(body);
      if (clientId) {
        appToast.success(`Draft sent to ${clientName ?? "your client"}`);
        setSent(true);
        return;
      }
      appToast.success(`${created.name ?? "Plan"} created`);
      router.push(`/meal-plan/${slugOf(created)}`);
    } catch (caught) {
      setError(getErrorMessage(caught, "Could not create the plan"));
      setBusy(false);
    }
  };

  if (sent && clientId)
    return (
      <p role="status" className="log-empty">
        Draft sent to {clientName ?? "your client"}.{" "}
        <Link
          href={`/trainer/clients/${clientSlug ?? clientId}`}
          className="text-link"
        >
          Back to {clientName ?? "the client"}
        </Link>
      </p>
    );

  return (
    <form
      id="manual-plan"
      onSubmit={submit}
      className="scroll-mt-6 space-y-8"
      noValidate
    >
      {!forClient && (
        <header className="log-section-header">
          <h2>Or set it up yourself</h2>
        </header>
      )}
      {templates.length > 0 && (
        <div
          role="radiogroup"
          aria-label="Start from"
          className="flex flex-wrap gap-2"
        >
          {(
            [
              ["template", "From a template"],
              ["empty", "Empty plan"],
            ] as const
          ).map(([value, label]) => (
            <label
              key={value}
              className={`flex min-h-11 cursor-pointer items-center gap-2 border px-4 text-sm font-medium ${mode === value ? "border-foreground" : "border-border"}`}
            >
              <input
                type="radio"
                name={`${id}-mode`}
                value={value}
                checked={mode === value}
                onChange={() => setMode(value)}
                className="accent-teal"
              />
              {label}
            </label>
          ))}
        </div>
      )}

      {mode === "template" && (
        <section aria-labelledby={`${id}-templates`}>
          <h3 id={`${id}-templates`} className="mb-3 text-base font-semibold">
            Template
          </h3>
          <div role="radiogroup" aria-label="Templates">
            {" "}
            <ul>
              {templates.map((item) => (
                <li key={item.id}>
                  <label className="ledger-row cursor-pointer">
                    <input
                      type="radio"
                      name={`${id}-template`}
                      value={item.id}
                      checked={templateId === item.id}
                      onChange={() => setTemplateId(item.id)}
                      className="h-4 w-4 accent-teal"
                    />
                    <span className="min-w-0 flex-1">
                      <span className="block font-medium">{item.name}</span>
                      {item.description && (
                        <span className="mt-0.5 block text-sm text-muted-foreground">
                          {item.description}
                        </span>
                      )}
                    </span>
                    <span className="tabular-nums whitespace-nowrap text-sm text-muted-foreground">
                      {item.durationDays} days · {item.entryCount} entries
                    </span>
                  </label>
                </li>
              ))}
            </ul>
          </div>
        </section>
      )}

      <section className="space-y-5">
        <div>
          <label htmlFor={`${id}-name`} className="label">
            Name
          </label>
          <input
            id={`${id}-name`}
            type="text"
            className="input w-full"
            value={name}
            onChange={(event) => setName(event.target.value)}
            placeholder={
              template?.name ??
              (forClient ? `Plan for ${clientName ?? "client"}` : "This week")
            }
            aria-invalid={planErrors.name ? true : undefined}
          />
          {planErrors.name && (
            <p className="input-error mt-1 text-sm">{planErrors.name}</p>
          )}
        </div>
        <PlanBasics
          values={{
            startDate,
            durationDays,
            people: peopleValue,
            weeklyBudget: rules.weeklyBudget,
            dailyBudget: rules.dailyBudget,
          }}
          errors={{ ...planErrors, ...budgetErrors(rulesErrors) }}
          onChange={setBasic}
          fixedDays={mode === "template" ? template?.durationDays : undefined}
          template={
            mode === "template" && template && templateHasBudget
              ? {
                  templateId: template.id,
                  declined,
                  onDecline: setDeclined,
                }
              : undefined
          }
          targets={
            mode === "template" ? template && targetsOf(template) : rules
          }
          unchecked={
            forClient
              ? `In ${clientName ?? "your client"}'s currency. The draft shows them what it costs.`
              : undefined
          }
        />
        {household && !forClient && (
          <label className="flex min-h-11 items-center gap-3 text-sm">
            <input
              type="checkbox"
              className="h-5 w-5 accent-teal"
              checked={shared}
              onChange={(event) => setShared(event.target.checked)}
            />
            Share with {household.name}
          </label>
        )}
      </section>

      {mode === "empty" && (
        <RulesFields
          values={rules}
          errors={rulesErrors}
          durationDays={Number(durationDays) || 1}
          onChange={setRules}
        />
      )}

      {error && (
        <p role="alert" className="input-error text-sm">
          {error}
        </p>
      )}

      <button
        type="submit"
        className="btn-primary min-h-11 w-full sm:w-auto"
        disabled={busy}
      >
        {forClient ? "Send draft" : "Create plan"}
      </button>
    </form>
  );
}
