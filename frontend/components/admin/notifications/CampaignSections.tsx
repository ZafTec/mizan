"use client";

import { useSyncExternalStore } from "react";
import { Field, FieldError } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import {
  CAMPAIGN_LIMITS,
  CHANNELS,
  DAYS,
  EVENTS,
  PLANS,
  SENDS,
  TRISTATE,
  type CampaignForm,
  type Tristate,
} from "@/lib/admin-notifications/schema";

export interface CampaignSectionProps {
  form: CampaignForm;
  errors: Record<string, string>;
  set: <K extends keyof CampaignForm>(key: K, value: CampaignForm[K]) => void;
  toggle: (key: "channels" | "plans" | "days", value: string) => void;
}

/** Its name, and whether it is a product message or news. */
export function CampaignBasics({ form, errors, set }: CampaignSectionProps) {
  return (
    <section aria-labelledby="campaign-basics" className="space-y-4">
      <h2 id="campaign-basics" className="text-lg font-semibold">
        Campaign
      </h2>
      <Field label="Name" error={errors.name}>
        <input
          id="campaign-name"
          className="input"
          value={form.name}
          maxLength={CAMPAIGN_LIMITS.name}
          onChange={(e) => set("name", e.target.value)}
        />
      </Field>
      <fieldset>
        <legend className="label">Purpose</legend>
        <div className="grid gap-1 sm:grid-cols-2">
          <label className="flex min-h-11 items-start gap-2 text-sm">
            <input
              type="radio"
              name="purpose"
              className="mt-1"
              checked={form.purpose === "lifecycle"}
              onChange={() => set("purpose", "lifecycle")}
            />
            <span>
              Lifecycle
              <span className="block text-muted-foreground">
                A product message, such as a welcome. Follows quiet hours.
              </span>
            </span>
          </label>
          <label className="flex min-h-11 items-start gap-2 text-sm">
            <input
              type="radio"
              name="purpose"
              className="mt-1"
              checked={form.purpose === "marketing"}
              onChange={() => set("purpose", "marketing")}
            />
            <span>
              News and offers
              <span className="block text-muted-foreground">
                Only people who turned them on. Carries a one-tap opt-out.
              </span>
            </span>
          </label>
        </div>
      </fieldset>
    </section>
  );
}

