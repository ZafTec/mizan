import Link from "next/link";
import { redirect } from "next/navigation";
import { ChevronRight } from "lucide-react";
import { getCurrentUser } from "@/lib/auth";
import OnboardingAgent from "@/components/ai/OnboardingAgent";

export const metadata = {
  title: "Get set up · Mizan",
  description:
    "Set your targets directly or through a short conversation",
};

export default async function OnboardingPage() {
  const user = await getCurrentUser();
  if (!user) redirect("/login");

  return (
    <div className="log-page space-y-8">
      <header className="log-page-header">
        <div>
          <h1>Get set up</h1>
          <p className="mt-1.5 text-muted-foreground">
            Choose the fast path to set your targets, or talk it through with
            the assistant.
          </p>
        </div>
        <Link href="/today" className="text-link">
          Explore Today first
        </Link>
      </header>

      <section
        aria-label="Setup options"
        className="grid grid-cols-1 gap-4 sm:grid-cols-2"
      >
        <Link
          href="/goal"
          className="flex min-h-[112px] items-center justify-between gap-4 rounded-[3px] border border-border bg-card p-5 transition-colors hover:bg-muted"
        >
          <div>
            <p className="eyebrow">Recommended · 60 sec</p>
            <h2 className="mt-1.5 text-lg font-semibold">
              Quick target form
            </h2>
            <p className="mt-1 text-sm text-muted-foreground">
              Estimate your TDEE and set calories, protein, carbs and fat
              directly.
            </p>
          </div>
          <ChevronRight
            size={18}
            className="shrink-0 text-muted-foreground"
            aria-hidden="true"
          />
        </Link>

        <a
          href="#guided-chat"
          className="flex min-h-[112px] items-center justify-between gap-4 rounded-[3px] border border-border bg-card p-5 transition-colors hover:bg-muted"
        >
          <div>
            <p className="eyebrow">Conversational</p>
            <h2 className="mt-1.5 text-lg font-semibold">
              Talk it through with AI
            </h2>
            <p className="mt-1 text-sm text-muted-foreground">
              Describe your goal and first weigh-in; you see and confirm every
              write.
            </p>
          </div>
          <ChevronRight
            size={18}
            className="shrink-0 text-muted-foreground"
            aria-hidden="true"
          />
        </a>
      </section>

      <section id="guided-chat" className="space-y-4 scroll-mt-6">
        <div className="log-section-header">
          <h2>Guided conversation</h2>
        </div>
        <OnboardingAgent />
      </section>
    </div>
  );
}
