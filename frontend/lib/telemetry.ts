import {
  faro,
  getWebInstrumentations,
  initializeFaro,
} from "@grafana/faro-web-sdk";
import { TracingInstrumentation } from "@grafana/faro-web-tracing";

/** Starts real-user monitoring and hands it the errors seen before it loaded. */
export function startTelemetry(url: string, earlier: unknown[]) {
  initializeFaro({
    url,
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
  for (const error of earlier)
    faro.api?.pushError(
      error instanceof Error ? error : new Error(String(error)),
    );
}

export function setTelemetryView(name: string) {
  faro.api?.setView({ name });
}
