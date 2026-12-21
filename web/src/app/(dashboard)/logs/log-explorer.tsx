"use client";

import { useInfiniteQuery, useQuery } from "@tanstack/react-query";
import { RefreshCw, Search, X } from "lucide-react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { PageHeader } from "@/components/app-shell";
import { Button } from "@/components/ui/button";
import { LevelBadge } from "@/components/ui/badge";
import { Input, Select } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, type App, type LogPage } from "@/lib/api";
import { cn, formatLogTime } from "@/lib/utils";
import { LogDetailPanel } from "./log-detail";

const RANGES: Record<string, { label: string; ms: number | null }> = {
  "15m": { label: "15 phút qua", ms: 15 * 60_000 },
  "1h": { label: "1 giờ qua", ms: 60 * 60_000 },
  "24h": { label: "24 giờ qua", ms: 24 * 3600_000 },
  "7d": { label: "7 ngày qua", ms: 7 * 86400_000 },
  "30d": { label: "30 ngày qua", ms: 30 * 86400_000 },
  all: { label: "Toàn bộ", ms: null },
};

const LEVEL_OPTIONS = [
  { value: "", label: "Mọi mức độ" },
  { value: "Debug", label: "Debug trở lên" },
  { value: "Information", label: "Information trở lên" },
  { value: "Warning", label: "Warning trở lên" },
  { value: "Error", label: "Error trở lên" },
  { value: "Fatal", label: "Chỉ Fatal" },
];

const FILTER_KEYS = ["app", "env", "minLevel", "range", "q", "traceId", "tpl", "source"] as const;
type FilterKey = (typeof FILTER_KEYS)[number];

