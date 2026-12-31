import { Initial } from "@/components/ui/initial";
import { ChevronRight } from "lucide-react";
import Link from "next/link";
import { redirect } from "next/navigation";
import { getUserServer } from "@/helper/session";
import { serverApi } from "@/lib/api.server";
import { cn } from "@/lib/utils";
import MessagingThread from "@/components/Messaging/MessagingThread";
import type { MyTrainerDto, TrainerClientDto } from "@/types/api-contracts";
import { EmptyState } from "@/components/ui/states";

export const dynamic = "force-dynamic";

interface ConversationSummary {
  relationshipId: string;
  otherPartyId: string;
  /** Names the conversation in `?with=` (#284). */
  otherPartySlug: string;
  otherPartyName: string;
  otherPartyImage: string | null;
  otherPartyRoleLabel: string;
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
  const several = conversations.length > 1;

  if (!active) {
    return (
      <div className="space-y-6 lg:space-y-8">
        <Title isTrainer={isTrainer} />
        <EmptyState
          className="border-t border-foreground"
          title="No conversations yet"
          action={
            !isTrainer && (
              <Link href="/trainers" className="btn-primary">
                Find a coach
              </Link>
            )
          }
        >
          {isTrainer
            ? "Conversations appear here when clients message you."
            : "Connect with a coach to start messaging."}
        </EmptyState>
      </div>
    );
  }

  // Beside each other on a wide screen. A narrow one shows the list until a person is named.
  return (
    <div data-fill className="flex h-full flex-col gap-6 lg:gap-8">
      <Title
        isTrainer={isTrainer}
        className={cn((named || !several) && "max-lg:sr-only")}
      />
      <div
        className={cn(
          "grid min-h-0 flex-1 gap-4",
          several && "lg:grid-cols-[320px_1fr]",
        )}
      >
        {several && (
          <nav
            aria-label="Conversations"
            className={cn(
              "min-h-0 overflow-y-auto border-t border-foreground",
              named && "max-lg:hidden",
            )}
          >
            <ul className="divide-y divide-border">
              {conversations.map((c) => {
                const isActive = active.relationshipId === c.relationshipId;
                return (
                  <li key={c.relationshipId}>
                    <Link
                      href={`/messaging?with=${encodeURIComponent(c.otherPartySlug)}`}
                      aria-current={isActive ? "true" : undefined}
                      className={cn(
                        "flex items-center gap-3 px-1 py-3 text-sm transition-colors duration-fast hover:bg-muted lg:px-3",
                        isActive && "lg:bg-muted",
                      )}
                    >
                      <Initial name={c.otherPartyName} />
                      <span className="min-w-0 flex-1">
                        <span className="block truncate font-medium text-foreground">
                          {c.otherPartyName}
                        </span>
                        {!c.canMessage && (
                          <span className="block text-xs text-muted-foreground">
                            Read-only
                          </span>
                        )}
                      </span>
                      <ChevronRight
                        aria-hidden="true"
                        size={18}
                        className="text-muted-foreground lg:hidden"
                      />
                    </Link>
                  </li>
                );
              })}
            </ul>
          </nav>
        )}
        <MessagingThread
          key={active.relationshipId}
          relationshipId={active.relationshipId}
          currentUserId={user.id}
          otherPartyName={active.otherPartyName}
          otherPartyRoleLabel={active.otherPartyRoleLabel}
          canMessage={active.canMessage}
          backHref={several ? "/messaging" : undefined}
          className={cn(several && !named && "max-lg:hidden")}
        />
      </div>
    </div>
  );
}

function Title({
  isTrainer,
  className,
}: {
  isTrainer: boolean;
  className?: string;
}) {
  return (
    <header className={cn("space-y-2", className)}>
      <h1 className="text-3xl font-semibold tracking-tight text-foreground sm:text-4xl">
        Messaging
      </h1>
      <p className="max-w-2xl text-sm text-muted-foreground">
        {isTrainer
          ? "Conversations with your clients."
          : "Messages to and from your coach."}
      </p>
    </header>
  );
}
