import "server-only";
import { cookies } from "next/headers";

/** Địa chỉ LogHub.Api, chỉ server Next.js biết; trình duyệt không gọi thẳng API. */
export const BACKEND_URL = (process.env.LOGHUB_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

export const ACCESS_COOKIE = "lh_at";
export const REFRESH_COOKIE = "lh_rt";

export type User = { id: string; username: string; displayName: string; role: "Admin" | "Viewer" };

export type AuthResponse = {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: User;
};

const baseCookie = {
  httpOnly: true,
  sameSite: "lax" as const,
  secure: process.env.NODE_ENV === "production" && process.env.LOGHUB_INSECURE_COOKIES !== "true",
  path: "/",
};

/** Token nằm trong cookie httpOnly: JavaScript trên trình duyệt không đọc được, giảm rủi ro XSS lấy cắp token. */
export async function saveSession(auth: AuthResponse) {
  const store = await cookies();
  store.set(ACCESS_COOKIE, auth.accessToken, { ...baseCookie, expires: new Date(auth.accessTokenExpiresAt) });
  store.set(REFRESH_COOKIE, auth.refreshToken, { ...baseCookie, expires: new Date(auth.refreshTokenExpiresAt) });
}

export async function clearSession() {
  const store = await cookies();
  store.delete(ACCESS_COOKIE);
  store.delete(REFRESH_COOKIE);
}

export async function readTokens() {
  const store = await cookies();
  return {
    accessToken: store.get(ACCESS_COOKIE)?.value,
    refreshToken: store.get(REFRESH_COOKIE)?.value,
  };
}

/** Đổi refresh token lấy cặp token mới (backend xoay vòng refresh token mỗi lần). */
export async function refreshSession(refreshToken: string): Promise<AuthResponse | null> {
  const res = await fetch(`${BACKEND_URL}/api/v1/auth/refresh`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ refreshToken }),
    cache: "no-store",
  });
  if (!res.ok) return null;
  const auth = (await res.json()) as AuthResponse;
  await saveSession(auth);
  return auth;
}

/**
 * Gọi LogHub.Api kèm access token. Token hết hạn (401) thì tự làm mới một lần rồi gọi lại.
 * Trả về null khi phiên đăng nhập không còn hợp lệ.
 */
export async function callBackend(path: string, init: RequestInit = {}): Promise<Response | null> {
  const { accessToken, refreshToken } = await readTokens();

  const send = (token: string) =>
    fetch(`${BACKEND_URL}${path}`, {
      ...init,
      headers: { ...(init.headers as Record<string, string>), authorization: `Bearer ${token}` },
      cache: "no-store",
    });

  if (accessToken) {
    const res = await send(accessToken);
    if (res.status !== 401) return res;
  }

  if (!refreshToken) return null;
  const refreshed = await refreshSession(refreshToken);
  if (!refreshed) {
    await clearSession();
    return null;
  }
  return send(refreshed.accessToken);
}
