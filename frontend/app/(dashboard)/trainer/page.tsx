import Link from "next/link";
import { ClientList } from "@/components/trainer/ClientList";
import { TrainerPendingRequests } from "@/components/trainer/TrainerPendingRequests";

export const dynamic = "force-dynamic";

export default function TrainerDashboard() {
  return (
    <div className="log-page">
      <header className="log-page-header">
        <div>
          <h1>Coaching</h1>
          <p className="mt-1.5 text-muted-foreground">
            The people you coach, and who has asked you to.
          </p>
        </div>
        <Link href="/trainer/templates" className="btn-secondary">
          Meal plan templates
        </Link>
      </header>
      <div className="space-y-10">
        <section aria-labelledby="requests-title">
          <header className="log-section-header">
            <h2 id="requests-title">Requests</h2>
          </header>
          <TrainerPendingRequests />
        </section>
        <section aria-labelledby="clients-title">
          <header className="log-section-header">
            <h2 id="clients-title">Your clients</h2>
          </header>
          <ClientList />
        </section>
      </div>
    </div>
  );
}
