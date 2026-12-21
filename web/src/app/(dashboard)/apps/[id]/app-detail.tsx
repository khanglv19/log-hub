"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, Check, Copy, KeyRound, Plus } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Field, Input, Select } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, ApiError, type ApiKey, type App } from "@/lib/api";
import { useIsAdmin } from "@/lib/use-me";
import { formatDateTime, formatRelative } from "@/lib/utils";
import { RetentionFields } from "../retention-fields";

export function AppDetail({ id }: { id: string }) {
  const app = useQuery({ queryKey: ["apps", id], queryFn: () => api<App>(`/apps/${id}`) });

  if (app.isPending) return <Spinner />;
  if (app.isError)
    return (
      <div className="p-8">
        <ErrorBox>{app.error instanceof ApiError && app.error.status === 404 ? "Không tìm thấy ứng dụng." : app.error.message}</ErrorBox>
      </div>
    );

  return (
    <div>
      <PageHeader
        title={app.data.name}
        description={
          <span className="inline-flex items-center gap-2">
            <Link href="/apps" className="inline-flex items-center gap-1 text-blue-700 hover:underline dark:text-blue-400">
              <ArrowLeft className="size-3.5" /> Ứng dụng
            </Link>
            · mã <code className="font-mono">{app.data.slug}</code> · tạo {formatDateTime(app.data.createdAt)}
          </span>
        }
        actions={
          <Link href={`/logs?app=${app.data.slug}`}>
            <Button variant="secondary">Xem log</Button>
          </Link>
        }
      />
      <div className="grid items-start gap-6 p-8 xl:grid-cols-[3fr_2fr]">
        <KeysCard app={app.data} />
        <SettingsCard key={app.dataUpdatedAt} app={app.data} />
      </div>
    </div>
  );
}

function Card({ title, actions, children }: { title: string; actions?: React.ReactNode; children: React.ReactNode }) {
  return (
    <section className="rounded-lg border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
      <div className="flex items-center justify-between border-b border-slate-200 px-5 py-3 dark:border-slate-800">
        <h2 className="font-semibold">{title}</h2>
        {actions}
      </div>
      <div className="p-5">{children}</div>
    </section>
  );
}

function SettingsCard({ app }: { app: App }) {
  const isAdmin = useIsAdmin();
  const queryClient = useQueryClient();
  const [form, setForm] = useState({
    name: app.name,
    description: app.description ?? "",
    retention: app.retention,
    isActive: app.isActive,
  });

  const save = useMutation({
    mutationFn: () => api<App>(`/apps/${app.id}`, { method: "PUT", json: form }),
    onSuccess: (updated) => {
      queryClient.setQueryData(["apps", app.id], updated);
      queryClient.invalidateQueries({ queryKey: ["apps"], exact: true });
    },
  });
  const errors = save.error instanceof ApiError ? save.error.errors : undefined;

  return (
    <Card title="Cài đặt">
      <div className="space-y-4">
        {save.error && !errors && <ErrorBox>{save.error.message}</ErrorBox>}
        <Field label="Tên" error={errors?.name?.[0]}>
          <Input value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} disabled={!isAdmin} />
        </Field>
        <Field label="Mô tả" error={errors?.description?.[0]}>
          <Input value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} disabled={!isAdmin} />
        </Field>
        <div className="space-y-1">
          <p className="text-sm font-medium text-slate-700 dark:text-slate-300">Thời hạn lưu log (ngày)</p>
          <RetentionFields value={form.retention} onChange={(retention) => setForm({ ...form, retention })} disabled={!isAdmin} />
          <p className="text-xs text-slate-500">Áp dụng cho log nhận từ giờ trở đi. Log cũ giữ thời hạn lúc được ghi.</p>
          {errors?.retention && <p className="text-xs text-red-600">{errors.retention[0]}</p>}
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={form.isActive}
            onChange={(e) => setForm({ ...form, isActive: e.target.checked })}
            disabled={!isAdmin}
            className="size-4"
          />
          Đang nhận log (bỏ chọn để mọi API key của ứng dụng này bị từ chối)
        </label>
        {isAdmin && (
          <div className="flex items-center justify-end gap-3">
            {save.isSuccess && (
              <span className="inline-flex items-center gap-1 text-sm text-emerald-700">
                <Check className="size-4" /> Đã lưu
              </span>
            )}
            <Button onClick={() => save.mutate()} disabled={save.isPending}>
              {save.isPending ? "Đang lưu…" : "Lưu cài đặt"}
            </Button>
          </div>
        )}
      </div>
    </Card>
  );
}

