import Link from "next/link";
import { HeroProofCard } from "./HeroProofCard";

/**
 * The proof card is an interactive three-door preview matching the real
 * Direction A app: same flat card, same tabular numbers, same macro tokens.
 */
export function HeroSection() {
  return (
    <section
      data-testid="hero-section"
      aria-labelledby="hero-heading"
      className="grid grid-cols-1 items-center gap-10 py-10 sm:py-14 lg:grid-cols-[1.05fr_0.95fr] lg:gap-16"
    >
      <div className="flex max-w-2xl flex-col gap-6">
        <p className="eyebrow">Meals · Workouts · Measurements</p>
        <h1
          id="hero-heading"
          className="text-[2.75rem] leading-[1.03] font-medium tracking-tight text-foreground sm:text-6xl"
        >
          The tracker you
          <br />
          actually keep using.
        </h1>
        <p className="max-w-md text-[17px] leading-relaxed text-muted-foreground">
          Every food tracker dies the week logging becomes a chore. Mizan is
          built around one number: a meal, a set or a weigh-in goes in under ten
          seconds — from the web, from Telegram, or by telling your AI
          assistant.
        </p>
        <div className="flex flex-wrap items-center gap-3">
          <Link href="/register" className="btn-primary">
            Start logging free
          </Link>
          <Link href="#thesis" className="btn-secondary">
            Read the thesis
          </Link>
        </div>
        <p className="text-xs text-muted-foreground">
          Free tier, no card. Self-host it instead if you would rather own the
          database.
        </p>
      </div>

      <HeroProofCard />
    </section>
  );
}
