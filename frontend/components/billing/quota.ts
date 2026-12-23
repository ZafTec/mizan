/** One daily allowance as the billing page draws it. */
export interface QuotaReading {
  /** The bar's length, 0 to 1. */
  share: number;
  /** Used against the limit, in words: the bar never says it alone. */
  text: string;
  /** What the state is, in words, when it is not simply "some left". */
  state: string | null;
}

/**
 * Reads a quota the API returned. A limit of 0 means the plan does not
 * include it; the count is shown as the API sent it, clamped only for the
 * bar's length.
 */
export function readQuota(used: number, limit: number): QuotaReading {
  const spent = Math.max(0, used);
  if (limit <= 0) return { share: 0, text: "Not on your plan", state: null };
  const text = `${spent.toLocaleString()} of ${limit.toLocaleString()}`;
  return {
    share: Math.min(1, spent / limit),
    text,
    state: spent >= limit ? "Used up" : null,
  };
}