export function LogExplorer() {
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();

  const filters = useMemo(() => {
    const f = Object.fromEntries(FILTER_KEYS.map((k) => [k, params.get(k) ?? ""])) as Record<FilterKey, string>;
    if (!f.range) f.range = "24h";
    return f;
  }, [params]);

  // Mốc thời gian cố định cho một lần tìm, để các trang sau không bị lệch khi log mới tiếp tục đổ về.
  const [anchor, setAnchor] = useState(() => Date.now());
  const [selected, setSelected] = useState<string | null>(null);
  const [search, setSearch] = useState(filters.q);
  const [lastQ, setLastQ] = useState(filters.q);
  if (lastQ !== filters.q) {
    // URL đổi (vd: bấm Back) thì ô tìm kiếm cập nhật theo.
    setLastQ(filters.q);
    setSearch(filters.q);
  }

  function setFilters(patch: Partial<Record<FilterKey, string>>) {
    const next = new URLSearchParams(params);
    for (const [k, v] of Object.entries(patch)) {
      if (v) next.set(k, v);
      else next.delete(k);
    }
    if (next.get("range") === "24h") next.delete("range");
    setAnchor(Date.now());
    router.replace(`${pathname}?${next.toString()}`, { scroll: false });
  }

  const apps = useQuery({ queryKey: ["apps"], queryFn: () => api<App[]>("/apps") });

  const query = useInfiniteQuery({
    queryKey: ["logs", filters, anchor],
    initialPageParam: null as string | null,
    getNextPageParam: (last: LogPage) => last.nextCursor,
    queryFn: ({ pageParam, signal }) => {
      const qs = new URLSearchParams({ limit: "100" });
      if (filters.app) qs.set("app", filters.app);
      if (filters.env) qs.set("env", filters.env);
      if (filters.minLevel) qs.set("minLevel", filters.minLevel);
      if (filters.q) qs.set("q", filters.q);
      if (filters.traceId) qs.set("traceId", filters.traceId);
      if (filters.tpl) qs.set("templateHash", filters.tpl);
      if (filters.source) qs.set("source", filters.source);
      const range = RANGES[filters.range]?.ms;
      if (range) qs.set("from", new Date(anchor - range).toISOString());
      qs.set("to", new Date(anchor + 1000).toISOString());
      if (pageParam) qs.set("cursor", pageParam);
      return api<LogPage>(`/logs?${qs}`, { signal });
    },
  });

  // Cuộn tới cuối bảng thì tự tải trang tiếp theo.
  const sentinel = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const el = sentinel.current;
    if (!el) return;
    const observer = new IntersectionObserver((entries) => {
      if (entries[0].isIntersecting && query.hasNextPage && !query.isFetchingNextPage) query.fetchNextPage();
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, [query]);

  const items = query.data?.pages.flatMap((p) => p.items) ?? [];
  const chips = [
    filters.traceId && { key: "traceId" as const, label: `traceId: ${filters.traceId}` },
    filters.tpl && { key: "tpl" as const, label: "Cùng mẫu log" },
    filters.source && { key: "source" as const, label: `Nguồn: ${filters.source}` },
  ].filter(Boolean) as { key: FilterKey; label: string }[];

  return (
    <div className="flex h-screen flex-col">
      <PageHeader
        title="Tìm kiếm log"
        description="Lọc theo ứng dụng, mức độ, thời gian hoặc nội dung. Bộ lọc nằm trên URL nên có thể gửi link cho người khác."
        actions={
          <Button variant="secondary" size="sm" onClick={() => setAnchor(Date.now())}>
            <RefreshCw className={cn("size-4", query.isFetching && "animate-spin")} /> Làm mới
          </Button>
        }
      />

      <div className="space-y-3 border-b border-slate-200 bg-white px-8 py-4 dark:border-slate-800 dark:bg-slate-900">
        <div className="grid grid-cols-2 gap-3 md:grid-cols-4 xl:grid-cols-[1fr_1fr_1fr_1fr_2fr]">
          <Select value={filters.app} onChange={(e) => setFilters({ app: e.target.value })} aria-label="Ứng dụng">
            <option value="">Mọi ứng dụng</option>
            {apps.data?.map((a) => (
              <option key={a.id} value={a.slug}>
                {a.name}
              </option>
            ))}
          </Select>
          <Select value={filters.env} onChange={(e) => setFilters({ env: e.target.value })} aria-label="Môi trường">
            <option value="">Mọi môi trường</option>
            <option value="production">production</option>
            <option value="staging">staging</option>
            <option value="development">development</option>
          </Select>
          <Select value={filters.minLevel} onChange={(e) => setFilters({ minLevel: e.target.value })} aria-label="Mức độ">
            {LEVEL_OPTIONS.map((o) => (
              <option key={o.value} value={o.value}>
                {o.label}
              </option>
            ))}
          </Select>
          <Select value={filters.range} onChange={(e) => setFilters({ range: e.target.value })} aria-label="Thời gian">
            {Object.entries(RANGES).map(([k, r]) => (
              <option key={k} value={k}>
                {r.label}
              </option>
            ))}
          </Select>
          <form
            className="relative col-span-2 md:col-span-4 xl:col-span-1"
            onSubmit={(e) => {
              e.preventDefault();
              setFilters({ q: search.trim() });
            }}
          >
            <Search className="pointer-events-none absolute left-3 top-2.5 size-4 text-slate-400" />
            <Input
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Tìm trong nội dung log, nhấn Enter…"
              className="pl-9"
            />
          </form>
        </div>
        {chips.length > 0 && (
          <div className="flex flex-wrap gap-2">
            {chips.map((c) => (
              <button
                key={c.key}
                onClick={() => setFilters({ [c.key]: "" })}
                className="inline-flex items-center gap-1 rounded-full bg-blue-50 px-3 py-1 text-xs text-blue-800 hover:bg-blue-100 dark:bg-blue-950 dark:text-blue-200"
              >
                {c.label} <X className="size-3" />
              </button>
            ))}
          </div>
        )}
      </div>

      <div className="flex min-h-0 flex-1">
        <div className="min-w-0 flex-1 overflow-auto">
          {query.isPending ? (
            <Spinner />
          ) : query.isError ? (
            <div className="p-8">
              <ErrorBox>{query.error.message}</ErrorBox>
            </div>
          ) : items.length === 0 ? (
            <Empty title="Không có log nào khớp bộ lọc">Thử mở rộng khoảng thời gian hoặc bỏ bớt điều kiện.</Empty>
          ) : (
            <table className="w-full table-fixed text-sm">
              <thead className="sticky top-0 bg-slate-100 text-left text-xs uppercase tracking-wide text-slate-500 dark:bg-slate-900">
                <tr>
                  <th className="w-40 px-4 py-2 font-medium">Thời gian</th>
                  <th className="w-16 px-2 py-2 font-medium">Mức</th>
                  <th className="w-32 px-2 py-2 font-medium">Ứng dụng</th>
                  <th className="px-2 py-2 font-medium">Nội dung</th>
                  <th className="hidden w-56 px-4 py-2 font-medium 2xl:table-cell">Nguồn</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200 bg-white font-mono text-[13px] dark:divide-slate-800 dark:bg-slate-950">
                {items.map((log) => (
                  <tr
                    key={log.id}
                    onClick={() => setSelected(log.id)}
                    className={cn(
                      "cursor-pointer hover:bg-blue-50/60 dark:hover:bg-slate-900",
                      selected === log.id && "bg-blue-50 dark:bg-slate-900",
                      log.level >= 4 && "text-red-700 dark:text-red-300",
                    )}
                  >
                    <td className="whitespace-nowrap px-4 py-1.5 text-slate-500">{formatLogTime(log.timestamp)}</td>
                    <td className="px-2 py-1.5">
                      <LevelBadge level={log.level} />
                    </td>
                    <td className="truncate px-2 py-1.5 font-sans text-slate-600 dark:text-slate-400">
                      {log.app}
                      {log.env !== "production" && <span className="ml-1 text-xs text-slate-400">/{log.env}</span>}
                    </td>
                    <td className="truncate px-2 py-1.5" title={log.message}>
                      {log.message}
                      {log.exceptionType && <span className="ml-2 text-xs text-red-600">⟶ {log.exceptionType}</span>}
                    </td>
                    <td className="hidden truncate px-4 py-1.5 text-xs text-slate-500 2xl:table-cell">{log.sourceContext}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <div ref={sentinel} className="h-12">
            {query.isFetchingNextPage && <Spinner label="Đang tải thêm…" />}
            {!query.hasNextPage && items.length > 0 && (
              <p className="py-4 text-center text-xs text-slate-400">Đã hiện hết {items.length.toLocaleString("vi-VN")} log</p>
            )}
          </div>
        </div>

        {selected && (
          <LogDetailPanel
            id={selected}
            onClose={() => setSelected(null)}
            onFilter={(patch) => {
              setSelected(null);
              setFilters({ ...patch, range: "all" });
            }}
          />
        )}
      </div>
    </div>
  );
}
