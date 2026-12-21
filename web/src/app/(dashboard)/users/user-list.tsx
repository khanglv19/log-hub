"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { KeyRound, Pencil, Plus } from "lucide-react";
import { useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Field, Input, Select } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, ApiError, type UserItem } from "@/lib/api";
import { useIsAdmin, useMe } from "@/lib/use-me";
import { cn, formatRelative } from "@/lib/utils";

export function UserList() {
  const isAdmin = useIsAdmin();
  const me = useMe();
  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<UserItem | null>(null);
  const [resetting, setResetting] = useState<UserItem | null>(null);
  const users = useQuery({ queryKey: ["users"], queryFn: () => api<UserItem[]>("/users"), enabled: isAdmin });

  if (me.data && !isAdmin)
    return (
      <div className="p-8">
        <ErrorBox>Chỉ quản trị viên mới xem được trang này.</ErrorBox>
      </div>
    );

  return (
    <div>
      <PageHeader
        title="Người dùng"
        description="Tài khoản đăng nhập dashboard. Quản trị được sửa cấu hình; Chỉ xem được tìm log, xem tổng quan và đánh dấu cảnh báo đã xử lý."
        actions={
          <Button onClick={() => setCreating(true)}>
            <Plus className="size-4" /> Thêm người dùng
          </Button>
        }
      />
      <div className="p-8">
        {users.isPending ? (
          <Spinner />
        ) : users.isError ? (
          <ErrorBox>{users.error.message}</ErrorBox>
        ) : users.data.length === 0 ? (
          <Empty title="Chưa có người dùng" />
        ) : (
          <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
            <table className="w-full text-sm">
              <thead className="bg-slate-50 text-left text-xs uppercase tracking-wide text-slate-500 dark:bg-slate-950">
                <tr>
                  <th className="px-4 py-3 font-medium">Tên đăng nhập</th>
                  <th className="px-4 py-3 font-medium">Tên hiển thị</th>
                  <th className="px-4 py-3 font-medium">Vai trò</th>
                  <th className="px-4 py-3 font-medium">Đăng nhập gần nhất</th>
                  <th className="px-4 py-3 font-medium">Trạng thái</th>
                  <th className="px-4 py-3" />
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
                {users.data.map((u) => (
                  <tr key={u.id} className={cn(!u.isActive && "text-slate-400")}>
                    <td className="px-4 py-3 font-mono">
                      {u.username}
                      {u.id === me.data?.id && <span className="ml-2 font-sans text-xs text-slate-500">(bạn)</span>}
                    </td>
                    <td className="px-4 py-3">{u.displayName}</td>
                    <td className="px-4 py-3">{u.role === "Admin" ? "Quản trị" : "Chỉ xem"}</td>
                    <td className="whitespace-nowrap px-4 py-3">{u.lastLoginAt ? formatRelative(u.lastLoginAt) : "Chưa đăng nhập"}</td>
                    <td className="px-4 py-3">
                      <Badge className={u.isActive ? "bg-green-100 text-green-800 dark:bg-green-950 dark:text-green-300" : "bg-slate-100 text-slate-600 dark:bg-slate-800"}>
                        {u.isActive ? "Đang dùng" : "Đã khóa"}
                      </Badge>
                    </td>
                    <td className="whitespace-nowrap px-4 py-3 text-right">
                      <Button variant="ghost" size="sm" onClick={() => setEditing(u)} aria-label="Sửa">
                        <Pencil className="size-4" />
                      </Button>
                      <Button variant="ghost" size="sm" onClick={() => setResetting(u)} title="Đặt lại mật khẩu">
                        <KeyRound className="size-4" />
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
      {(creating || editing) && (
        <UserDialog
          user={editing}
          onClose={() => {
            setCreating(false);
            setEditing(null);
          }}
        />
      )}
      {resetting && <ResetPasswordDialog user={resetting} onClose={() => setResetting(null)} />}
    </div>
  );
}

function UserDialog({ user, onClose }: { user: UserItem | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [form, setForm] = useState({
    username: user?.username ?? "",
    displayName: user?.displayName ?? "",
    role: user?.role ?? "Viewer",
    isActive: user?.isActive ?? true,
    password: "",
  });
  const save = useMutation({
    mutationFn: () =>
      user
        ? api(`/users/${user.id}`, { method: "PUT", json: { displayName: form.displayName, role: form.role, isActive: form.isActive } })
        : api("/users", { method: "POST", json: { username: form.username, displayName: form.displayName, role: form.role, password: form.password } }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["users"] });
      onClose();
    },
  });
  const errors = save.error instanceof ApiError ? save.error.errors : undefined;

  return (
    <Dialog
      open
      onClose={onClose}
      title={user ? `Sửa ${user.username}` : "Thêm người dùng"}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Hủy
          </Button>
          <Button onClick={() => save.mutate()} disabled={save.isPending}>
            {save.isPending ? "Đang lưu…" : "Lưu"}
          </Button>
        </>
      }
    >
      {save.error && !errors && <ErrorBox>{save.error.message}</ErrorBox>}
      {!user && (
        <Field label="Tên đăng nhập" hint="Chữ thường, số, dấu chấm, gạch dưới." error={errors?.username?.[0]}>
          <Input value={form.username} onChange={(e) => setForm({ ...form, username: e.target.value })} autoFocus />
        </Field>
      )}
      <Field label="Tên hiển thị" error={errors?.displayName?.[0]}>
        <Input value={form.displayName} onChange={(e) => setForm({ ...form, displayName: e.target.value })} />
      </Field>
      <Field label="Vai trò" error={errors?.role?.[0]}>
        <Select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as UserItem["role"] })}>
          <option value="Viewer">Chỉ xem</option>
          <option value="Admin">Quản trị</option>
        </Select>
      </Field>
      {user ? (
        <Field label="Trạng thái" hint="Khóa tài khoản thì người đó bị đăng xuất trong tối đa 15 phút.">
          <Select value={form.isActive ? "1" : "0"} onChange={(e) => setForm({ ...form, isActive: e.target.value === "1" })}>
            <option value="1">Đang dùng</option>
            <option value="0">Khóa</option>
          </Select>
        </Field>
      ) : (
        <Field label="Mật khẩu ban đầu" hint="Tối thiểu 8 ký tự. Người dùng tự đổi sau khi đăng nhập." error={errors?.password?.[0]}>
          <Input type="password" autoComplete="new-password" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} />
        </Field>
      )}
    </Dialog>
  );
}

