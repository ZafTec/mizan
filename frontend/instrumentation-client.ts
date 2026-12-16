import { config as zodConfig } from "zod";
import {
  faro,
  getWebInstrumentations,
  initializeFaro,
} from "@grafana/faro-web-sdk";
import { TracingInstrumentation } from "@grafana/faro-web-tracing";

// Zod probes for eval with new Function to compile fast parsers. The CSP has
// no 'unsafe-eval', so the probe is a reported violation; skip it (#214).
zodConfig({ jitless: true });

const faroUrl = process.env.NEXT_PUBLIC_FARO_URL;

if (faroUrl) {
  try {
    initializeFaro({
      url: faroUrl,
      app: {
        name: process.env.NEXT_PUBLIC_FARO_APP_NAME || "mizan-frontend",
        version: process.env.NEXT_PUBLIC_APP_VERSION,
        environment: process.env.NODE_ENV,
      },
      instrumentations: [
        ...getWebInstrumentations(),
        new TracingInstrumentation({
          instrumentationOptions: {
            propagateTraceHeaderCorsUrls: [/^https:\/\/mizan\.zaftech\.co\//],
          },
        }),
      ],
    });
  } catch {
    // Telemetry must never break the app.
  }
}

export function onRouterTransitionStart(url: string) {
  faro.api?.setView({ name: url });
}
