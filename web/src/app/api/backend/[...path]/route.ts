import { NextResponse, type NextRequest } from "next/server";
import { callBackend } from "@/lib/server/session";

/**
 * BFF proxy: trình duyệt gọi /api/backend/..., server Next.js gắn access token từ cookie rồi chuyển tới
 * /api/v1/... của LogHub.Api. Nhờ vậy token không bao giờ lộ ra JavaScript phía trình duyệt.
 */
async function forward(request: NextRequest, ctx: RouteContext<"/api/backend/[...path]">) {
  const { path } = await ctx.params;
  if (path[0] === "auth") {
    return NextResponse.json({ detail: "Không hỗ trợ." }, { status: 404 });
  }

  const target = `/api/v1/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`;
  const hasBody = request.method !== "GET" && request.method !== "HEAD";
  const body = hasBody ? await request.text() : undefined;

  let res: Response | null;
  try {
    res = await callBackend(target, {
      method: request.method,
      headers: hasBody ? { "content-type": request.headers.get("content-type") ?? "application/json" } : {},
      body,
      // Trình duyệt đóng trang thì hủy luôn kết nối tới API (quan trọng với live tail).
      signal: request.signal,
    });
  } catch {
    return NextResponse.json({ detail: "Không kết nối được LogHub API." }, { status: 502 });
  }

  if (!res) {
    return NextResponse.json({ detail: "Phiên đăng nhập đã hết hạn." }, { status: 401 });
  }

  const contentType = res.headers.get("content-type") ?? "application/json";
  if (contentType.startsWith("text/event-stream")) {
    // Live tail: chuyển thẳng luồng Server-Sent Events, không gom vào bộ nhớ.
    return new Response(res.body, {
      status: res.status,
      headers: { "content-type": contentType, "cache-control": "no-cache, no-transform", "x-accel-buffering": "no" },
    });
  }

  return new NextResponse(res.status === 204 ? null : await res.arrayBuffer(), {
    status: res.status,
    headers: { "content-type": contentType },
  });
}

export { forward as GET, forward as POST, forward as PUT, forward as DELETE };
