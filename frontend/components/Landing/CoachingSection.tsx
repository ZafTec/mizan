import Link from "next/link";

type Axis = "N" | "W" | "M";

const CLIENTS: {
  name: string;
  status: string;
  stale: boolean;
  grants: Axis[];
}[] = [
  {
    name: "Selam T.",
    status: "Logged today · 6-day streak",
    stale: false,
    grants: ["N", "W"],
  },
  {
    name: "Dawit M.",
    status: "Nothing logged in 4 days",
    stale: true,
    grants: ["N", "M"],
  },
  {
    name: "Hanna G.",
    status: "Logged today · 31-day streak",
    stale: false,
    grants: ["N", "W", "M"],
  },
];

const AXIS_LABEL: Record<string, string> = {
  N: "Nutrition",
  W: "Workouts",
  M: "Measurements",
};

export function CoachingSection() {
  return (
    <section
      aria-labelledby="coaching-heading"
      className="border-t border-border py-16 sm:py-20"
    >
      <div className="grid grid-cols-1 items-center gap-12 lg:grid-cols-2 lg:gap-16">
        <div className="flex flex-col gap-4">
          <p className="eyebrow">For coaches</p>
          <h2
            id="coaching-heading"
            className="text-[2rem] font-medium leading-tight tracking-tight text-foreground sm:text-4xl"
          >
            Your clients&rsquo; real week, not a screenshot they remembered to
            send.
          </h2>
          <p className="text-[15px] leading-relaxed text-muted-foreground">
            Invite a client, they choose what to share, and you get the log as
            it happens — plus a chat thread that lives in the same place. Ask
            the assistant about one client and it answers from their data,
            billed to you, inside the same consent rules.
          </p>
          <Link
            href="/register?role=trainer"
            className="btn-primary mt-1 self-start"
          >
            See the coach view
          </Link>
        </div>

        <div className="card">
          <div className="flex items-center justify-between border-b border-border px-5 py-3.5">
            <span className="text-sm font-semibold text-foreground">
              Clients
            </span>
            <span className="tabular-nums text-[11.5px] text-muted-foreground">
              4 active
            </span>
          </div>
          {CLIENTS.map((client) => (
            <div
              key={client.name}
              className="flex items-center gap-3.5 border-b border-border px-5 py-3.5 last:border-b-0"
            >
              <div className="flex-1">
                <div className="text-[13.5px] font-medium text-foreground">
                  {client.name}
                </div>
                <div
                  className={`text-[11.5px] ${client.stale ? "text-destructive" : "text-muted-foreground"}`}
                >
                  {client.status}
                </div>
              </div>
              <div className="flex gap-1">
                {(["N", "W", "M"] as const).map((axis) => {
                  const shared = client.grants.includes(axis);
                  return (
                    <span
                      key={axis}
                      title={
                        shared
                          ? AXIS_LABEL[axis]
                          : `${AXIS_LABEL[axis]} not shared`
                      }
                      className={`flex h-5 w-5 items-center justify-center text-[10.5px] font-semibold ${
                        shared
                          ? "bg-teal-soft text-teal"
                          : "bg-hair text-muted-foreground"
                      }`}
                    >
                      {axis}
                    </span>
                  );
                })}
              </div>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