/** What it says, where it leads and which channels carry it. */
export function MessageSection({
  form,
  errors,
  set,
  toggle,
}: CampaignSectionProps) {
  const action = (index: number, key: "label" | "path", value: string) =>
    set(
      "actions",
      form.actions.map((a, i) => (i === index ? { ...a, [key]: value } : a)),
    );

  return (
    <section aria-labelledby="campaign-message" className="space-y-4">
      <h2 id="campaign-message" className="text-lg font-semibold">
        Message
      </h2>
      <p className="text-sm text-muted-foreground">
        <code>{"{firstName}"}</code> and <code>{"{appLink}"}</code> are filled
        in for each person.
      </p>
      <Field label="Title" error={errors.title}>
        <input
          id="campaign-title"
          className="input"
          value={form.title}
          maxLength={CAMPAIGN_LIMITS.title}
          onChange={(e) => set("title", e.target.value)}
        />
      </Field>
      <Field label="Body" error={errors.body}>
        <textarea
          id="campaign-body"
          rows={4}
          className="input"
          value={form.body}
          maxLength={CAMPAIGN_LIMITS.body}
          onChange={(e) => set("body", e.target.value)}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Opens">
          <input
            id="campaign-link"
            className="input"
            placeholder="/today"
            value={form.linkPath}
            onChange={(e) => set("linkPath", e.target.value)}
          />
        </Field>
        <Field label="Image address">
          <input
            id="campaign-image"
            className="input"
            placeholder="https://"
            value={form.imageUrl}
            onChange={(e) => set("imageUrl", e.target.value)}
          />
        </Field>
      </div>
      <fieldset className="space-y-2">
        <legend className="label">Buttons</legend>
        {form.actions.map((a, index) => (
          <div key={index} className="grid gap-2 sm:grid-cols-[1fr_1fr_auto]">
            <input
              className="input"
              aria-label={`Button ${index + 1} label`}
              placeholder="Label"
              maxLength={40}
              value={a.label}
              onChange={(e) => action(index, "label", e.target.value)}
            />
            <input
              className="input"
              aria-label={`Button ${index + 1} page`}
              placeholder="/meals"
              value={a.path}
              onChange={(e) => action(index, "path", e.target.value)}
            />
            <button
              type="button"
              className="btn-ghost-destructive btn-sm"
              onClick={() =>
                set(
                  "actions",
                  form.actions.filter((_, i) => i !== index),
                )
              }
            >
              Remove
            </button>
          </div>
        ))}
        {form.actions.length < 2 && (
          <button
            type="button"
            className="btn-secondary btn-sm"
            onClick={() =>
              set("actions", [...form.actions, { label: "", path: "" }])
            }
          >
            Add a button
          </button>
        )}
      </fieldset>
      <fieldset>
        <legend className="label">Channels</legend>
        <div className="grid grid-cols-2 gap-1 sm:grid-cols-4">
          {CHANNELS.map((c) => (
            <label
              key={c.value}
              className="flex min-h-11 items-center gap-2 text-sm"
            >
              <input
                type="checkbox"
                checked={form.channels.includes(c.value)}
                onChange={() => toggle("channels", c.value)}
              />
              {c.label}
            </label>
          ))}
        </div>
        {errors.channels && <FieldError>{errors.channels}</FieldError>}
      </fieldset>
    </section>
  );
}

let zoneCache: { value: string; label: string }[] | null = null;
const NO_ZONES: { value: string; label: string }[] = [
  { value: "UTC", label: "UTC" },
];
function zoneOptions() {
  if (zoneCache) return zoneCache;
  try {
    const all =
      (
        Intl as unknown as { supportedValuesOf?: (k: string) => string[] }
      ).supportedValuesOf?.("timeZone") ?? [];
    zoneCache = [
      { value: "UTC", label: "UTC" },
      ...all.filter((z) => z !== "UTC").map((z) => ({ value: z, label: z })),
    ];
  } catch {
    zoneCache = NO_ZONES;
  }
  return zoneCache;
}
const noSubscription = () => () => {};

