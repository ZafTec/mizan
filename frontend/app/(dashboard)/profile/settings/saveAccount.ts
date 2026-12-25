import { clientApi } from "@/lib/api.client";

/** One PUT /api/Users/me for the account fields; the users table has a single owner. */
export function saveAccount(body: {
  name?: string | null;
  image?: string | null;
}) {
  return clientApi("/api/Users/me", { method: "PUT", body });
}
