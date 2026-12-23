import Link from "next/link";
import { AUTH_LINK, AuthCard } from "../_components/AuthCard";
import { ResendVerification } from "../_components/ResendVerification";

/** After registering: the address to confirm, a way to send it again, and the way in. */
export default async function Page({
  searchParams,
}: {
  searchParams: Promise<{ email?: string; plan?: string }>;
}) {
  const { email, plan } = await searchParams;
  const loginHref = plan
    ? `/login?callbackUrl=${encodeURIComponent(`/billing?checkout=${plan}`)}`
    : "/login";

  if (!email || typeof email !== "string") {
    return (
      <AuthCard
        title="Which address?"
        lead="This page needs the email you registered with. Create your account again, or sign in if you already confirmed it."
        footer={
          <Link href="/login" className={AUTH_LINK}>
            Sign in
          </Link>
        }
      >
        <Link href="/register" className="btn-primary min-h-12 w-full">
          Create an account
        </Link>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title="Confirm your email"
      lead={
        <>
          We sent a link to{" "}
          <span className="font-medium text-foreground">{email}</span>. Open it
          to finish creating your account.
        </>
      }
    >
      <ol className="mb-6 border-t border-border text-sm">
        <li className="ledger-row min-h-12">
          <span className="w-5 text-muted-foreground tabular-nums">1</span>
          Open the email from Mizan.
        </li>
        <li className="ledger-row min-h-12">
          <span className="w-5 text-muted-foreground tabular-nums">2</span>
          Press the confirmation link.
        </li>
        <li className="ledger-row min-h-12">
          <span className="w-5 text-muted-foreground tabular-nums">3</span>
          {plan ? "Sign in to finish checkout." : "Sign in."}
        </li>
      </ol>

      <Link href={loginHref} className="btn-primary min-h-12 w-full">
        {plan
          ? "I've confirmed, sign in to finish checkout"
          : "I've confirmed, sign in"}
      </Link>

      <div className="mt-6 border-t border-border pt-5">
        <p className="mb-3 text-sm text-muted-foreground">
          Nothing yet? Look in your spam folder first.
        </p>
        <ResendVerification email={email} />
      </div>
    </AuthCard>
  );
}
