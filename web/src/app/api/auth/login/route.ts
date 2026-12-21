import { NextResponse } from "next/server";
import { BACKEND_URL, saveSession, type AuthResponse } from "@/lib/server/session";

export async function POST(request: Request) {
  const body = await request.json().catch(() => null);
  let res: Response;
  try {
    res = await fetch(`${BACKEND_URL}/api/v1/auth/login`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ username: body?.username ?? "", password: body?.password ?? "" }),
      cache: "no-store",
    });
  } catch {
    return NextResponse.json({ detail: "Không kết nối được LogHub API." }, { status: 502 });
  }

  if (res.status === 429) {
    return NextResponse.json({ detail: "Đăng nhập sai quá nhiều lần, hãy thử lại sau 1 phút." }, { status: 429 });
  }
  if (!res.ok) {
    return NextResponse.json({ detail: "Sai tên đăng nhập hoặc mật khẩu." }, { status: 401 });
  }

  const auth = (await res.json()) as AuthResponse;
  await saveSession(auth);
  return NextResponse.json(auth.user);
}
