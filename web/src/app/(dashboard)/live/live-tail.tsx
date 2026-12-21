"use client";

import { useQuery } from "@tanstack/react-query";
import { Pause, Play, Search, Trash2 } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { LevelBadge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input, Select } from "@/components/ui/field";
import { Empty } from "@/components/ui/states";
import { api, type App, type LogItem } from "@/lib/api";
import { cn, formatLogTime } from "@/lib/utils";
import { LogDetailPanel } from "../logs/log-detail";

const MAX_ROWS = 1000;

type Status = "connecting" | "live" | "retrying";

const LEVEL_OPTIONS = [
  { value: "", label: "Mọi mức độ" },
  { value: "Information", label: "Information trở lên" },
  { value: "Warning", label: "Warning trở lên" },
  { value: "Error", label: "Error trở lên" },
];

/**
 * Live tail: mở một kết nối Server-Sent Events tới /api/backend/logs/stream (BFF chuyển tiếp tới LogHub.Api,
 * phía sau là MongoDB Change Stream). Log mới hiện ở trên cùng, giữ tối đa 1.000 dòng.
 */
export function LiveTail() {
  const router = useRouter();
  const [filters, setFilters] = useState({ app: "", env: "", minLevel: "", q: "" });
  const [search, setSearch] = useState("");
  const [rows, setRows] = useState<LogItem[]>([]);
  const [paused, setPaused] = useState(false);
  const [pending, setPending] = useState<LogItem[]>([]);
  const [status, setStatus] = useState<Status>("connecting");
  const [selected, setSelected] = useState<string | null>(null);
  const pausedRef = useRef(paused);

  useEffect(() => {
    pausedRef.current = paused;
  }, [paused]);

  const apps = useQuery({ queryKey: ["apps"], queryFn: () => api<App[]>("/apps") });

  useEffect(() => {
    const qs = new URLSearchParams();
    for (const [k, v] of Object.entries(filters)) if (v) qs.set(k, v);

    let source: EventSource | null = null;
    let retry: ReturnType<typeof setTimeout> | undefined;
    let closed = false;

    const connect = () => {
      source = new EventSource(`/api/backend/logs/stream?${qs}`);
      source.addEventListener("ready", () => setStatus("live"));
      source.addEventListener("logs", (e) => {
        const items = (JSON.parse((e as MessageEvent).data) as LogItem[]).reverse();
        if (pausedRef.current) setPending((p) => [...items, ...p].slice(0, MAX_ROWS));
        else setRows((r) => [...items, ...r].slice(0, MAX_ROWS));
      });
      source.onerror = async () => {
        setStatus("retrying");
        if (source?.readyState !== EventSource.CLOSED || closed) return;
        // Server trả lỗi (vd: hết phiên): kiểm tra đăng nhập rồi tự kết nối lại sau 3 giây.
        const me = await fetch("/api/auth/me").catch(() => null);
        if (me?.status === 401) {
          router.replace("/login?next=/live");
          return;
        }
        if (!closed) retry = setTimeout(connect, 3000);
      };
    };

    connect();
    return () => {
      closed = true;
      clearTimeout(retry);
      source?.close();
    };
  }, [filters, router]);

  function resume() {
    setRows((r) => [...pending, ...r].slice(0, MAX_ROWS));
    setPending([]);
    setPaused(false);
  }

  function changeFilter(patch: Partial<typeof filters>) {
    setStatus("connecting");
    setFilters((f) => ({ ...f, ...patch }));
  }

  return (
    <div className="flex h-screen flex-col">
      <PageHeader
        title="Live tail"
        description="Log mới hiện ra ngay khi ứng dụng gửi tới, không cần làm mới trang."
        actions={
          <>
            <StatusDot status={status} />
            {paused ? (
              <Button size="sm" onClick={resume}>
                <Play className="size-4" /> Tiếp tục{pending.length > 0 && ` (${pending.length} log mới)`}
              </Button>
            ) : (
              <Button variant="secondary" size="sm" onClick={() => setPaused(true)}>
                <Pause className="size-4" /> Tạm dừng
              </Button>
            )}
            <Button
              variant="secondary"
              size="sm"
              onClick={() => {
                setRows([]);
                setPending([]);
              }}
            >
              <Trash2 className="size-4" /> Xóa màn hình
            </Button>
          </>
        }
      />

      <div className="grid grid-cols-2 gap-3 border-b border-slate-200 bg-white px-8 py-4 md:grid-cols-4 xl:grid-cols-[1fr_1fr_1fr_2fr] dark:border-slate-800 dark:bg-slate-900">
        <Select value={filters.app} onChange={(e) => changeFilter({ app: e.target.value })} aria-label="Ứng dụng">
          <option value="">Mọi ứng dụng</option>
          {apps.data?.map((a) => (
            <option key={a.id} value={a.slug}>
              {a.name}
            </option>
          ))}
        </Select>
        <Select value={filters.env} onChange={(e) => changeFilter({ env: e.target.value })} aria-label="Môi trường">
          <option value="">Mọi môi trường</option>
          <option value="production">production</option>
          <option value="staging">staging</option>
          <option value="development">development</option>
        </Select>
        <Select value={filters.minLevel} onChange={(e) => changeFilter({ minLevel: e.target.value })} aria-label="Mức độ">
          {LEVEL_OPTIONS.map((o) => (
            <option key={o.value} value={o.value}>
              {o.label}
            </option>
          ))}
        </Select>
        <form
          className="relative col-span-2 md:col-span-1"
          onSubmit={(e) => {
            e.preventDefault();
            changeFilter({ q: search.trim() });
          }}
        >
          <Search className="pointer-events-none absolute left-3 top-2.5 size-4 text-slate-400" />
          <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Chỉ hiện log chứa chữ…, nhấn Enter" className="pl-9" />
        </form>
      </div>

      <div className="flex min-h-0 flex-1">
        <div className="min-w-0 flex-1 overflow-auto bg-white dark:bg-slate-950">
          {rows.length === 0 ? (
            <Empty title={status === "live" ? "Đang chờ log mới…" : "Đang kết nối…"}>
              Log khớp bộ lọc sẽ hiện ở đây ngay khi ứng dụng gửi tới.
            </Empty>
          ) : (
            <table className="w-full table-fixed text-sm">
              <tbody className="divide-y divide-slate-100 font-mono text-[13px] dark:divide-slate-800">
                {rows.map((log) => (
                  <tr
                    key={log.id}
                    onClick={() => setSelected(log.id)}
                    className={cn(
                      "animate-[flash_1.2s_ease-out] cursor-pointer hover:bg-blue-50/60 dark:hover:bg-slate-900",
                      selected === log.id && "bg-blue-50 dark:bg-slate-900",
                      log.level >= 4 && "text-red-700 dark:text-red-300",
                    )}
                  >
                    <td className="w-40 whitespace-nowrap px-4 py-1.5 text-slate-500">{formatLogTime(log.timestamp)}</td>
                    <td className="w-16 px-2 py-1.5">
                      <LevelBadge level={log.level} />
                    </td>
                    <td className="w-32 truncate px-2 py-1.5 font-sans text-slate-600 dark:text-slate-400">{log.app}</td>
                    <td className="truncate px-2 py-1.5" title={log.message}>
                      {log.message}
                      {log.exceptionType && <span className="ml-2 text-xs text-red-600">⟶ {log.exceptionType}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
        {selected && (
          <LogDetailPanel
            id={selected}
            onClose={() => setSelected(null)}
            onFilter={(patch) => {
              const qs = new URLSearchParams({ ...patch, range: "all" } as Record<string, string>);
              router.push(`/logs?${qs}`);
            }}
          />
        )}
      </div>
    </div>
  );
}

function StatusDot({ status }: { status: Status }) {
  const map = {
    connecting: { label: "Đang kết nối", cls: "bg-slate-400" },
    live: { label: "Đang nhận log", cls: "bg-green-500 animate-pulse" },
    retrying: { label: "Mất kết nối, đang thử lại", cls: "bg-amber-500" },
  }[status];
  return (
    <span className="mr-2 inline-flex items-center gap-2 text-sm text-slate-600 dark:text-slate-400">
      <span className={cn("size-2 rounded-full", map.cls)} />
      {map.label}
    </span>
  );
}