function KeysCard({ app }: { app: App }) {
  const isAdmin = useIsAdmin();
  const queryClient = useQueryClient();
  const [creating, setCreating] = useState(false);
  const [revoking, setRevoking] = useState<ApiKey | null>(null);
  const keys = useQuery({ queryKey: ["apps", app.id, "keys"], queryFn: () => api<ApiKey[]>(`/apps/${app.id}/keys`) });

  const revoke = useMutation({
    mutationFn: (key: ApiKey) => api<void>(`/apps/${app.id}/keys/${key.id}`, { method: "DELETE" }),
    onSuccess: () => {
      setRevoking(null);
      queryClient.invalidateQueries({ queryKey: ["apps"] });
    },
  });

  return (
    <Card
      title="API key"
      actions={
        isAdmin && (
          <Button size="sm" onClick={() => setCreating(true)}>
            <Plus className="size-4" /> Tạo key
          </Button>
        )
      }
    >
      {keys.isPending ? (
        <Spinner />
      ) : keys.isError ? (
        <ErrorBox>{keys.error.message}</ErrorBox>
      ) : keys.data.length === 0 ? (
        <Empty title="Chưa có API key">Tạo một key rồi dán vào cấu hình Serilog của ứng dụng.</Empty>
      ) : (
        <div className="overflow-x-auto">
        <table className="w-full whitespace-nowrap text-sm">
          <thead className="text-left text-xs uppercase tracking-wide text-slate-500">
            <tr>
              <th className="pb-2 font-medium">Tên</th>
              <th className="pb-2 font-medium">Môi trường</th>
              <th className="pb-2 font-medium">Key</th>
              <th className="pb-2 font-medium">Lần cuối dùng</th>
              <th className="pb-2" />
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
            {keys.data.map((key) => (
              <tr key={key.id} className={key.revokedAt ? "text-slate-400" : ""}>
                <td className="py-2.5">{key.name}</td>
                <td className="py-2.5">
                  <Badge className="bg-slate-100 dark:bg-slate-800">{key.env}</Badge>
                </td>
                <td className="py-2.5 font-mono text-xs">{key.prefix}…</td>
                <td className="py-2.5">{key.revokedAt ? `Thu hồi ${formatRelative(key.revokedAt)}` : formatRelative(key.lastUsedAt)}</td>
                <td className="py-2.5 text-right">
                  {isAdmin && !key.revokedAt && (
                    <Button variant="ghost" size="sm" className="text-red-600" onClick={() => setRevoking(key)}>
                      Thu hồi
                    </Button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        </div>
      )}

      {creating && <CreateKeyDialog app={app} onClose={() => setCreating(false)} />}
      {revoking && (
        <Dialog
          open
          onClose={() => setRevoking(null)}
          title="Thu hồi API key?"
          footer={
            <>
              <Button variant="secondary" onClick={() => setRevoking(null)}>
                Hủy
              </Button>
              <Button variant="danger" onClick={() => revoke.mutate(revoking)} disabled={revoke.isPending}>
                {revoke.isPending ? "Đang thu hồi…" : "Thu hồi"}
              </Button>
            </>
          }
        >
          {revoke.error && <ErrorBox>{revoke.error.message}</ErrorBox>}
          <p className="text-sm">
            Key <strong>{revoking.name}</strong> (<code className="font-mono">{revoking.prefix}…</code>) sẽ bị từ chối trong tối đa 5 phút.
            Ứng dụng đang dùng key này sẽ không gửi được log nữa. Không hoàn tác được.
          </p>
        </Dialog>
      )}
    </Card>
  );
}

function CreateKeyDialog({ app, onClose }: { app: App; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [form, setForm] = useState({ name: "", env: "production" });
  const [copied, setCopied] = useState(false);
  const [nameMissing, setNameMissing] = useState(false);

  const submit = () => {
    if (!form.name.trim()) {
      setNameMissing(true);
      return;
    }
    create.mutate();
  };

  const create = useMutation({
    mutationFn: () => api<{ key: ApiKey; rawKey: string }>(`/apps/${app.id}/keys`, { method: "POST", json: form }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["apps"] }),
  });
  const errors = create.error instanceof ApiError ? create.error.errors : undefined;

  if (create.data) {
    const raw = create.data.rawKey;
    const snippet = JSON.stringify(
      { Name: "LogHub", Args: { serverUrl: typeof window === "undefined" ? "" : "http://localhost:5080", apiKey: raw } },
      null,
      2,
    );
    return (
      <Dialog open onClose={onClose} title="API key đã được tạo" footer={<Button onClick={onClose}>Tôi đã lưu key</Button>}>
        <div className="rounded-md border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900 dark:border-amber-800 dark:bg-amber-950 dark:text-amber-200">
          Đây là lần duy nhất key được hiển thị. LogHub chỉ lưu bản băm, không xem lại được.
        </div>
        <div className="flex gap-2">
          <Input readOnly value={raw} className="font-mono text-xs" onFocus={(e) => e.currentTarget.select()} />
          <Button
            variant="secondary"
            onClick={async () => {
              await navigator.clipboard.writeText(raw);
              setCopied(true);
            }}
          >
            {copied ? <Check className="size-4" /> : <Copy className="size-4" />}
          </Button>
        </div>
        <div className="space-y-1">
          <p className="text-sm font-medium">Thêm vào mục Serilog:WriteTo trong appsettings.json</p>
          <pre className="overflow-auto rounded-md bg-slate-100 p-3 font-mono text-xs dark:bg-slate-950">{snippet}</pre>
        </div>
      </Dialog>
    );
  }

  return (
    <Dialog
      open
      onClose={onClose}
      title={`Tạo API key cho ${app.name}`}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Hủy
          </Button>
          <Button onClick={submit} disabled={create.isPending}>
            <KeyRound className="size-4" /> {create.isPending ? "Đang tạo…" : "Tạo key"}
          </Button>
        </>
      }
    >
      {create.error && !errors && <ErrorBox>{create.error.message}</ErrorBox>}
      <Field label="Tên key" hint="Để nhận ra key dùng ở đâu, vd: Máy tính cửa hàng." error={nameMissing ? "Nhập tên key trước khi tạo." : errors?.name?.[0]}>
        <Input
          value={form.name}
          onChange={(e) => {
            setForm({ ...form, name: e.target.value });
            setNameMissing(false);
          }}
          onKeyDown={(e) => {
            if (e.key === "Enter") submit();
          }}
          autoFocus
        />
      </Field>
      <Field label="Môi trường" hint="Key production bắt đầu bằng lh_live_, môi trường khác bằng lh_test_." error={errors?.env?.[0]}>
        <Select value={form.env} onChange={(e) => setForm({ ...form, env: e.target.value })}>
          <option value="production">production</option>
          <option value="staging">staging</option>
          <option value="development">development</option>
        </Select>
      </Field>
    </Dialog>
  );
}
