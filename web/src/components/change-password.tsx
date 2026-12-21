"use client";

import { useMutation } from "@tanstack/react-query";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Field, Input } from "@/components/ui/field";
import { ErrorBox } from "@/components/ui/states";
import { ApiError } from "@/lib/api";

export function ChangePasswordDialog({ onClose }: { onClose: () => void }) {
  const [form, setForm] = useState({ currentPassword: "", newPassword: "", confirm: "" });
  const [mismatch, setMismatch] = useState(false);
  const change = useMutation({
    mutationFn: async () => {
      const res = await fetch("/api/auth/change-password", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ currentPassword: form.currentPassword, newPassword: form.newPassword }),
      });
      if (!res.ok) {
        const problem = await res.json().catch(() => null);
        throw new ApiError(res.status, problem?.detail ?? problem?.title ?? `Lỗi ${res.status}`, problem?.errors);
      }
    },
  });
  const errors = change.error instanceof ApiError ? change.error.errors : undefined;

  function submit() {
    if (form.newPassword !== form.confirm) {
      setMismatch(true);
      return;
    }
    change.mutate();
  }

  return (
    <Dialog
      open
      onClose={onClose}
      title="Đổi mật khẩu"
      footer={
        change.isSuccess ? (
          <Button onClick={onClose}>Xong</Button>
        ) : (
          <>
            <Button variant="secondary" onClick={onClose}>
              Hủy
            </Button>
            <Button onClick={submit} disabled={change.isPending}>
              Đổi mật khẩu
            </Button>
          </>
        )
      }
    >
      {change.isSuccess ? (
        <p className="text-sm">Đã đổi mật khẩu. Các thiết bị khác đang đăng nhập tài khoản này đã bị đăng xuất.</p>
      ) : (
        <>
          {change.error && !errors && <ErrorBox>{change.error.message}</ErrorBox>}
          <Field label="Mật khẩu hiện tại" error={errors?.currentPassword?.[0]}>
            <Input type="password" autoComplete="current-password" value={form.currentPassword} onChange={(e) => setForm({ ...form, currentPassword: e.target.value })} autoFocus />
          </Field>
          <Field label="Mật khẩu mới" hint="Tối thiểu 8 ký tự." error={errors?.newPassword?.[0]}>
            <Input type="password" autoComplete="new-password" value={form.newPassword} onChange={(e) => setForm({ ...form, newPassword: e.target.value })} />
          </Field>
          <Field label="Nhập lại mật khẩu mới" error={mismatch ? "Hai lần nhập không khớp." : undefined}>
            <Input
              type="password"
              autoComplete="new-password"
              value={form.confirm}
              onChange={(e) => {
                setForm({ ...form, confirm: e.target.value });
                setMismatch(false);
              }}
            />
          </Field>
        </>
      )}
    </Dialog>
  );
}
