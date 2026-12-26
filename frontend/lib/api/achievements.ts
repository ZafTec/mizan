import { clientApi } from "@/lib/api.client";
import { resolvePublicApiOrigin } from "@/lib/api-base";
import type { components } from "@/types/api.generated";

/** Browser calls for a badge's fold guide (#383). The API answers only for a badge the person has earned. */
export type FoldGuide = components["schemas"]["FoldGuideDto"];

const guidePath = (slug: string) =>
  `/api/Achievements/${encodeURIComponent(slug)}/fold-guide`;

export const getFoldGuide = (slug: string) =>
  clientApi<FoldGuide>(guidePath(slug));

/** The video's address. The player sends the session cookie and asks for the pieces it needs. */
export const foldGuideVideo = (slug: string) =>
  `${resolvePublicApiOrigin()}${guidePath(slug)}/video`;
