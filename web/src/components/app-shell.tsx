"use client";

import { Activity, AppWindow, BellRing, KeyRound, LayoutDashboard, LogOut, Radio, ScrollText, Users } from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Suspense, useState, type ReactNode } from "react";
import { ChangePasswordDialog } from "@/components/change-password";
import { cn } from "@/lib/utils";
import { useMe } from "@/lib/use-me";
import { api } from "@/lib/api";

const nav = [
  { href: "/overview", label: "Tổng quan", icon: LayoutDashboard },
  { href: "/logs", label: "Tìm kiếm log", icon: ScrollText },
  { href: "/live", label: "Live tail", icon: Radio },
  { href: "/alerts", label: "Cảnh báo", icon: BellRing, badge: true },
  { href: "/apps", label: "Ứng dụng & API key", icon: AppWindow },
  { href: "/users", label: "Người dùng", icon: Users, adminOnly: true },
];

export function AppShell({ children }: { children: ReactNode }) {
  const { data: me } = useMe();
  const router = useRouter();
  const queryClient = useQueryClient();
  const [changingPassword, setChangingPassword] = useState(false);

  async function logout() {
    await fetch("/api/auth/logout", { method: "POST" });
    queryClient.clear();
    router.replace("/login");
  }

  return (
    <div className="flex min-h-screen">
      <aside className="sticky top-0 flex h-screen w-60 shrink-0 flex-col bg-slate-900 text-slate-300">
        <div className="flex items-center gap-2 px-5 py-5 text-white">
          <Activity className="size-5 text-blue-400" />
          <span className="text-lg font-semibold tracking-tight">LogHub</span>
        </div>
        <Suspense fallback={<div className="flex-1" />}>
          <Nav />
        </Suspense>
        <div className="border-t border-slate-800 px-4 py-4">
          <div className="text-sm text-white">{me?.displayName ?? "…"}</div>
          <div className="text-xs text-slate-500">
            {me?.username} · {me?.role === "Admin" ? "Quản trị" : me?.role === "Viewer" ? "Chỉ xem" : ""}
          </div>
          <div className="mt-3 flex gap-4">
            <button onClick={() => setChangingPassword(true)} className="flex items-center gap-2 text-xs text-slate-400 hover:text-white">
              <KeyRound className="size-3.5" /> Đổi mật khẩu
            </button>
            <button onClick={logout} className="flex items-center gap-2 text-xs text-slate-400 hover:text-white">
              <LogOut className="size-3.5" /> Đăng xuất
            </button>
          </div>
          {changingPassword && <ChangePasswordDialog onClose={() => setChangingPassword(false)} />}
        </div>
      </aside>
      <main className="min-w-0 flex-1 bg-slate-50 dark:bg-slate-950">
        <Suspense>{children}</Suspense>
      </main>
    </div>
  );
}

function Nav() {
  const pathname = usePathname();
  // Số cảnh báo đang mở, hiện cạnh mục "Cảnh báo".
  const summary = useQuery({
    queryKey: ["alert-summary"],
    queryFn: () => api<{ open: number }>("/alerts/summary"),
    refetchInterval: 30_000,
  });
  const openAlerts = summary.data?.open ?? 0;
  const isAdmin = useMe().data?.role === "Admin";
  return (
    <nav className="flex-1 space-y-1 px-3">
      {nav.filter((item) => !item.adminOnly || isAdmin).map(({ href, label, icon: Icon, badge }) => {
        const active = pathname === href || pathname.startsWith(href + "/");
        return (
          <Link
            key={href}
            href={href}
            className={cn(
              "flex items-center gap-3 rounded-md px-3 py-2 text-sm transition-colors",
              active ? "bg-slate-800 text-white" : "hover:bg-slate-800/60 hover:text-white",
            )}
          >
            <Icon className="size-4" />
            <span className="flex-1">{label}</span>
            {badge && openAlerts > 0 && (
              <span className="rounded-full bg-red-600 px-1.5 text-[11px] font-semibold text-white">{openAlerts > 99 ? "99+" : openAlerts}</span>
            )}
          </Link>
        );
      })}
    </nav>
  );
}

export function PageHeader({ title, description, actions }: { title: string; description?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 border-b border-slate-200 bg-white px-8 py-5 dark:border-slate-800 dark:bg-slate-900">
      <div>
        <h1 className="text-xl font-semibold text-slate-900 dark:text-white">{title}</h1>
        {description && <p className="mt-1 text-sm text-slate-500">{description}</p>}
      </div>
      {actions && <div className="flex gap-2">{actions}</div>}
    </div>
  );
}
