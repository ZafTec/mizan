"use client";

import { useSaveStatus } from "@/lib/hooks/useSaveStatus";
import { NotificationSettings } from "@/components/notifications/NotificationSettings";
import { ReminderSettings } from "@/components/reminders/ReminderSettings";
import { Section, LinkRow, SavedNote } from "./SettingsSection";

export function AppsSection() {
  return (
    <Section id="apps" title="Connected apps">
      <LinkRow
        href="/profile/settings/telegram"
        title="Telegram"
        detail="Log meals from a photo, see today's plan and get notifications in the chat."
        action="Manage"
      />
      <LinkRow
        href="/profile/mcp"
        title="AI apps"
        detail="Claude and other assistants you connect, and what each may do."
        action="Permissions"
      />
      <LinkRow
        href="/profile/household"
        title="Household"
        detail="Share meal plans and shopping lists with the people you live with."
        action="Manage"
      />
    </Section>
  );
}

export function NotificationsSection() {
  const status = useSaveStatus();
  return (
    <Section
      id="notifications"
      title="Notifications"
      aside={<SavedNote text={status.text} />}
      lead="Choose what reaches each channel. News and offers stay off until you turn them on."
    >
      <NotificationSettings status={status} />
    </Section>
  );
}

export function RemindersSection() {
  const status = useSaveStatus();
  return (
    <Section
      id="reminders"
      title="Reminders"
      aside={<SavedNote text={status.text} />}
      lead="Your own reminders to train, measure, prep or log. They follow your choices for reminders above."
    >
      <ReminderSettings status={status} />
    </Section>
  );
}
