"use client";

import { useSearchParams } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { ErrorBox } from "@/components/ui/states";

export function LoginForm() {
  const params = useSearchParams();
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    setPending(true);
    setError(null);
    const res = await fetch("/api/auth/login", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ username: form.get("username"), password: form.get("password") }),
    });
    if (res.ok) {
      const next = params.get("next");
      // Chỉ chuyển tới đường dẫn nội bộ, tránh open redirect.
      window.location.href = next && next.startsWith("/") && !next.startsWith("//") ? next : "/overview";
      return;
    }
    const body = await res.json().catch(() => null);
    setError(body?.detail ?? "Đăng nhập thất bại.");
    setPending(false);
  }

  return (
    <form onSubmit={onSubmit} className="mt-6 space-y-4">
      {error && <ErrorBox>{error}</ErrorBox>}
      <Field label="Tên đăng nhập">
        <Input name="username" autoComplete="username" required autoFocus />
      </Field>
      <Field label="Mật khẩu">
        <Input name="password" type="password" autoComplete="current-password" required />
      </Field>
      <Button type="submit" className="w-full" disabled={pending}>
        {pending ? "Đang đăng nhập…" : "Đăng nhập"}
      </Button>
    </form>
  );
}
