import { GLASS_ML, MAX_DRINK_ML, logDrink } from "@/lib/api/hydration";
import { isLogDate } from "@/lib/log-date";

/** Where the glasses were counted before the account kept them (#88): one key a day, a number of glasses. */
const PREFIX = "mizan-hydration-";

/**
 * Moves the glasses this browser counted into the hydration log, each day once: the key is the day's, so a move
 * that was cut off and runs again adds nothing twice. True when something was moved.
 */
export async function moveLocalGlasses(today: string): Promise<boolean> {
  let days: string[];
  try {
    days = Object.keys(window.localStorage).filter((key) =>
      key.startsWith(PREFIX),
    );
  } catch {
    return false;
  }
  let moved = false;
  for (const key of days) {
    const date = key.slice(PREFIX.length);
    const glasses = Number.parseInt(window.localStorage.getItem(key) ?? "", 10);
    if (glasses > 0 && isLogDate(date) && date <= today) {
      const volumeMl = Math.min(glasses * GLASS_ML, MAX_DRINK_ML);
      await logDrink({ volumeMl, date }, `glasses-${date}`);
      moved = true;
    }
    window.localStorage.removeItem(key);
  }
  return moved;
}
