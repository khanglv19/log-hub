import { NextResponse, type NextRequest } from "next/server";

const REFRESH_COOKIE = "lh_rt";

/** Chặn trang dashboard khi chưa đăng nhập; đã đăng nhập thì không cho quay lại trang /login. */
export function proxy(request: NextRequest) {
  const loggedIn = request.cookies.has(REFRESH_COOKIE);
  const { pathname, search } = request.nextUrl;

  if (pathname === "/login") {
    return loggedIn ? NextResponse.redirect(new URL("/overview", request.url)) : NextResponse.next();
  }

  if (!loggedIn) {
    const url = new URL("/login", request.url);
    if (pathname !== "/") url.searchParams.set("next", pathname + search);
    return NextResponse.redirect(url);
  }

  return NextResponse.next();
}

export const config = {
  matcher: ["/((?!api|_next/static|_next/image|favicon.ico|.*\\.(?:svg|png|ico)$).*)"],
};
