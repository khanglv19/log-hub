import { NextResponse } from "next/server";
import { callBackend, saveSession, type AuthResponse } from "@/lib/server/session";

/** Đổi mật khẩu: backend thu hồi mọi phiên cũ và trả cặp token mới, lưu ngay vào cookie để không bị đăng xuất. */
export async function POST(request: Request) {
  const body = await request.text();
  let res: Response | null;
  try {
    res = await callBackend("/api/v1/auth/change-password", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body,
    });
  } catch {
    return NextResponse.json({ detail: "Không kết nối được LogHub API." }, { status: 502 });
  }
  if (!res) return NextResponse.json({ detail: "Phiên đăng nhập đã hết hạn." }, { status: 401 });
  if (!res.ok) {
    return new NextResponse(await res.arrayBuffer(), { status: res.status, headers: { "content-type": res.headers.get("content-type") ?? "application/json" } });
  }
  await saveSession((await res.json()) as AuthResponse);
  return new NextResponse(null, { status: 204 });
}
