"use server";

import { serverApi } from "@/lib/api.server";
import { logger } from "@/lib/logger";

const adminLogger = logger.createModuleLogger("admin-users-data");

export interface AdminUser {
  id: string;
  /** Names the account in admin addresses (#284). */
  slug: string;
  email: string;
  name?: string | null;
  image?: string | null;
  role: string;
  roles?: string[] | null;
  emailVerified: boolean;
  banned: boolean;
  banReason?: string | null;
  banExpires?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface AdminSession {
  id: string;
  userId: string;
  /** Names the account in admin addresses (#284). */
  userSlug: string;
  userName?: string | null;
  userEmail?: string | null;
  ipAddress?: string | null;
  userAgent?: string | null;
  createdAt: string;
  lastSeenAt: string;
  expiresAt: string;
}

export interface AdminUserDetail {
  user: AdminUser;
  activeSessionCount: number;
  recentSessions: AdminSession[];
}

interface Paged<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export async function listAdminUsers(params: {
  page?: number;
  pageSize?: number;
  search?: string;
  role?: string;
  banned?: boolean;
  sortBy?: string;
  sortOrder?: string;
}): Promise<Paged<AdminUser>> {
  const query = new URLSearchParams();
  query.set("page", String(params.page ?? 1));
  query.set("pageSize", String(params.pageSize ?? 20));
  if (params.search) query.set("search", params.search);
  if (params.role) query.set("role", params.role);
  if (params.banned !== undefined) query.set("banned", String(params.banned));
  if (params.sortBy) {
    query.set("sortBy", params.sortBy);
    query.set("sortOrder", params.sortOrder ?? "asc");
  }

  try {
    return await serverApi<Paged<AdminUser>>(`/api/admin/users?${query}`);
  } catch (error) {
    adminLogger.error("Failed to list users", { error });
    return { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 };
  }
}

export async function getAdminUser(
  userId: string,
): Promise<AdminUserDetail | null> {
  try {
    return await serverApi<AdminUserDetail>(
      `/api/admin/users/${encodeURIComponent(userId)}`,
    );
  } catch (error) {
    adminLogger.error("Failed to load user", { error, userId });
    return null;
  }
}

export async function listAdminSessions(params: {
  page?: number;
  pageSize?: number;
  activeOnly?: boolean;
}): Promise<Paged<AdminSession>> {
  const query = new URLSearchParams();
  query.set("page", String(params.page ?? 1));
  query.set("pageSize", String(params.pageSize ?? 50));
  query.set("activeOnly", String(params.activeOnly ?? true));

  try {
    return await serverApi<Paged<AdminSession>>(`/api/admin/sessions?${query}`);
  } catch (error) {
    adminLogger.error("Failed to list sessions", { error });
    return { items: [], totalCount: 0, page: 1, pageSize: 50, totalPages: 0 };
  }
}
