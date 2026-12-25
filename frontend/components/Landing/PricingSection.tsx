import Link from "next/link";
import {
  cadence,
  describeDeal,
  formatMoney,
  pickPlans,
  yearlySavingPercent,
  type BillingPlan,
} from "@/lib/billing";

const PRO_FEATURES = [
  "Everything in Free",
  "Many more meals from a photo or a sentence",
  "A working daily assistant allowance",
  "Telegram bot",
  "Coach relationships",
];

/**
 * Free, Pro, and Self-hosted. Pro's price, its yearly option, and any deal come
 * from the plans an admin has on sale (/admin/billing); with none published
 * the card keeps the launch price rather than going blank.
 */
export function PricingSection({ plans = [] }: { plans?: BillingPlan[] }) {
  const { monthly, yearly } = pickPlans(plans);
  const headline = monthly ?? yearly;
  const deal = monthly?.deal ?? yearly?.deal;
  const saving = yearlySavingPercent(monthly, yearly);

  const tiers = [
    {
      id: "free",
      name: "Free",
      price: "$0",
      cadence: "forever",
      features: [
        "Unlimited meals, workouts, measurements",
        "Recipes, meal plans, shopping lists",
        "Streaks and achievements",
        "A small daily assistant allowance",
        "Three meals a day from a photo or a sentence",
      ],
      cta: "Start logging",
      ctaHref: "/register",
    },
    {
      id: "pro",
      name: "Pro",
      price: headline
        ? formatMoney(headline.amountCents, headline.currency)
        : "$2.99",
      cadence: headline ? cadence(headline.interval) : "/mo",
      highlight: true,
      features: PRO_FEATURES,
      cta: "Go Pro",
      ctaHref:
        headline?.interval === "year"
          ? "/register?plan=pro-yearly"
          : "/register?plan=pro",
    },
    {
      id: "self-hosted",
      name: "Self-hosted",
      price: "$0",
      cadence: "",
      features: [
        "The whole thing, your machine",
        "Docker Compose, PostgreSQL, Redis",
        "Bring your own AI provider key",
        "Your database, your backups",
      ],
      cta: "Read the setup guide",
      ctaHref: "https://github.com/ZafTec/mizan#self-hosting",
    },
  ];

  return (
    <section
      aria-labelledby="pricing-heading"
      id="pricing"
      className="border-t border-border py-16 sm:py-20"
    >
      <div className="mx-auto mb-10 max-w-2xl text-center">
        <p className="eyebrow">Pricing</p>
        <h2
          id="pricing-heading"
          className="mt-3 text-3xl font-medium tracking-tight text-foreground sm:text-4xl"
        >
          Logging is free. Forever.
        </h2>
        <p className="mt-3 text-[15px] leading-relaxed text-muted-foreground">
          A tracker that paywalls the thing it exists to do is a tracker you
          stop opening. Pro pays for what actually costs money: the AI, and more
          of it.
        </p>
      </div>

      <div className="mx-auto grid max-w-4xl grid-cols-1 border border-border bg-border gap-px sm:grid-cols-3">
        {tiers.map((tier) => (
          <article
            key={tier.id}
            className={`flex flex-col gap-4 bg-card p-7 ${
              tier.highlight ? "border-t-[3px] border-t-foreground " : ""
            }`}
          >
            <div>
              <div className="flex items-center gap-2.5">
                <h3 className="text-lg font-medium text-foreground">
                  {tier.name}
                </h3>
                {tier.highlight && <span className="eyebrow">Most people</span>}
              </div>
              <div className="tabular-nums mt-1.5 text-3xl font-semibold tracking-tight text-foreground">
                {tier.price}
                {tier.cadence && (
                  <span className="text-sm font-normal text-muted-foreground">
                    {tier.cadence}
                  </span>
                )}
              </div>
              {tier.id === "pro" && monthly && yearly && (
                <p className="mt-1 text-[13px] text-muted-foreground">
                  or {formatMoney(yearly.amountCents, yearly.currency)}/yr
                  {saving ? ` — save ${saving}%` : ""}
                </p>
              )}
              {tier.id === "pro" && deal && (
                <p className="mt-2 inline-block border border-teal/40 px-2 py-0.5 text-[12px] font-medium text-teal">
                  {deal.label}:{" "}
                  {describeDeal(deal, monthly?.deal ? "month" : "year")}
                </p>
              )}
            </div>
            <div className="flex flex-col gap-1.5 text-[13px] leading-relaxed text-muted-foreground">
              {tier.features.map((feature) => (
                <div key={feature}>{feature}</div>
              ))}
            </div>
            <Link
              href={tier.ctaHref}
              className={`mt-auto justify-center ${tier.highlight ? "btn-primary" : "btn-secondary"}`}
            >
              {tier.cta}
            </Link>
          </article>
        ))}
      </div>
      <p className="mt-6 text-center text-xs text-muted-foreground">
        Billing handled by Paddle · Prices in USD
      </p>
    </section>
  );
}
