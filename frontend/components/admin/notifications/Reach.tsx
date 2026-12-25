import type { CampaignAudiencePreview } from "@/lib/api/admin-notifications";
import { CHANNELS } from "@/lib/admin-notifications/schema";

/** How many people it would reach, in all and on each channel. */
export function Reach({
  audience,
  error: audienceError,
}: {
  audience: CampaignAudiencePreview | null;
  error: string | null;
}) {
  return (
    <section aria-labelledby="campaign-reach" className="space-y-2">
      <h2 id="campaign-reach" className="text-[15px] font-semibold">
        Audience
      </h2>
      {audience ? (
        <div role="status" className="space-y-1 text-sm">
          <p>
            <strong className="tabular-nums" data-testid="campaign-reachable">
              {audience.reachable}
            </strong>{" "}
            {audience.reachable === 1 ? "person" : "people"} reachable of{" "}
            <span className="tabular-nums">{audience.matched}</span> matched
          </p>
          <p className="text-muted-foreground">{audience.label}</p>
          <ul className="text-muted-foreground">
            {audience.channels.map((c) => (
              <li key={c.channel} className="flex justify-between gap-4">
                <span>
                  {CHANNELS.find((x) => x.value === c.channel)?.label ??
                    c.channel}
                </span>
                <span className="tabular-nums">{c.reachable}</span>
              </li>
            ))}
          </ul>
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">
          {audienceError ?? "Counting…"}
        </p>
      )}
    </section>
  );
}
