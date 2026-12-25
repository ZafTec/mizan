"use client";

import { useState } from "react";
import { Button } from "@/components/ui/button";
import { DialogBody, DialogFooter } from "@/components/ui/dialog";
import { Select } from "@/components/ui/select";
import { ToggleRow } from "@/components/ui/toggle-row";
import type { CreateReminder, ReminderSchedule } from "@/lib/api/reminders";
import { Field } from "@/components/ui/field";

/** What the person can pick. The API words the summary and refuses what its rules do not allow. */
export const KIND_OPTIONS = [
  { value: "workout", label: "Workout" },
  { value: "measurement", label: "Measurements" },
  { value: "meal_log", label: "Log a meal" },
  { value: "custom", label: "Something else" },
] as const;

const REPEAT_OPTIONS = [
  { value: "daily", label: "Every day" },
  { value: "weekdays", label: "Weekdays" },
  { value: "weekends", label: "Weekends" },
  { value: "monthly", label: "Once a month" },
  { value: "once", label: "Once" },
  { value: "hours", label: "Every few hours" },
] as const;

type Repeat = (typeof REPEAT_OPTIONS)[number]["value"];

/** The channels a reminder can go out on, by the API's names. Each still follows the person's choices for reminders. */
const CHANNEL_OPTIONS = [
  {
    value: "inApp",
    label: "In the app",
    description: "In your notifications list.",
  },
  {
    value: "telegram",
    label: "Telegram",
    description: "A message from the bot, once Telegram is linked.",
  },
  {
    value: "push",
    label: "Push",
    description: "On a phone with the app installed.",
  },
  {
    value: "email",
    label: "Email",
    description: "To your address, when email is on for reminders.",
  },
] as const;

type Channel = (typeof CHANNEL_OPTIONS)[number]["value"];

const TIMES = Array.from({ length: 48 }, (_, index) => {
  const value = `${String(Math.floor(index / 2)).padStart(2, "0")}:${index % 2 ? "30" : "00"}`;
  return { value, label: value };
});

const HOURS = ["1", "2", "3", "4", "6", "8", "12"].map((value) => ({
  value,
  label: value === "1" ? "Every hour" : `Every ${value} hours`,
}));

const ORDINALS = ["first", "second", "third", "fourth", "last"] as const;
const WEEKDAYS = [
  ["sun", "Sunday"],
  ["mon", "Monday"],
  ["tue", "Tuesday"],
  ["wed", "Wednesday"],
  ["thu", "Thursday"],
  ["fri", "Friday"],
  ["sat", "Saturday"],
] as const;
const DATE_SUFFIX: Record<string, string> = {
  "1": "st",
  "2": "nd",
  "3": "rd",
  "21": "st",
  "22": "nd",
  "23": "rd",
};

/** Which day of the month: a date (31 is the API's last day) or a weekday in a week, as "date:15" or "first:sun". */
const MONTH_DAYS = [
  ...ORDINALS.flatMap((week) =>
    WEEKDAYS.map(([day, name]) => ({
      value: `${week}:${day}`,
      label: `The ${week} ${name}`,
    })),
  ),
  ...Array.from({ length: 30 }, (_, index) => {
    const date = String(index + 1);
    return {
      value: `date:${date}`,
      label: `The ${date}${DATE_SUFFIX[date] ?? "th"}`,
    };
  }),
  { value: "date:31", label: "The last day" },
];

const LEADS = [
  { value: "30", label: "30 minutes before" },
  { value: "60", label: "1 hour before" },
  { value: "120", label: "2 hours before" },
  { value: "1440", label: "The day before" },
];

/** The picked repeat as the API's schedule. */
function schedule(
  repeat: Repeat,
  time: string,
  date: string,
  hours: string,
  monthDay: string,
): ReminderSchedule {
  switch (repeat) {
    case "monthly": {
      const [week, day] = monthDay.split(":");
      return week === "date"
        ? { repeat: "monthly", time, dayOfMonth: Number(day) }
        : { repeat: "monthly", time, week, days: [day] };
    }
    case "weekdays":
      return {
        repeat: "days",
        time,
        days: ["mon", "tue", "wed", "thu", "fri"],
      };
    case "weekends":
      return { repeat: "days", time, days: ["sat", "sun"] };
    case "once":
      return { repeat: "once", time, date: date || null };
    case "hours":
      return { repeat: "every", everyHours: Number(hours) };
    default:
      return { repeat: "daily", time };
  }
}

/**
 * The fields of a reminder, for Settings and for each "Remind me" button. A pre-cook reminder asks
 * when the prep starts and how long before; the others ask how often and when.
 */
