import { config, z } from "zod";

// Zod probes for eval with new Function to compile fast parsers. The CSP has
// no 'unsafe-eval', so the probe is a reported violation; skip it (#214).
// Import `z` from here, not from the package, so the setting is always first
// and pages without a form do not download Zod.
config({ jitless: true });

export { z };
