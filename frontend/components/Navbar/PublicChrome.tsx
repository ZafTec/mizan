import { PublicHeader } from "./PublicHeader";
import { PublicFooter } from "./PublicFooter";

/**
 * The frame of the public pages: header, the page, footer. Only public routes
 * render it (the landing page, signed-out recipes, sign-in, contact, shared
 * profiles, the OAuth consent screen, opt-out, not-found and the root error
 * boundary). The app (AppShell), the admin console (AdminShell) and the
 * Telegram Mini App (MiniAppShell) draw their own frames, so the root layout
 * holds only the document and its providers.
 *
 * Navigation is instant: the page appears without an entrance animation.
 */
export function PublicChrome({ children }: { children: React.ReactNode }) {
  return (
    <div className="flex min-h-dvh flex-col">
      <a
        className="fixed -top-20 left-4 z-[200] bg-foreground px-[18px] py-3 whitespace-nowrap text-background focus:top-3"
        href="#public-content"
      >
        Skip to content
      </a>
      <PublicHeader />
      <main id="public-content" className="grow">
        <div className="mx-auto max-w-7xl px-4 py-6 sm:px-6 sm:py-8 lg:px-8 lg:py-10">
          {children}
        </div>
      </main>
      <PublicFooter />
    </div>
  );
}
