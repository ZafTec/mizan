import type { NextConfig } from "next";
import { version } from "./package.json";
import {
  contentSecurityPolicy,
  securityHeaderEnv,
  strictTransportSecurity,
} from "./security-headers";

function hostnameOf(url: string | undefined): string | undefined {
  if (!url) return undefined;
  try {
    return new URL(url).hostname;
  } catch {
    return undefined;
  }
}

const mediaHostname = hostnameOf(process.env.NEXT_PUBLIC_MEDIA_URL);

const nextConfig: NextConfig = {
  // Enable standalone output for Docker
  output: "standalone",

  env: {
    NEXT_PUBLIC_APP_VERSION: version,
  },

  // Allow the dev server to serve HMR/dev resources when the app is accessed
  // through a tunnel (e.g. ngrok, for local Paddle checkout domain testing).
  // Without this, Next.js blocks cross-origin dev requests and pages silently
  // fail to hydrate client-side handlers (forms fall back to native GET submit).
  allowedDevOrigins: process.env.ALLOWED_DEV_ORIGINS?.split(",") ?? [],

  // bun is a runtime-only module: tell Next.js not to bundle it
  serverExternalPackages: ["bun"],

  // Image configuration. Uploaded media lives in our own object store, whose
  // public host is deployment-specific - MinIO behind a proxy, an R2 custom
  // domain, r2.dev - so it comes from the environment rather than being
  // hardcoded. See docs/ARCHITECTURE.md#storage-caching-and-jobs.
  images: {
    remotePatterns: [
      ...(mediaHostname ? [{ hostname: mediaHostname }] : []),
      {
        hostname: "lh3.googleusercontent.com", // Google OAuth avatars
      },
      {
        hostname: "avatars.githubusercontent.com", // GitHub avatars
      },
    ],
  },

  // Headers for security
  async headers() {
    const env = securityHeaderEnv();
    const hsts = strictTransportSecurity(env);
    const shared = [
      {
        key: "X-Content-Type-Options",
        value: "nosniff",
      },
      {
        key: "Referrer-Policy",
        value: "strict-origin-when-cross-origin",
      },
      ...(hsts ? [{ key: "Strict-Transport-Security", value: hsts }] : []),
    ];
    return [
      {
        // Everything but the Telegram Mini App.
        source: "/((?!tg$|tg/).*)",
        headers: [
          {
            key: "X-Frame-Options",
            value: "DENY",
          },
          {
            key: "Content-Security-Policy",
            value: contentSecurityPolicy(env, ["'none'"]),
          },
          ...shared,
        ],
      },
      {
        // Telegram Web shows a Mini App in an iframe; the apps use a WebView.
        source: "/tg/:path*",
        headers: [
          {
            key: "Content-Security-Policy",
            value: contentSecurityPolicy(env, [
              "'self'",
              "https://web.telegram.org",
            ]),
          },
          ...shared,
        ],
      },
    ];
  },
};

export default nextConfig;
