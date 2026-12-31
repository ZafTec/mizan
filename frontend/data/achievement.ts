"use server";

import { serverApi } from "@/lib/api.server";
import { logger } from "@/lib/logger";
import type {
  AchievementListResultDto,
  StreakDto,
} from "@/types/api-contracts";

const achievementLogger = logger.createModuleLogger("achievement-data");
export type StreakInfo = StreakDto;

export async function getAchievements(
  page: number = 1,
  pageSize: number = 50,
  sortBy?: string,
  sortOrder?: string,
) {
  try {
    const params = new URLSearchParams();
    params.append("Page", page.toString());
    params.append("PageSize", pageSize.toString());
    if (sortBy) params.append("SortBy", sortBy);
    if (sortOrder) params.append("SortOrder", sortOrder);

    const result = await serverApi<AchievementListResultDto>(
      `/api/Achievements?${params}`,
    );
    return {
      achievements: result.items ?? [],
      totalCount: result.totalCount ?? 0,
      totalPages: result.totalPages ?? 0,
      totalPoints: result.totalPoints,
      earnedCount: result.earnedCount,
      levelName: result.levelName ?? "Rookie",
      levelIconUrl: result.levelIconUrl,
      nextLevelName: result.nextLevelName,
      pointsToNextLevel: result.pointsToNextLevel,
    };
  } catch (error) {
    achievementLogger.error("Failed to get achievements", { error });
    return {
      achievements: [],
      totalCount: 0,
      totalPages: 0,
      totalPoints: 0,
      earnedCount: 0,
      levelName: "Rookie",
      levelIconUrl: null,
      nextLevelName: null,
      pointsToNextLevel: null,
    };
  }
}

export async function getStreak(
  streakType: string = "nutrition",
): Promise<StreakInfo | null> {
  try {
    const params = new URLSearchParams({ streakType });
    return await serverApi<StreakInfo>(`/api/Achievements/streak?${params}`);
  } catch (error) {
    achievementLogger.error("Failed to get streak", { error, streakType });
    return null;
  }
}
