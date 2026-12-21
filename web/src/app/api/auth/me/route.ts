import { NextResponse } from "next/server";
import { callBackend } from "@/lib/server/session";

export async function GET() {
  const res = await callBackend("/api/v1/auth/me");
  if (!res || !res.ok) {
    return NextResponse.json({ detail: "Chưa đăng nhập." }, { status: 401 });
  }
  return NextResponse.json(await res.json());
}