function ResetPasswordDialog({ user, onClose }: { user: UserItem; onClose: () => void }) {
  const [password, setPassword] = useState("");
  const reset = useMutation({ mutationFn: () => api(`/users/${user.id}/reset-password`, { method: "POST", json: { password } }) });
  const errors = reset.error instanceof ApiError ? reset.error.errors : undefined;
  return (
    <Dialog
      open
      onClose={onClose}
      title={`Đặt lại mật khẩu cho ${user.username}`}
      footer={
        reset.isSuccess ? (
          <Button onClick={onClose}>Xong</Button>
        ) : (
          <>
            <Button variant="secondary" onClick={onClose}>
              Hủy
            </Button>
            <Button onClick={() => reset.mutate()} disabled={reset.isPending}>
              Đặt lại
            </Button>
          </>
        )
      }
    >
      {reset.isSuccess ? (
        <p className="text-sm">Đã đặt mật khẩu mới. Mọi phiên đăng nhập cũ của {user.username} đã bị đăng xuất.</p>
      ) : (
        <>
          {reset.error && !errors && <ErrorBox>{reset.error.message}</ErrorBox>}
          <Field label="Mật khẩu mới" hint="Tối thiểu 8 ký tự." error={errors?.password?.[0]}>
            <Input type="password" autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} autoFocus />
          </Field>
        </>
      )}
    </Dialog>
  );
}
