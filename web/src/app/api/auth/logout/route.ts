import { NextResponse } from "next/server";
import { BACKEND_URL, clearSession, readTokens } from "@/lib/server/session";

export async function POST() {
  const { refreshToken } = await readTokens();
  if (refreshToken) {
    await fetch(`${BACKEND_URL}/api/v1/auth/logout`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ refreshToken }),
      cache: "no-store",
    }).catch(() => undefined);
  }
  await clearSession();
  return new NextResponse(null, { status: 204 });
}
