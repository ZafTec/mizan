import Link from "next/link";
import { redirect } from "next/navigation";
import { getUserServer } from "@/helper/session";
import { serverApi } from "@/lib/api.server";
import MessagingThread from "@/components/Messaging/MessagingThread";
import type { MyTrainerDto, TrainerClientDto } from "@/types/api-contracts";

export const dynamic = "force-dynamic";

interface ConversationSummary {
  relationshipId: string;
  otherPartyId: string;
  /** Names the conversation in `?with=` (#284). */
  otherPartySlug: string;
  otherPartyName: string;
  otherPartyImage: string | null;
  otherPartyRoleLabel: string;
  status: string;
  canMessage: boolean;
}

async function loadMyTrainer(): Promise<ConversationSummary | null> {
  try {
    const data = await serverApi<MyTrainerDto | null>(
      "/api/Trainers/my-trainer",
    );
    if (!data) return null;
    return {
      relationshipId: data.relationshipId,
      otherPartyId: data.trainerId,
      otherPartySlug: data.trainerSlug || data.trainerId,
      otherPartyName: data.trainerName || data.trainerEmail || "Your coach",
      otherPartyImage: data.trainerImage ?? null,
      otherPartyRoleLabel: "Coach",
      status: data.status,
      canMessage: data.canMessage,
    };
  } catch {
    return null;
  }
}

async function loadTrainerClients(): Promise<ConversationSummary[]> {
  try {
    const data = await serverApi<{ items: TrainerClientDto[] }>(
      "/api/Trainers/clients",
    );
    return (data?.items ?? []).map((c) => ({
      relationshipId: c.relationshipId,
      otherPartyId: c.clientId,
      otherPartySlug: c.clientSlug || c.clientId,
      otherPartyName: c.clientName || c.clientEmail || "Client",
      otherPartyImage: null,
      otherPartyRoleLabel: "Client",
      status: c.status,
      canMessage: c.canMessage,
    }));
  } catch {
    return [];
  }
}

export default async function MessagingPage({
  searchParams,
}: {
  searchParams: Promise<{ with?: string; r?: string }>;
}) {
  const user = await getUserServer();
  // `?with=` names the other person by slug; `?r=` is an older link by relationship id (#284).
  const { with: selectedPerson, r: selectedRelationship } = await searchParams;

  const isTrainer = ["trainer", "admin"].some(
    (role) => user.role === role || user.roles?.includes(role),
  );

  const [clientList, myTrainer] = await Promise.all([
    isTrainer ? loadTrainerClients() : Promise.resolve([]),
    isTrainer
      ? Promise.resolve<ConversationSummary | null>(null)
      : loadMyTrainer(),
  ]);

  const conversations: ConversationSummary[] = isTrainer
    ? clientList
    : myTrainer
      ? [myTrainer]
      : [];

  const named = conversations.find(
    (c) =>
      (selectedPerson !== undefined &&
        (c.otherPartySlug === selectedPerson ||
          c.otherPartyId === selectedPerson)) ||
      (selectedRelationship !== undefined &&
        c.relationshipId === selectedRelationship),
  );
  if (
    named &&
    (selectedRelationship || selectedPerson !== named.otherPartySlug)
  ) {
    redirect(`/messaging?with=${encodeURIComponent(named.otherPartySlug)}`);
  }
  const active = named ?? conversations[0] ?? null;

  return (
    <div className="space-y-6 lg:space-y-8">
      <header className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div className="space-y-2">
          <p className="eyebrow">Direct</p>
          <h1 className="text-3xl font-semibold tracking-tight text-foreground sm:text-4xl">
            Messaging
          </h1>
          <p className="max-w-2xl text-sm text-muted-foreground">
            {isTrainer
              ? "Conversations with your clients."
              : "Messages to and from your coach."}
          </p>
        </div>
      </header>

      {conversations.length === 0 ? (
        <section className="card overflow-visible flex flex-col items-center justify-center gap-3 p-12 text-center">
          <span className="inline-flex items-center justify-center text-muted-foreground h-14 w-14"></span>
          <p className="text-lg font-semibold text-foreground">
            No conversations yet
          </p>
          <p className="max-w-md text-sm text-muted-foreground">
            {isTrainer
              ? "Conversations appear here when clients message you."
              : "Connect with a coach to start messaging."}
          </p>
          {!isTrainer && (
            <Link href="/trainers" className="btn-primary !rounded-md !py-2">
              Find a coach
            </Link>
          )}
        </section>
      ) : (
        <div className="grid min-h-[calc(100vh-260px)] gap-4 lg:grid-cols-[320px_1fr]">
          <aside className="card overflow-visible flex flex-col overflow-hidden p-0">
            <header className="border-b border-border p-4">
              <div className="flex items-center gap-2">
                <span className="inline-flex items-center justify-center text-muted-foreground h-9 w-9"></span>
                <div>
                  <p className="text-sm font-semibold text-foreground">
                    Conversations
                  </p>
                  <p className="text-[11px] text-muted-foreground">
                    {conversations.length} active
                  </p>
                </div>
              </div>
            </header>
            <div className="flex-1 space-y-1 overflow-y-auto p-2">
              {conversations.map((c) => {
                const isActive = active?.relationshipId === c.relationshipId;
                return (
                  <Link
                    key={c.relationshipId}
                    href={`/messaging?with=${c.otherPartySlug}`}
                    className={`flex items-center gap-3 rounded-md px-3 py-3 text-sm transition-colors ${
                      isActive
                        ? "bg-teal-soft text-foreground"
                        : "text-muted-foreground hover:bg-card"
                    }`}
                  >
                    <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-md bg-teal text-sm font-semibold text-background">
                      {c.otherPartyName.charAt(0).toUpperCase()}
                    </span>
                    <div className="min-w-0 flex-1">
                      <p className="truncate font-medium">{c.otherPartyName}</p>
                      <p className="truncate text-[11px] text-muted-foreground">
                        {c.otherPartyRoleLabel} · {c.status}
                      </p>
                    </div>
                  </Link>
                );
              })}
            </div>
          </aside>

          {active ? (
            <MessagingThread
              relationshipId={active.relationshipId}
              currentUserId={user.id}
              otherPartyName={active.otherPartyName}
              otherPartyRoleLabel={active.otherPartyRoleLabel}
              canMessage={active.canMessage}
            />
          ) : (
            <section className="card overflow-visible flex items-center justify-center p-12 text-center">
              <p className="text-sm text-muted-foreground">
                Pick a conversation to start messaging.
              </p>
            </section>
          )}
        </div>
      )}
    </div>
  );
}
