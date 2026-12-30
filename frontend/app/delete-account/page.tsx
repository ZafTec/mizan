import Link from "next/link";

export const metadata = {
  title: "Delete your account | Mizan",
  description: "How to delete your Mizan account and what happens to your data",
};

const ERASED = [
  "Your profile, sign-in details, goals and settings",
  "Meals, drinks, workouts and body measurements",
  "Meal plans, shopping lists, and the recipes and foods you added",
  "Assistant conversations and connections to other apps",
  "Your photos, within minutes",
];

const KEPT = [
  "Payment records: up to 7 years, for tax and accounting",
  "Messages you sent through the contact form: up to 24 months",
  "The list of emails we sent you, with your address and the subject: up to 12 months",
  "Database backups: until newer ones replace them",
];

/**
 * How to delete an account, open to everyone: Google Play asks for an address that works without the app.
 * It says what AccountRemoval does, so the two change together.
 */
export default function DeleteAccountPage() {
  return (
    <div className="mx-auto max-w-xl space-y-8">
      <header className="space-y-2">
        <p className="eyebrow">Your data</p>
        <h1 className="text-3xl font-semibold tracking-tight text-foreground sm:text-4xl">
          Delete your Mizan account
        </h1>
        <p className="text-sm text-muted-foreground">
          For Mizan by Zaftech, on the web and on Android. It is immediate and
          cannot be undone.
        </p>
      </header>

      <section className="space-y-3">
        <h2 className="text-lg font-semibold text-foreground">How to do it</h2>
        <ol className="list-decimal space-y-2 pl-5 text-[15px] text-foreground">
          <li>Open your settings and go to Your data.</li>
          <li>Choose Delete account, type DELETE and confirm.</li>
        </ol>
        <p className="text-sm text-muted-foreground">
          A paid plan ends at once and is not charged again. To use the time you
          have paid for, cancel under{" "}
          <Link
            href="/billing"
            className="font-medium text-foreground underline underline-offset-4"
          >
            Billing
          </Link>{" "}
          and delete the account when the plan ends.
        </p>
        <Link href="/profile/settings#data" className="btn-primary min-h-11">
          Open settings
        </Link>
        <p className="text-sm text-muted-foreground">
          Can&apos;t sign in?{" "}
          <Link
            href="/contact"
            className="font-medium text-foreground underline underline-offset-4"
          >
            Write to us
          </Link>{" "}
          with the email address of the account. We reply to that address to
          confirm it is yours, then delete the account for you.
        </p>
      </section>

      <DataList title="Erased at once" items={ERASED} />
      <DataList title="Kept for a while" items={KEPT} />

      <p className="text-sm text-muted-foreground">
        Someone else&apos;s meal plan that used your recipe keeps its name. The{" "}
        <a
          href="https://zaftech.co/privacy"
          target="_blank"
          rel="noopener noreferrer"
          className="font-medium text-foreground underline underline-offset-4"
        >
          privacy policy
        </a>{" "}
        has the rest.
      </p>
    </div>
  );
}

function DataList({ title, items }: { title: string; items: string[] }) {
  return (
    <section className="space-y-2">
      <h2 className="text-lg font-semibold text-foreground">{title}</h2>
      <ul>
        {items.map((item) => (
          <li key={item} className="ledger-row text-[15px]">
            {item}
          </li>
        ))}
      </ul>
    </section>
  );
}
