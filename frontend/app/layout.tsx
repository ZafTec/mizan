import type { Metadata, Viewport } from "next";
import { cookies } from "next/headers";
import "./globals.css";
import { Toaster } from "@/components/ui/sonner";
import { AppearanceSync } from "@/components/appearance/AppearanceSync";
import { SessionProvider } from "@/components/SessionProvider";
import { ConsentGate } from "@/components/consent/ConsentGate";
import { getUserOptionalServer } from "@/helper/session";
import {
  getAppearanceSettingsFromUser,
  getServerAppearanceClasses,
} from "@/lib/appearance";
import {
  APPEARANCE_COOKIE,
  parseAppearanceCookie,
} from "@/lib/appearance-cookie";
import { APPEARANCE_SCRIPT } from "@/lib/appearance-script";

export const dynamic = "force-dynamic";

export const metadata: Metadata = {
  title: "Mizan",
  description:
    "Your personal nutrition and fitness companion. Track meals, plan diets, and achieve your health goals with AI-powered coaching.",
};

// The on-screen keyboard shrinks the page and does not cover it, so a form's
// Save button and the assistant's message box stay above the keys (#151).
export const viewport: Viewport = { interactiveWidget: "resizes-content" };

export default function RootLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  const userPromise = getUserOptionalServer();

  return <LayoutContent userPromise={userPromise}>{children}</LayoutContent>;
}

async function LayoutContent({
  children,
  userPromise,
}: Readonly<{
  children: React.ReactNode;
  userPromise: ReturnType<typeof getUserOptionalServer>;
}>) {
  const [user, cookieStore] = await Promise.all([userPromise, cookies()]);

  // Cookie wins over user record: cookie is the latest local intent and the client
  // has already applied it via the pre-hydration script. Falling back to the user
  // record covers fresh devices where the cookie isn't set yet.
  const cookieAppearance = parseAppearanceCookie(
    cookieStore.get(APPEARANCE_COOKIE)?.value,
  );
  const effectiveAppearance =
    cookieAppearance ?? getAppearanceSettingsFromUser(user);
  const htmlClasses = getServerAppearanceClasses(effectiveAppearance);

  return (
    <html lang="en" className={htmlClasses.join(" ")} suppressHydrationWarning>
      <head>
        {/* Runs synchronously before hydration so "system" preference + prefers-color-scheme
					apply to the first paint. No flash. */}
        <script dangerouslySetInnerHTML={{ __html: APPEARANCE_SCRIPT }} />
      </head>
      {/* Only the document and its providers. Each frame sizes itself: the
          AppShell and the admin console are exactly the viewport's height and
          scroll inside, PublicChrome (components/Navbar) is at least that tall
          and the Telegram Mini App has neither. */}
      <body className="min-h-0 antialiased selection:bg-teal-soft selection:text-foreground">
        <SessionProvider user={user}>
          <AppearanceSync />
          <Toaster position="top-right" />
          <ConsentGate gaId={process.env.NEXT_PUBLIC_GA_MEASUREMENT_ID} />
          {children}
        </SessionProvider>
      </body>
    </html>
  );
}
