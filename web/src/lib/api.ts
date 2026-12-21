/** Kiểu dữ liệu khớp với DTO của LogHub.Api. */
export type User = { id: string; username: string; displayName: string; role: "Admin" | "Viewer" };

export type Retention = { debugDays: number; informationDays: number; warningDays: number };

export type App = {
  id: string;
  slug: string;
  name: string;
  description: string | null;
  retention: Retention;
  isActive: boolean;
  createdAt: string;
  lastLogAt: string | null;
  activeKeyCount: number;
};

export type ApiKey = {
  id: string;
  name: string;
  env: string;
  prefix: string;
  createdAt: string;
  lastUsedAt: string | null;
  revokedAt: string | null;
};

export type LogItem = {
  id: string;
  timestamp: string;
  app: string;
  env: string;
  level: number;
  levelName: string;
  message: string;
  sourceContext: string | null;
  exceptionType: string | null;
  traceId: string | null;
};

export type LogPage = { items: LogItem[]; nextCursor: string | null };

export type LogDetail = LogItem & {
  receivedAt: string;
  messageTemplate: string | null;
  templateHash: string;
  exception: { type: string | null; message: string | null; raw: string } | null;
  host: string | null;
  spanId: string | null;
  propertiesJson: string | null;
  expireAt: string;
};

export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public errors?: Record<string, string[]>,
  ) {
    super(message);
  }
}

/** Gọi LogHub.Api qua BFF proxy của Next.js (/api/backend/...). */
export async function api<T>(path: string, init?: RequestInit & { json?: unknown }): Promise<T> {
  const { json, ...rest } = init ?? {};
  const res = await fetch(`/api/backend${path}`, {
    ...rest,
    headers: json !== undefined ? { "content-type": "application/json" } : undefined,
    body: json !== undefined ? JSON.stringify(json) : rest.body,
  });

  if (res.status === 401) {
    // Providers bắt lỗi này và chuyển về trang đăng nhập.
    throw new ApiError(401, "Phiên đăng nhập đã hết hạn.");
  }

  if (!res.ok) {
    const problem = await res.json().catch(() => null);
    throw new ApiError(res.status, problem?.detail ?? problem?.title ?? `Lỗi ${res.status}`, problem?.errors);
  }

  return res.status === 204 ? (undefined as T) : ((await res.json()) as T);
}

export type StatsOverview = {
  from: string;
  to: string;
  bucketMinutes: number;
  series: { time: string; counts: number[] }[];
  totals: number[];
  apps: { app: string; total: number; warnings: number; errors: number }[];
  topErrors: {
    templateHash: string;
    app: string;
    level: number;
    levelName: string;
    count: number;
    lastSeen: string;
    message: string;
  }[];
};

export type AlertRule = {
  id: string;
  name: string;
  enabled: boolean;
  app: string | null;
  env: string | null;
  minLevel: number;
  contains: string | null;
  threshold: number;
  windowMinutes: number;
  cooldownMinutes: number;
  telegramChatId: string | null;
  createdAt: string;
  updatedAt: string;
  lastFiredAt: string | null;
};

export type AlertRuleInput = Omit<AlertRule, "id" | "createdAt" | "updatedAt" | "lastFiredAt">;

export type Alert = {
  id: string;
  ruleId: string;
  ruleName: string;
  firedAt: string;
  app: string;
  env: string;
  minLevel: number;
  count: number;
  threshold: number;
  windowMinutes: number;
  sampleMessage: string;
  sampleLogId: string;
  sampleLevel: number;
  status: "Open" | "Acknowledged";
  acknowledgedAt: string | null;
  acknowledgedBy: string | null;
  notificationStatus: "Pending" | "Sending" | "Sent" | "Failed" | "Skipped";
  notificationAttempts: number;
  notificationError: string | null;
};

export type AlertPage = { items: Alert[]; nextBefore: string | null; openCount: number };

export type TelegramStatus = { configured: boolean; botUsername: string | null; error: string | null };

export type TelegramChat = { id: string; title: string; type: string };

export type UserItem = {
  id: string;
  username: string;
  displayName: string;
  role: "Admin" | "Viewer";
  isActive: boolean;
  createdAt: string;
  lastLoginAt: string | null;
};
