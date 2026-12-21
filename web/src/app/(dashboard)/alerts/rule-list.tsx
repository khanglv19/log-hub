"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Bot, Pencil, Search, Send, Trash2 } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Field, Input, Select } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, ApiError, type AlertRule, type AlertRuleInput, type App, type TelegramChat, type TelegramStatus } from "@/lib/api";
import { useIsAdmin } from "@/lib/use-me";
import { cn, formatRelative, LEVELS } from "@/lib/utils";

const EMPTY: AlertRuleInput = {
  name: "",
  enabled: true,
  app: null,
  env: null,
  minLevel: 4,
  contains: null,
  threshold: 1,
  windowMinutes: 5,
  cooldownMinutes: 30,
  telegramChatId: null,
};

export function describeRule(r: AlertRuleInput) {
  const scope = [r.app ?? "mọi ứng dụng", r.env].filter(Boolean).join(" / ");
  const what = `log ${LEVELS[r.minLevel]} trở lên${r.contains ? ` chứa “${r.contains}”` : ""}`;
  const when = r.threshold <= 1 ? `Có ${what}` : `Từ ${r.threshold} ${what} trong ${r.windowMinutes} phút`;
  return `${when} ở ${scope}`;
}

export function RuleList({ creating, onCreatingChange }: { creating: boolean; onCreatingChange: (v: boolean) => void }) {
  const isAdmin = useIsAdmin();
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<AlertRule | null>(null);
  const [deleting, setDeleting] = useState<AlertRule | null>(null);
  const rules = useQuery({ queryKey: ["alert-rules"], queryFn: () => api<AlertRule[]>("/alert-rules") });

  const toggle = useMutation({
    mutationFn: (r: AlertRule) => api<AlertRule>(`/alert-rules/${r.id}`, { method: "PUT", json: { ...r, enabled: !r.enabled } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["alert-rules"] }),
  });
  const remove = useMutation({
    mutationFn: (r: AlertRule) => api(`/alert-rules/${r.id}`, { method: "DELETE" }),
    onSuccess: () => {
      setDeleting(null);
      queryClient.invalidateQueries({ queryKey: ["alert-rules"] });
    },
  });

  return (
    <div className="space-y-4">
      {isAdmin && <TelegramBanner />}
      {rules.isPending ? (
        <Spinner />
      ) : rules.isError ? (
        <ErrorBox>{rules.error.message}</ErrorBox>
      ) : rules.data.length === 0 ? (
        <Empty title="Chưa có luật cảnh báo nào">
          Ví dụ: &quot;Có log Error trở lên ở hardwarehub thì nhắn Telegram&quot;. {isAdmin && "Bấm Thêm luật để tạo."}
        </Empty>
      ) : (
        <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
          <table className="w-full text-sm">
            <thead className="bg-slate-50 text-left text-xs uppercase tracking-wide text-slate-500 dark:bg-slate-950">
              <tr>
                <th className="px-4 py-3 font-medium">Luật</th>
                <th className="px-4 py-3 font-medium">Điều kiện</th>
                <th className="whitespace-nowrap px-4 py-3 font-medium">Im lặng sau khi báo</th>
                <th className="px-4 py-3 font-medium">Telegram</th>
                <th className="whitespace-nowrap px-4 py-3 font-medium">Lần báo gần nhất</th>
                <th className="px-4 py-3 font-medium">Trạng thái</th>
                {isAdmin && <th className="px-4 py-3" />}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-200 dark:divide-slate-800">
              {rules.data.map((r) => (
                <tr key={r.id} className={cn(!r.enabled && "text-slate-400")}>
                  <td className="px-4 py-3 font-medium">{r.name}</td>
                  <td className="px-4 py-3">{describeRule(r)}</td>
                  <td className="whitespace-nowrap px-4 py-3">{r.cooldownMinutes} phút</td>
                  <td className="whitespace-nowrap px-4 py-3 font-mono text-xs">{r.telegramChatId ?? <span className="font-sans text-slate-400">Không gửi</span>}</td>
                  <td className="whitespace-nowrap px-4 py-3">{r.lastFiredAt ? formatRelative(r.lastFiredAt) : "Chưa báo lần nào"}</td>
                  <td className="px-4 py-3">
                    {isAdmin ? (
                      <button
                        onClick={() => toggle.mutate(r)}
                        className={cn("relative h-5 w-9 rounded-full transition-colors", r.enabled ? "bg-green-500" : "bg-slate-300 dark:bg-slate-700")}
                        aria-label={r.enabled ? "Tắt luật" : "Bật luật"}
                        title={r.enabled ? "Đang bật, bấm để tắt" : "Đang tắt, bấm để bật"}
                      >
                        <span className={cn("absolute top-0.5 size-4 rounded-full bg-white transition-all", r.enabled ? "left-4.5" : "left-0.5")} />
                      </button>
                    ) : (
                      <Badge className={r.enabled ? "bg-green-100 text-green-800" : "bg-slate-100 text-slate-600"}>{r.enabled ? "Bật" : "Tắt"}</Badge>
                    )}
                  </td>
                  {isAdmin && (
                    <td className="whitespace-nowrap px-4 py-3 text-right">
                      <Button variant="ghost" size="sm" onClick={() => setEditing(r)} aria-label="Sửa">
                        <Pencil className="size-4" />
                      </Button>
                      <Button variant="ghost" size="sm" className="text-red-600" onClick={() => setDeleting(r)} aria-label="Xóa">
                        <Trash2 className="size-4" />
                      </Button>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {(creating || editing) && (
        <RuleDialog
          rule={editing}
          onClose={() => {
            setEditing(null);
            onCreatingChange(false);
          }}
        />
      )}
      {deleting && (
        <Dialog
          open
          onClose={() => setDeleting(null)}
          title="Xóa luật cảnh báo?"
          footer={
            <>
              <Button variant="secondary" onClick={() => setDeleting(null)}>
                Hủy
              </Button>
              <Button variant="danger" onClick={() => remove.mutate(deleting)} disabled={remove.isPending}>
                Xóa luật
              </Button>
            </>
          }
        >
          <p className="text-sm">
            Luật <strong>{deleting.name}</strong> sẽ ngừng theo dõi log. Các cảnh báo cũ của luật này vẫn còn trong lịch sử. Muốn tạm ngưng thì tắt luật thay vì xóa.
          </p>
        </Dialog>
      )}
    </div>
  );
}

function TelegramBanner() {
  const status = useQuery({ queryKey: ["telegram-status"], queryFn: () => api<TelegramStatus>("/alerting/telegram"), staleTime: 60_000 });
  if (!status.data) return null;
  const s = status.data;
  if (s.configured && s.botUsername)
    return (
      <div className="flex items-center gap-2 rounded-md border border-green-200 bg-green-50 px-4 py-2.5 text-sm text-green-900 dark:border-green-900 dark:bg-green-950 dark:text-green-200">
        <Bot className="size-4" /> Bot Telegram <strong>@{s.botUsername}</strong> đã kết nối. Nhắn /start cho bot (hoặc thêm bot vào nhóm) rồi chọn chat khi tạo luật.
      </div>
    );
  return (
    <div className="rounded-md border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900 dark:border-amber-800 dark:bg-amber-950 dark:text-amber-200">
      <p className="flex items-center gap-2 font-medium">
        <Bot className="size-4" /> {s.configured ? `Bot Telegram chưa dùng được: ${s.error}` : "Chưa cấu hình bot Telegram"}
      </p>
      <p className="mt-1">
        Cảnh báo vẫn được ghi ở tab Lịch sử. Để nhận qua Telegram: nhắn <strong>@BotFather</strong> lệnh /newbot để lấy token, điền vào{" "}
        <code className="font-mono">LOGHUB_TELEGRAM_BOT_TOKEN</code> trong <code className="font-mono">deploy/.env</code> rồi chạy lại docker compose.
      </p>
    </div>
  );
}

function RuleDialog({ rule, onClose }: { rule: AlertRule | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [form, setForm] = useState<AlertRuleInput>(() => (rule ? { ...rule } : EMPTY));
  const [chats, setChats] = useState<TelegramChat[] | null>(null);
  const apps = useQuery({ queryKey: ["apps"], queryFn: () => api<App[]>("/apps") });

  const save = useMutation({
    mutationFn: () =>
      rule ? api<AlertRule>(`/alert-rules/${rule.id}`, { method: "PUT", json: form }) : api<AlertRule>("/alert-rules", { method: "POST", json: form }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["alert-rules"] });
      onClose();
    },
  });
  const test = useMutation({
    mutationFn: () => api<{ ok: boolean; error: string | null }>("/alert-rules/test", { method: "POST", json: { chatId: form.telegramChatId, ruleName: form.name || "Thử" } }),
  });
  const findChats = useMutation({
    mutationFn: () => api<TelegramChat[]>("/alerting/telegram/chats"),
    onSuccess: setChats,
  });
  const errors = save.error instanceof ApiError ? save.error.errors : undefined;
  const set = (patch: Partial<AlertRuleInput>) => setForm((f) => ({ ...f, ...patch }));
  const num = (v: string) => (v === "" ? 0 : Number(v));

  return (
    <Dialog
      open
      onClose={onClose}
      title={rule ? "Sửa luật cảnh báo" : "Thêm luật cảnh báo"}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Hủy
          </Button>
          <Button onClick={() => save.mutate()} disabled={save.isPending}>
            {save.isPending ? "Đang lưu…" : "Lưu luật"}
          </Button>
        </>
      }
    >
      {save.error && !errors && <ErrorBox>{save.error.message}</ErrorBox>}
      <Field label="Tên luật" hint="Hiện ở đầu tin nhắn Telegram, vd: Lỗi ở cửa hàng." error={errors?.name?.[0]}>
        <Input value={form.name} onChange={(e) => set({ name: e.target.value })} autoFocus />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Ứng dụng" error={errors?.app?.[0]}>
          <Select value={form.app ?? ""} onChange={(e) => set({ app: e.target.value || null })}>
            <option value="">Mọi ứng dụng</option>
            {apps.data?.map((a) => (
              <option key={a.id} value={a.slug}>
                {a.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Môi trường" error={errors?.env?.[0]}>
          <Select value={form.env ?? ""} onChange={(e) => set({ env: e.target.value || null })}>
            <option value="">Mọi môi trường</option>
            <option value="production">production</option>
            <option value="staging">staging</option>
            <option value="development">development</option>
          </Select>
        </Field>
        <Field label="Mức độ từ" error={errors?.minLevel?.[0]}>
          <Select value={form.minLevel} onChange={(e) => set({ minLevel: Number(e.target.value) })}>
            {LEVELS.map((l, i) => (
              <option key={l} value={i}>
                {l} trở lên
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Nội dung chứa (tùy chọn)" error={errors?.contains?.[0]}>
          <Input value={form.contains ?? ""} onChange={(e) => set({ contains: e.target.value || null })} placeholder="vd: SQL" />
        </Field>
        <Field label="Số log tối thiểu" hint="1 = báo ngay khi có một log." error={errors?.threshold?.[0]}>
          <Input type="number" min={1} value={form.threshold} onChange={(e) => set({ threshold: num(e.target.value) })} />
        </Field>
        <Field label="Trong bao nhiêu phút" error={errors?.windowMinutes?.[0]}>
          <Input type="number" min={1} value={form.windowMinutes} onChange={(e) => set({ windowMinutes: num(e.target.value) })} />
        </Field>
        <Field label="Im lặng sau khi báo (phút)" hint="Tránh nhắn liên tục khi lỗi kéo dài." error={errors?.cooldownMinutes?.[0]}>
          <Input type="number" min={0} value={form.cooldownMinutes} onChange={(e) => set({ cooldownMinutes: num(e.target.value) })} />
        </Field>
        <Field label="Trạng thái">
          <Select value={form.enabled ? "1" : "0"} onChange={(e) => set({ enabled: e.target.value === "1" })}>
            <option value="1">Bật</option>
            <option value="0">Tắt</option>
          </Select>
        </Field>
      </div>
      <Field label="Chat Telegram nhận cảnh báo (tùy chọn)" hint="Để trống thì chỉ ghi lịch sử trên dashboard." error={errors?.telegramChatId?.[0]}>
        <div className="flex gap-2">
          <Input value={form.telegramChatId ?? ""} onChange={(e) => set({ telegramChatId: e.target.value || null })} placeholder="vd: 123456789" className="font-mono" />
          <Button variant="secondary" onClick={() => findChats.mutate()} disabled={findChats.isPending} title="Tìm các chat vừa nhắn cho bot">
            <Search className="size-4" /> Tìm
          </Button>
          <Button variant="secondary" onClick={() => test.mutate()} disabled={test.isPending || !form.telegramChatId} title="Gửi tin thử">
            <Send className="size-4" /> Thử
          </Button>
        </div>
      </Field>
      {chats && (
        <div className="rounded-md border border-slate-200 p-2 text-sm dark:border-slate-700">
          {chats.length === 0 ? (
            <p className="px-2 py-1 text-slate-500">Chưa thấy chat nào. Mở Telegram, nhắn /start cho bot (hoặc thêm bot vào nhóm và nhắn một câu), rồi bấm Tìm lại.</p>
          ) : (
            chats.map((c) => (
              <button
                key={c.id}
                onClick={() => {
                  set({ telegramChatId: c.id });
                  setChats(null);
                }}
                className="flex w-full justify-between rounded px-2 py-1.5 text-left hover:bg-slate-100 dark:hover:bg-slate-800"
              >
                <span>{c.title}</span>
                <span className="font-mono text-xs text-slate-500">
                  {c.id} · {c.type === "private" ? "cá nhân" : c.type === "channel" ? "kênh" : "nhóm"}
                </span>
              </button>
            ))
          )}
        </div>
      )}
      {findChats.error && <ErrorBox>{findChats.error.message}</ErrorBox>}
      {test.data && (
        <p className={cn("text-sm", test.data.ok ? "text-green-700" : "text-red-700")}>
          {test.data.ok ? "Đã gửi tin thử, kiểm tra Telegram nhé." : `Gửi thử lỗi: ${test.data.error}`}
        </p>
      )}
      {test.error && <ErrorBox>{test.error.message}</ErrorBox>}
      <p className="rounded-md bg-slate-50 px-3 py-2 text-sm text-slate-600 dark:bg-slate-950 dark:text-slate-400">{describeRule(form)}.</p>
    </Dialog>
  );
}
