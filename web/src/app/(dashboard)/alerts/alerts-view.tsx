"use client";

import { useInfiniteQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { Check, CheckCheck, ExternalLink, Plus, Send } from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { Badge, LevelBadge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, type Alert, type AlertPage } from "@/lib/api";
import { useIsAdmin } from "@/lib/use-me";
import { cn, formatDateTime, formatRelative, LEVELS } from "@/lib/utils";
import { RuleList } from "./rule-list";

export function AlertsView() {
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();
  const tab = params.get("tab") === "rules" ? "rules" : "history";
  const isAdmin = useIsAdmin();
  const [creating, setCreating] = useState(false);

  function setTab(next: "history" | "rules") {
    router.replace(next === "rules" ? `${pathname}?tab=rules` : pathname, { scroll: false });
  }

  return (
    <div>
      <PageHeader
        title="Cảnh báo"
        description="LogHub theo dõi log mới theo từng luật. Đủ điều kiện thì ghi lại ở đây và nhắn Telegram."
        actions={
          tab === "rules" && isAdmin ? (
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" /> Thêm luật
            </Button>
          ) : undefined
        }
      />
      <div className="flex gap-1 border-b border-slate-200 bg-white px-8 dark:border-slate-800 dark:bg-slate-900">
        {(
          [
            ["history", "Lịch sử cảnh báo"],
            ["rules", "Luật cảnh báo"],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            onClick={() => setTab(key)}
            className={cn(
              "-mb-px border-b-2 px-4 py-3 text-sm font-medium",
              tab === key ? "border-blue-600 text-blue-700 dark:text-blue-400" : "border-transparent text-slate-500 hover:text-slate-800 dark:hover:text-slate-200",
            )}
          >
            {label}
          </button>
        ))}
      </div>
      <div className="p-8">{tab === "rules" ? <RuleList creating={creating} onCreatingChange={setCreating} /> : <History highlight={params.get("id")} />}</div>
    </div>
  );
}

function History({ highlight }: { highlight: string | null }) {
  const [onlyOpen, setOnlyOpen] = useState(true);
  const queryClient = useQueryClient();

  const query = useInfiniteQuery({
    queryKey: ["alerts", onlyOpen],
    initialPageParam: null as string | null,
    getNextPageParam: (last: AlertPage) => last.nextBefore,
    queryFn: ({ pageParam, signal }) => {
      const qs = new URLSearchParams({ limit: "50" });
      if (onlyOpen) qs.set("status", "open");
      if (pageParam) qs.set("before", pageParam);
      return api<AlertPage>(`/alerts?${qs}`, { signal });
    },
    refetchInterval: 15_000,
  });

  const ackAll = useMutation({
    mutationFn: () => api("/alerts/ack-all", { method: "POST" }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["alerts"] }),
  });

  const items = query.data?.pages.flatMap((p) => p.items) ?? [];
  const openCount = query.data?.pages[0]?.openCount ?? 0;

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="inline-flex rounded-md border border-slate-300 bg-white p-0.5 text-sm dark:border-slate-700 dark:bg-slate-900">
          {[
            [true, `Đang mở (${openCount})`],
            [false, "Tất cả"],
          ].map(([value, label]) => (
            <button
              key={String(value)}
              onClick={() => setOnlyOpen(value as boolean)}
              className={cn("rounded px-3 py-1", onlyOpen === value ? "bg-slate-900 text-white dark:bg-slate-100 dark:text-slate-900" : "text-slate-600 dark:text-slate-300")}
            >
              {label as string}
            </button>
          ))}
        </div>
        {openCount > 0 && (
          <Button variant="secondary" size="sm" onClick={() => ackAll.mutate()} disabled={ackAll.isPending}>
            <CheckCheck className="size-4" /> Đánh dấu tất cả đã xử lý
          </Button>
        )}
      </div>

      {query.isPending ? (
        <Spinner />
      ) : query.isError ? (
        <ErrorBox>{query.error.message}</ErrorBox>
      ) : items.length === 0 ? (
        <Empty title={onlyOpen ? "Không có cảnh báo nào đang mở" : "Chưa có cảnh báo nào"}>
          Cảnh báo xuất hiện khi log mới khớp một luật ở tab &quot;Luật cảnh báo&quot;.
        </Empty>
      ) : (
        <ul className="space-y-3">
          {items.map((a) => (
            <AlertCard key={a.id} alert={a} highlighted={a.id === highlight} />
          ))}
        </ul>
      )}
      {query.hasNextPage && (
        <div className="text-center">
          <Button variant="secondary" size="sm" onClick={() => query.fetchNextPage()} disabled={query.isFetchingNextPage}>
            Xem cũ hơn
          </Button>
        </div>
      )}
    </div>
  );
}

