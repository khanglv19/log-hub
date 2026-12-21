"use client";

import { useQuery } from "@tanstack/react-query";
import { Copy, Layers, Link2, X } from "lucide-react";
import type { ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { LevelBadge } from "@/components/ui/badge";
import { ErrorBox, Spinner } from "@/components/ui/states";
import { api, type LogDetail } from "@/lib/api";
import { formatDateTime } from "@/lib/utils";

export function LogDetailPanel({
  id,
  onClose,
  onFilter,
}: {
  id: string;
  onClose: () => void;
  onFilter: (patch: { traceId?: string; tpl?: string; app?: string }) => void;
}) {
  const { data: log, isPending, error } = useQuery({
    queryKey: ["log", id],
    queryFn: () => api<LogDetail>(`/logs/${id}`),
  });

  return (
    <aside className="flex w-[34rem] shrink-0 flex-col border-l border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
      <div className="flex items-center justify-between border-b border-slate-200 px-5 py-3 dark:border-slate-800">
        <h2 className="font-semibold">Chi tiết log</h2>
        <button onClick={onClose} className="rounded p-1 text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800" aria-label="Đóng">
          <X className="size-4" />
        </button>
      </div>

      <div className="flex-1 space-y-5 overflow-auto px-5 py-4 text-sm">
        {isPending ? (
          <Spinner />
        ) : error ? (
          <ErrorBox>{error.message}</ErrorBox>
        ) : (
          <>
            <div className="flex items-start gap-3">
              <LevelBadge level={log.level} />
              <p className="flex-1 whitespace-pre-wrap break-words font-mono text-[13px]">{log.message}</p>
            </div>

            <div className="flex flex-wrap gap-2">
              {log.traceId && (
                <Button variant="secondary" size="sm" onClick={() => onFilter({ traceId: log.traceId! })}>
                  <Link2 className="size-4" /> Xem cùng traceId
                </Button>
              )}
              <Button variant="secondary" size="sm" onClick={() => onFilter({ tpl: log.templateHash, app: log.app })}>
                <Layers className="size-4" /> Các lần xảy ra cùng mẫu
              </Button>
              <Button variant="ghost" size="sm" onClick={() => navigator.clipboard.writeText(JSON.stringify(log, null, 2))}>
                <Copy className="size-4" /> Sao chép JSON
              </Button>
            </div>

            <dl className="grid grid-cols-[8rem_1fr] gap-x-3 gap-y-1.5">
              <Row label="Thời gian">{formatDateTime(log.timestamp)}</Row>
              <Row label="LogHub nhận">{formatDateTime(log.receivedAt)}</Row>
              <Row label="Ứng dụng">
                {log.app} / {log.env}
              </Row>
              <Row label="Mức độ">{log.levelName}</Row>
              <Row label="Nguồn">{log.sourceContext}</Row>
              <Row label="Máy">{log.host}</Row>
              <Row label="Trace / Span">{log.traceId ? `${log.traceId}${log.spanId ? " / " + log.spanId : ""}` : null}</Row>
              <Row label="Mẫu log">{log.messageTemplate}</Row>
              <Row label="Tự xóa lúc">{formatDateTime(log.expireAt)}</Row>
            </dl>

            {log.exception && (
              <Section title={`Exception${log.exception.type ? ": " + log.exception.type : ""}`}>
                <pre className="max-h-80 overflow-auto rounded-md bg-red-50 p-3 font-mono text-xs leading-relaxed text-red-900 dark:bg-red-950/50 dark:text-red-200">
                  {log.exception.raw}
                </pre>
              </Section>
            )}

            {log.propertiesJson && (
              <Section title="Properties">
                <pre className="max-h-80 overflow-auto rounded-md bg-slate-100 p-3 font-mono text-xs leading-relaxed dark:bg-slate-950">
                  {log.propertiesJson}
                </pre>
              </Section>
            )}
          </>
        )}
      </div>
    </aside>
  );
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <>
      <dt className="text-slate-500">{label}</dt>
      <dd className="break-words">{children || <span className="text-slate-400">—</span>}</dd>
    </>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="space-y-2">
      <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">{title}</h3>
      {children}
    </div>
  );
}
