"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Field, Input } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, ApiError, type App } from "@/lib/api";
import { useIsAdmin } from "@/lib/use-me";
import { formatRelative } from "@/lib/utils";
import { DEFAULT_RETENTION, RetentionFields } from "./retention-fields";

export function AppList() {
  const isAdmin = useIsAdmin();
  const [creating, setCreating] = useState(false);
  const { data: apps, isPending, error } = useQuery({ queryKey: ["apps"], queryFn: () => api<App[]>("/apps") });

  return (
    <div>
      <PageHeader
        title="Ứng dụng & API key"
        description="Mỗi phần mềm gửi log vào LogHub là một ứng dụng, có API key riêng cho từng môi trường."
        actions={
          isAdmin && (
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" /> Thêm ứng dụng
            </Button>
          )
        }
      />
      <div className="p-8">
        {isPending ? (
          <Spinner />
        ) : error ? (
          <ErrorBox>{error.message}</ErrorBox>
        ) : apps.length === 0 ? (
          <Empty title="Chưa có ứng dụng nào">Thêm ứng dụng đầu tiên rồi tạo API key để bắt đầu gửi log.</Empty>
        ) : (
          <div className="overflow-hidden rounded-lg border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
            <table className="w-full text-sm">
              <thead className="bg-slate-50 text-left text-xs uppercase tracking-wide text-slate-500 dark:bg-slate-950">
                <tr>
                  <th className="px-4 py-3 font-medium">Ứng dụng</th>
                  <th className="px-4 py-3 font-medium">Mã</th>
                  <th className="px-4 py-3 font-medium">Key đang dùng</th>
                  <th className="px-4 py-3 font-medium">Lần cuối nhận log</th>
                  <th className="px-4 py-3 font-medium">Lưu (Debug / Info / Warning+)</th>
                  <th className="px-4 py-3 font-medium">Trạng thái</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
                {apps.map((app) => (
                  <tr key={app.id} className="hover:bg-slate-50 dark:hover:bg-slate-800/50">
                    <td className="px-4 py-3">
                      <Link href={`/apps/${app.id}`} className="font-medium text-blue-700 hover:underline dark:text-blue-400">
                        {app.name}
                      </Link>
                      {app.description && <div className="text-xs text-slate-500">{app.description}</div>}
                    </td>
                    <td className="px-4 py-3 font-mono text-xs">{app.slug}</td>
                    <td className="px-4 py-3">{app.activeKeyCount}</td>
                    <td className="px-4 py-3 text-slate-600 dark:text-slate-400">{formatRelative(app.lastLogAt)}</td>
                    <td className="px-4 py-3 text-slate-600 dark:text-slate-400">
                      {app.retention.debugDays} / {app.retention.informationDays} / {app.retention.warningDays} ngày
                    </td>
                    <td className="px-4 py-3">
                      {app.isActive ? (
                        <Badge className="bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300">Đang nhận log</Badge>
                      ) : (
                        <Badge className="bg-slate-200 text-slate-600 dark:bg-slate-800">Tạm dừng</Badge>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
      {creating && <CreateAppDialog onClose={() => setCreating(false)} />}
    </div>
  );
}

function CreateAppDialog({ onClose }: { onClose: () => void }) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [form, setForm] = useState({ slug: "", name: "", description: "", retention: DEFAULT_RETENTION });

  const create = useMutation({
    mutationFn: () => api<App>("/apps", { method: "POST", json: form }),
    onSuccess: (app) => {
      queryClient.invalidateQueries({ queryKey: ["apps"] });
      router.push(`/apps/${app.id}`);
    },
  });

  const errors = create.error instanceof ApiError ? create.error.errors : undefined;

  return (
    <Dialog
      open
      onClose={onClose}
      title="Thêm ứng dụng"
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Hủy
          </Button>
          <Button onClick={() => create.mutate()} disabled={create.isPending || !form.slug || !form.name}>
            {create.isPending ? "Đang tạo…" : "Tạo ứng dụng"}
          </Button>
        </>
      }
    >
      {create.error && !errors && <ErrorBox>{create.error.message}</ErrorBox>}
      <Field label="Tên ứng dụng" error={errors?.name?.[0]}>
        <Input value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="HardwareHub" autoFocus />
      </Field>
      <Field label="Mã ứng dụng" hint="Chữ thường, số, gạch ngang. Hiện trong mọi log, không đổi được sau này." error={errors?.slug?.[0]}>
        <Input
          value={form.slug}
          onChange={(e) => setForm({ ...form, slug: e.target.value.toLowerCase() })}
          placeholder="hardwarehub"
          className="font-mono"
        />
      </Field>
      <Field label="Mô tả" error={errors?.description?.[0]}>
        <Input value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} placeholder="Không bắt buộc" />
      </Field>
      <div className="space-y-1">
        <p className="text-sm font-medium text-slate-700 dark:text-slate-300">Thời hạn lưu log (ngày)</p>
        <RetentionFields value={form.retention} onChange={(retention) => setForm({ ...form, retention })} />
        {errors?.retention && <p className="text-xs text-red-600">{errors.retention[0]}</p>}
      </div>
    </Dialog>
  );
}
