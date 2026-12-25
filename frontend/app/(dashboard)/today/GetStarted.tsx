import type { ReactNode } from "react";
import Link from "next/link";
import { ChevronRight } from "lucide-react";
import { LogEntryButton } from "@/components/logging/LogEntryButton";

const ROW =
  "flex min-h-13 w-full items-center justify-between gap-3 border-b border-border px-1 py-2 text-left text-sm hover:bg-muted";

function Start({ title, children }: { title: string; children: ReactNode }) {
  return (
    <>
      <span>
        <span className="block font-medium">{title}</span>
        <span className="block text-xs text-muted-foreground">{children}</span>
      </span>
      <ChevronRight
        size={16}
        className="shrink-0 text-muted-foreground"
        aria-hidden="true"
      />
    </>
  );
}

/** Today before anything was ever logged: what to do first, not a page of zeros. */
export function GetStarted({ date }: { date: string }) {
  return (
    <section
      aria-label="Get started"
      className="mb-8 border-t-[1.5px] border-b border-t-foreground border-b-border py-6 sm:py-8"
    >
      <p className="eyebrow">Ready when you are</p>
      <h2 className="mt-2 text-xl font-semibold tracking-tight sm:text-2xl">
        Log your first entry in 10 seconds
      </h2>
      <p className="mt-2 max-w-lg text-sm leading-relaxed text-muted-foreground">
        Start with one meal: search, type a sentence, or snap a photo. Your day
        fills in from there.
      </p>
      <div className="mt-5 flex flex-col gap-2.5 sm:flex-row">
        <LogEntryButton
          kind="meal"
          date={date}
          className="btn-primary min-h-11 justify-center"
        >
          Log your first meal
        </LogEntryButton>
        <Link href="/goal" className="btn-secondary min-h-11 justify-center">
          Set daily targets
        </Link>
      </div>
      <div className="mt-6 border-t border-border">
        <LogEntryButton kind="measurement" date={date} className={ROW}>
          <Start title="Log a weigh-in">Starts your weight trend</Start>
        </LogEntryButton>
        <LogEntryButton kind="workout" date={date} className={ROW}>
          <Start title="Start a workout">
            Pick a template or add exercises as you lift
          </Start>
        </LogEntryButton>
        <Link href="/profile/settings/telegram" className={ROW}>
          <Start title="Connect Telegram">
            Send a meal photo and confirm in one tap
          </Start>
        </Link>
      </div>
    </section>
  );
}