export function ReminderForm({
  base,
  chooseKind = false,
  submitLabel = "Set reminder",
  busy,
  onSubmit,
  onCancel,
  inDialog = false,
}: {
  /** What the place it was opened from already knows: the kind and what it is tied to. */
  base: CreateReminder;
  chooseKind?: boolean;
  submitLabel?: string;
  busy?: boolean;
  onSubmit: (request: CreateReminder) => void;
  onCancel?: () => void;
  /** Inside a dialog the fields scroll and the actions stay in its footer. */
  inDialog?: boolean;
}) {
  const [kind, setKind] = useState(base.kind);
  const [title, setTitle] = useState(base.title ?? "");
  const [repeat, setRepeat] = useState<Repeat>("daily");
  const [time, setTime] = useState("07:00");
  const [date, setDate] = useState("");
  const [hours, setHours] = useState("2");
  const [monthDay, setMonthDay] = useState("first:sun");
  const [prepTime, setPrepTime] = useState(base.prepTime ?? "18:00");
  const [lead, setLead] = useState(String(base.leadMinutes ?? 60));
  const [channels, setChannels] = useState<string[]>(
    base.channels ?? CHANNEL_OPTIONS.map((option) => option.value),
  );
  const preCook = kind === "pre_cook";

  function submit(event: React.FormEvent) {
    event.preventDefault();
    onSubmit({
      ...base,
      kind,
      title: title.trim() || null,
      channels: CHANNEL_OPTIONS.map((option) => option.value).filter(
        (value: Channel) => channels.includes(value),
      ),
      ...(preCook
        ? { prepTime, leadMinutes: Number(lead), schedule: undefined }
        : { schedule: schedule(repeat, time, date, hours, monthDay) }),
    });
  }

  return (
    <form
      onSubmit={submit}
      className={inDialog ? "flex min-h-0 flex-1 flex-col gap-4" : "space-y-4"}
      data-testid="reminder-form"
    >
      <Fields inDialog={inDialog}>
        {chooseKind && (
          <Field label="Remind me about">
            <Select
              id="reminder-kind"
              value={kind}
              onChange={setKind}
              options={KIND_OPTIONS}
              searchable={false}
            />
          </Field>
        )}
        <Field
          label={
            kind === "custom" ? "What to remind you about" : "Title (optional)"
          }
        >
          <input
            id="reminder-title"
            className="input"
            value={title}
            maxLength={120}
            required={kind === "custom"}
            onChange={(event) => setTitle(event.target.value)}
          />
        </Field>
        {preCook ? (
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Prep starts at">
              <Select
                id="reminder-prep-time"
                value={prepTime}
                onChange={setPrepTime}
                options={TIMES}
                searchable={false}
              />
            </Field>
            <Field label="Remind me">
              <Select
                id="reminder-lead"
                value={lead}
                onChange={setLead}
                options={LEADS}
                searchable={false}
              />
            </Field>
          </div>
        ) : (
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="How often">
              <Select
                id="reminder-repeat"
                value={repeat}
                onChange={(next) => setRepeat(next as Repeat)}
                options={REPEAT_OPTIONS}
                searchable={false}
              />
            </Field>
            {repeat === "hours" ? (
              <Field label="Interval">
                <Select
                  id="reminder-hours"
                  value={hours}
                  onChange={setHours}
                  options={HOURS}
                  searchable={false}
                />
              </Field>
            ) : (
              <Field label="At">
                <Select
                  id="reminder-time"
                  value={time}
                  onChange={setTime}
                  options={TIMES}
                  searchable={false}
                />
              </Field>
            )}
            {repeat === "monthly" && (
              <Field label="On">
                <Select
                  id="reminder-month-day"
                  value={monthDay}
                  onChange={setMonthDay}
                  options={MONTH_DAYS}
                />
              </Field>
            )}
            {repeat === "once" && (
              <Field label="On">
                <input
                  id="reminder-date"
                  className="input"
                  type="date"
                  value={date}
                  required
                  onChange={(event) => setDate(event.target.value)}
                />
              </Field>
            )}
          </div>
        )}
        <fieldset className="border-b border-border">
          <legend className="mb-1.5 text-sm font-medium">Send it to</legend>
          {CHANNEL_OPTIONS.map((option) => (
            <ToggleRow
              key={option.value}
              label={option.label}
              description={option.description}
              checked={channels.includes(option.value)}
              onChange={(on) =>
                setChannels((current) =>
                  on
                    ? [...current, option.value]
                    : current.filter((value) => value !== option.value),
                )
              }
            />
          ))}
        </fieldset>
      </Fields>
      <Actions inDialog={inDialog}>
        {onCancel && (
          <Button type="button" variant="ghost" onClick={onCancel}>
            Cancel
          </Button>
        )}
        <Button type="submit" disabled={busy}>
          {busy ? "Saving…" : submitLabel}
        </Button>
      </Actions>
    </form>
  );
}

function Fields({
  inDialog,
  children,
}: {
  inDialog: boolean;
  children: React.ReactNode;
}) {
  return inDialog ? (
    <DialogBody className="space-y-4">{children}</DialogBody>
  ) : (
    <>{children}</>
  );
}

function Actions({
  inDialog,
  children,
}: {
  inDialog: boolean;
  children: React.ReactNode;
}) {
  return inDialog ? (
    <DialogFooter>{children}</DialogFooter>
  ) : (
    <div className="flex flex-wrap justify-end gap-2 pt-1">{children}</div>
  );
}
