import type { Metadata } from "next";
import { Suspense } from "react";
import { LoginForm } from "./login-form";

export const metadata: Metadata = { title: "Đăng nhập" };

export default function LoginPage() {
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-900 px-4">
      <div className="w-full max-w-sm rounded-xl bg-white p-8 shadow-xl dark:bg-slate-900 dark:ring-1 dark:ring-slate-800">
        <h1 className="text-2xl font-semibold">LogHub</h1>
        <p className="mt-1 text-sm text-slate-500">Hệ thống log tập trung</p>
        <Suspense>
          <LoginForm />
        </Suspense>
      </div>
    </div>
  );
}
