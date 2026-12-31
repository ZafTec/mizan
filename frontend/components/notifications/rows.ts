import type { Notification } from "@/lib/api/notifications";

const BADGE = "achievement_unlocked";
const BADGE_TITLE = "Achievement unlocked: ";

/** One row of the panel. `item` is the newest of `all`. */
export interface NotificationRow {
  item: Notification;
  all: Notification[];
  title: string;
  detail: string | null;
  facts: Notification["facts"];
  actions: Notification["actions"];
  unread: boolean;
}

/** A badge takes two lines, and the badges of one day share the row of the newest. */
export function inRows(items: Notification[]): NotificationRow[] {
  const rows = Map.groupBy(items, (item) =>
    item.type === BADGE
      ? `badges ${new Date(item.createdAt).toDateString()}`
      : item.id,
  );
  return [...rows.values()].map((all) => {
    const [item] = all;
    const unread = all.some(({ readAt }) => !readAt);
    if (item.type !== BADGE) {
      const { title, body, facts, actions } = item;
      return { item, all, title, detail: body ?? null, facts, actions, unread };
    }
    const names = all.map(({ title }) => title.replace(BADGE_TITLE, ""));
    const points = item.facts.find(({ label }) => label === "Points")?.value;
    const [title, detail] =
      all.length > 1
        ? [`${all.length} badges earned`, names.join(", ")]
        : [names[0], [item.body, points].filter(Boolean).join(" · ")];
    return { item, all, title, detail, facts: [], actions: [], unread };
  });
}