function AlertCard({ alert: a, highlighted }: { alert: Alert; highlighted: boolean }) {
  const queryClient = useQueryClient();
  const ack = useMutation({
    mutationFn: () => api<Alert>(`/alerts/${a.id}/ack`, { method: "POST" }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["alerts"] });
      queryClient.invalidateQueries({ queryKey: ["alert-summary"] });
    },
  });

  const logsQs = new URLSearchParams({ app: a.app, env: a.env, minLevel: LEVELS[a.minLevel], range: "24h" });
  const open = a.status === "Open";

  return (
    <li
      className={cn(
        "rounded-xl border bg-white p-4 dark:bg-slate-900",
        open ? "border-red-200 dark:border-red-900" : "border-slate-200 dark:border-slate-800",
        highlighted && "ring-2 ring-blue-500",
      )}
    >
      <div className="flex flex-wrap items-start gap-3">
        <LevelBadge level={a.sampleLevel} />
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-semibold text-slate-900 dark:text-white">{a.ruleName}</span>
            <span className="text-sm text-slate-500">
              {a.app} / {a.env}
            </span>
            {!open && <Badge className="bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300">Đã xử lý</Badge>}
          </div>
          <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
            {a.threshold <= 1
              ? "Có log khớp luật"
              : `${a.count} log mức ${LEVELS[a.minLevel]} trở lên trong ${a.windowMinutes} phút (ngưỡng ${a.threshold})`}{" "}
            · <span title={formatDateTime(a.firedAt)}>{formatRelative(a.firedAt)}</span>
          </p>
          <p className="mt-2 truncate rounded bg-slate-50 px-2 py-1 font-mono text-[13px] text-slate-800 dark:bg-slate-950 dark:text-slate-200" title={a.sampleMessage}>
            {a.sampleMessage}
          </p>
          <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-slate-500">
            <NotificationStatus alert={a} />
            {!open && a.acknowledgedBy && (
              <span>
                Xử lý bởi {a.acknowledgedBy}, {formatRelative(a.acknowledgedAt)}
              </span>
            )}
          </div>
        </div>
        <div className="flex gap-2">
          <Link
            href={`/logs?${logsQs}`}
            className="inline-flex h-8 items-center gap-1.5 rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-800 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
          >
            <ExternalLink className="size-4" /> Xem log
          </Link>
          {open && (
            <Button size="sm" onClick={() => ack.mutate()} disabled={ack.isPending}>
              <Check className="size-4" /> Đã xử lý
            </Button>
          )}
        </div>
      </div>
    </li>
  );
}

function NotificationStatus({ alert: a }: { alert: Alert }) {
  switch (a.notificationStatus) {
    case "Sent":
      return (
        <span className="inline-flex items-center gap-1 text-green-700 dark:text-green-400">
          <Send className="size-3" /> Đã nhắn Telegram
        </span>
      );
    case "Pending":
    case "Sending":
      return <span>Đang gửi Telegram…</span>;
    case "Failed":
      return (
        <span className="text-red-700 dark:text-red-400" title={a.notificationError ?? undefined}>
          Chưa nhắn được Telegram ({a.notificationAttempts} lần): {a.notificationError}
        </span>
      );
    default:
      return <span title={a.notificationError ?? undefined}>Chỉ hiện trên dashboard: {a.notificationError}</span>;
  }
}
