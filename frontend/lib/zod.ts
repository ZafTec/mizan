import { config } from "zod";

// Zod probes for eval with new Function to compile fast parsers. The CSP has
// no 'unsafe-eval', so the probe is a reported violation; skip it (#214).
// Write `import * as z from "@/lib/zod"`, never from the package: the setting
// is then always first, and the namespace lets the build drop Zod's locales.
config({ jitless: true });

export * from "zod";
