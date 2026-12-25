// Real-user monitoring is about 80 KB of script no page needs to work, so it
// loads once the page has, and only where a collector is configured. Errors
// thrown before then are kept and handed over.
const faroUrl = process.env.NEXT_PUBLIC_FARO_URL;
let setView: ((name: string) => void) | undefined;

if (faroUrl) {
  const earlier: unknown[] = [];
  const keepError = (event: ErrorEvent) => earlier.push(event.error);
  const keepRejection = (event: PromiseRejectionEvent) =>
    earlier.push(event.reason);
  window.addEventListener("error", keepError);
  window.addEventListener("unhandledrejection", keepRejection);

  const start = async () => {
    try {
      const telemetry = await import("@/lib/telemetry");
      telemetry.startTelemetry(faroUrl, earlier);
      setView = telemetry.setTelemetryView;
    } catch {
      // Telemetry must never break the app.
    } finally {
      window.removeEventListener("error", keepError);
      window.removeEventListener("unhandledrejection", keepRejection);
    }
  };
  if (document.readyState === "complete") void start();
  else window.addEventListener("load", () => void start(), { once: true });
}

export function onRouterTransitionStart(url: string) {
  setView?.(url);
}