/** When it goes out: once, on a schedule or after an event. */
export function TimingSection({
  form,
  errors,
  set,
  toggle,
}: CampaignSectionProps) {
  const zones = useSyncExternalStore(
    noSubscription,
    zoneOptions,
    () => NO_ZONES,
  );

  return (
    <section aria-labelledby="campaign-timing" className="space-y-4">
      <h2 id="campaign-timing" className="text-lg font-semibold">
        When
      </h2>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Sends">
          <Select
            options={SENDS}
            value={form.send}
            onChange={(v) => set("send", v)}
          />
        </Field>
        {form.send !== "now" && form.send !== "event" && (
          <Field label="Clock">
            <Select
              options={zones}
              value={form.timeZoneId}
              onChange={(v) => set("timeZoneId", v)}
              searchable
              searchLabel="Find a time zone"
            />
          </Field>
        )}
      </div>
      {(form.send === "once" || form.send === "every") && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={form.send === "once" ? "Date" : "Starting"}>
            <input
              id="campaign-date"
              type="date"
              className="input"
              value={form.date}
              onChange={(e) => set("date", e.target.value)}
            />
          </Field>
          <Field label="Time">
            <input
              id="campaign-time"
              type="time"
              className="input"
              value={form.time}
              onChange={(e) => set("time", e.target.value)}
            />
          </Field>
        </div>
      )}
      {(form.send === "daily" || form.send === "days") && (
        <Field className="max-w-48" label="Time">
          <input
            id="campaign-time"
            type="time"
            className="input"
            value={form.time}
            onChange={(e) => set("time", e.target.value)}
          />
        </Field>
      )}
      {form.send === "days" && (
        <fieldset>
          <legend className="label">Days</legend>
          <div className="flex flex-wrap gap-x-4 gap-y-1">
            {DAYS.map((d) => (
              <label
                key={d}
                className="flex min-h-11 items-center gap-2 text-sm capitalize"
              >
                <input
                  type="checkbox"
                  checked={form.days.includes(d)}
                  onChange={() => toggle("days", d)}
                />
                {d}
              </label>
            ))}
          </div>
        </fieldset>
      )}
      {form.send === "every" && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Every how many days" error={errors.everyDays}>
            <input
              id="campaign-every-days"
              inputMode="numeric"
              className="input"
              value={form.everyDays}
              onChange={(e) => set("everyDays", e.target.value)}
            />
          </Field>
          <Field label="Or every how many hours" error={errors.everyHours}>
            <input
              id="campaign-every-hours"
              inputMode="numeric"
              className="input"
              value={form.everyHours}
              onChange={(e) => set("everyHours", e.target.value)}
            />
          </Field>
        </div>
      )}
      {form.send === "event" && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Event">
            <Select
              options={EVENTS}
              value={form.event}
              onChange={(v) => set("event", v)}
            />
          </Field>
          <Field label="Days" error={errors.eventDays}>
            <input
              id="campaign-event-days"
              inputMode="numeric"
              className="input"
              value={form.eventDays}
              onChange={(e) => set("eventDays", e.target.value)}
            />
          </Field>
        </div>
      )}
    </section>
  );
}

/** Who gets it. An empty filter matches everyone. */
export function AudienceSection({
  form,
  errors,
  set,
  toggle,
}: CampaignSectionProps) {
  return (
    <section aria-labelledby="campaign-audience" className="space-y-4">
      <h2 id="campaign-audience" className="text-lg font-semibold">
        Who
      </h2>
      <p className="text-sm text-muted-foreground">
        Every filter left empty matches everyone.
      </p>
      <fieldset>
        <legend className="label">Plans</legend>
        <div className="flex flex-wrap gap-x-4 gap-y-1">
          {PLANS.map((p) => (
            <label
              key={p.value}
              className="flex min-h-11 items-center gap-2 text-sm"
            >
              <input
                type="checkbox"
                checked={form.plans.includes(p.value)}
                onChange={() => toggle("plans", p.value)}
              />
              {p.label}
            </label>
          ))}
        </div>
      </fieldset>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Signed up from">
          <input
            id="campaign-from"
            type="date"
            className="input"
            value={form.signedUpFrom}
            onChange={(e) => set("signedUpFrom", e.target.value)}
          />
        </Field>
        <Field label="Signed up until">
          <input
            id="campaign-to"
            type="date"
            className="input"
            value={form.signedUpTo}
            onChange={(e) => set("signedUpTo", e.target.value)}
          />
        </Field>
        <Field label="Inactive for at least (days)" error={errors.inactiveDays}>
          <input
            id="campaign-inactive"
            inputMode="numeric"
            className="input"
            value={form.inactiveDays}
            onChange={(e) => set("inactiveDays", e.target.value)}
          />
        </Field>
        <Field label="Time zones">
          <input
            id="campaign-zones"
            className="input"
            placeholder="Africa/Addis_Ababa, Europe/London"
            value={form.timeZones}
            onChange={(e) => set("timeZones", e.target.value)}
          />
        </Field>
        <Field label="Linked to Telegram">
          <Select
            options={TRISTATE}
            value={form.telegramLinked}
            onChange={(v) => set("telegramLinked", v as Tristate)}
          />
        </Field>
        <Field label="In a household">
          <Select
            options={TRISTATE}
            value={form.hasHousehold}
            onChange={(v) => set("hasHousehold", v as Tristate)}
          />
        </Field>
      </div>
    </section>
  );
}
