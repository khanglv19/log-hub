"use client";

import { Activity, AppWindow, BellRing, LayoutDashboard, LogOut, Radio, ScrollText } from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useQueryClient } from "@tanstack/react-query";
import { Suspense, type ReactNode } from "react";
import { cn } from "@/lib/utils";
import { useMe } from "@/lib/use-me";

const nav = [
  { href: "/overview", label: "Tổng quan", icon: LayoutDashboard, soon: "Giai đoạn 2" },
  { href: "/logs", label: "Tìm kiếm log", icon: ScrollText },
  { href: "/live", label: "Live tail", icon: Radio, soon: "Giai đoạn 2" },
  { href: "/alerts", label: "Cảnh báo", icon: BellRing, soon: "Giai đoạn 3" },
  { href: "/apps", label: "Ứng dụng & API key", icon: AppWindow },
];

export function AppShell({ children }: { children: ReactNode }) {
  const { data: me } = useMe();
  const router = useRouter();
  const queryClient = useQueryClient();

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
          <button onClick={logout} className="mt-3 flex items-center gap-2 text-xs text-slate-400 hover:text-white">
            <LogOut className="size-3.5" /> Đăng xuất
          </button>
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
  return (
    <nav className="flex-1 space-y-1 px-3">
      {nav.map(({ href, label, icon: Icon, soon }) => {
        const active = pathname === href || pathname.startsWith(href + "/");
        if (soon) {
          return (
            <div key={href} className="flex cursor-not-allowed items-center gap-3 rounded-md px-3 py-2 text-sm text-slate-500" title={`Có ở ${soon}`}>
              <Icon className="size-4" />
              <span className="flex-1">{label}</span>
              <span className="rounded bg-slate-800 px-1.5 text-[10px] text-slate-400">sắp có</span>
            </div>
          );
        }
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
            {label}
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
