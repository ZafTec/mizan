// Content-Security-Policy and HSTS for the web app (#214). next.config.ts sends
// them; the hosts come from the same NEXT_PUBLIC_* values the build bakes in.

export type SecurityHeaderEnv = {
  apiUrl?: string;
  mediaUrl?: string;
  faroUrl?: string;
  gaMeasurementId?: string;
  development: boolean;
};

function originOf(url: string | undefined): string | undefined {
  if (!url) return undefined;
  try {
    return new URL(url).origin;
  } catch {
    return undefined;
  }
}

const PADDLE = ["https://cdn.paddle.com", "https://*.paddle.com"];
const GOOGLE_ANALYTICS = [
  "https://www.googletagmanager.com",
  "https://*.google-analytics.com",
  "https://*.analytics.google.com",
];
const AVATARS = [
  "https://lh3.googleusercontent.com",
  "https://avatars.githubusercontent.com",
];
const TELEGRAM_SCRIPT = "https://telegram.org";

function present(values: (string | undefined | false)[]): string[] {
  return [...new Set(values.filter((v): v is string => Boolean(v)))];
}

/**
 * The policy for every page. Next.js writes inline scripts for hydration, so
 * script-src keeps 'unsafe-inline'; the rest of the policy limits where the
 * page may load from, send to and be framed by.
 */
export function contentSecurityPolicy(
  env: SecurityHeaderEnv,
  frameAncestors: string[],
): string {
  const api = originOf(env.apiUrl);
  const media = originOf(env.mediaUrl);
  const faro = originOf(env.faroUrl);
  const analytics = env.gaMeasurementId ? GOOGLE_ANALYTICS : [];
  const dev = env.development;

  const directives: Record<string, string[]> = {
    "default-src": ["'self'"],
    "script-src": present([
      "'self'",
      "'unsafe-inline'",
      dev && "'unsafe-eval'",
      TELEGRAM_SCRIPT,
      ...PADDLE,
      ...analytics,
    ]),
    "style-src": present([
      "'self'",
      "'unsafe-inline'",
      "https://fonts.googleapis.com",
      ...PADDLE,
    ]),
    "font-src": ["'self'", "data:", "https://fonts.gstatic.com"],
    "img-src": present([
      "'self'",
      "data:",
      "blob:",
      media,
      api,
      ...AVATARS,
      ...PADDLE,
      ...analytics,
    ]),
    // The API answers with a badge's fold guide video, on its own origin in development.
    "media-src": present(["'self'", "blob:", media, api]),
    "connect-src": present([
      "'self'",
      api,
      media,
      faro,
      dev && "ws:",
      ...PADDLE,
      ...analytics,
    ]),
    "frame-src": present(["'self'", ...PADDLE]),
    "worker-src": ["'self'", "blob:"],
    "object-src": ["'none'"],
    "base-uri": ["'self'"],
    "form-action": present(["'self'", api]),
    "frame-ancestors": frameAncestors,
  };

  return Object.entries(directives)
    .map(([name, values]) => `${name} ${values.join(" ")}`)
    .join("; ");
}

/** HSTS only outside development, where the site is served over HTTPS. */
export function strictTransportSecurity(
  env: SecurityHeaderEnv,
): string | undefined {
  return env.development ? undefined : "max-age=31536000; includeSubDomains";
}

export function securityHeaderEnv(): SecurityHeaderEnv {
  return {
    apiUrl: process.env.NEXT_PUBLIC_API_URL,
    mediaUrl: process.env.NEXT_PUBLIC_MEDIA_URL,
    faroUrl: process.env.NEXT_PUBLIC_FARO_URL,
    gaMeasurementId: process.env.NEXT_PUBLIC_GA_MEASUREMENT_ID,
    development: process.env.NODE_ENV !== "production",
  };
}
