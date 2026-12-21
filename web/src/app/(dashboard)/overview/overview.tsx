"use client";

import { useQuery } from "@tanstack/react-query";
import { RefreshCw } from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { PageHeader } from "@/components/app-shell";
import { LevelChart } from "@/components/level-chart";
import { LevelBadge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Select } from "@/components/ui/field";
import { Empty, ErrorBox, Spinner } from "@/components/ui/states";
import { api, type App, type StatsOverview } from "@/lib/api";
import { cn, formatRelative } from "@/lib/utils";

const RANGES: Record<string, { label: string; hours: number; logsRange: string }> = {
  "1h": { label: "1 giờ qua", hours: 1, logsRange: "1h" },
  "6h": { label: "6 giờ qua", hours: 6, logsRange: "24h" },
  "24h": { label: "24 giờ qua", hours: 24, logsRange: "24h" },
  "7d": { label: "7 ngày qua", hours: 24 * 7, logsRange: "7d" },
  "30d": { label: "30 ngày qua", hours: 24 * 30, logsRange: "30d" },
};

export function Overview() {
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();
  const app = params.get("app") ?? "";
  const env = params.get("env") ?? "";
  const range = RANGES[params.get("range") ?? ""] ? params.get("range")! : "24h";
  const [anchor, setAnchor] = useState(() => Date.now());

  function setFilter(key: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    setAnchor(Date.now());
    router.replace(`${pathname}?${next}`, { scroll: false });
  }

  const apps = useQuery({ queryKey: ["apps"], queryFn: () => api<App[]>("/apps") });
  const stats = useQuery({
    queryKey: ["stats", app, env, range, anchor],
    queryFn: ({ signal }) => {
      const qs = new URLSearchParams();
      if (app) qs.set("app", app);
      if (env) qs.set("env", env);
      qs.set("from", new Date(anchor - RANGES[range].hours * 3600_000).toISOString());
      qs.set("to", new Date(anchor).toISOString());
      return api<StatsOverview>(`/stats/overview?${qs}`, { signal });
    },
    placeholderData: (prev) => prev,
  });

  // Tự làm mới mỗi phút, giữ nguyên bộ lọc.
  useEffect(() => {
    const timer = setInterval(() => setAnchor(Date.now()), 60_000);
    return () => clearInterval(timer);
  }, []);

  const d = stats.data;
  const total = d ? d.totals.reduce((a, b) => a + b, 0) : 0;
  const warnings = d?.totals[3] ?? 0;
  const errors = d ? d.totals[4] + d.totals[5] : 0;
  const logsLink = (extra: Record<string, string>) => {
    const qs = new URLSearchParams({ range: RANGES[range].logsRange, ...extra });
    if (app && !extra.app) qs.set("app", app);
    if (env) qs.set("env", env);
    return `/logs?${qs}`;
  };

  return (
    <div>
      <PageHeader
        title="Tổng quan"
        description="Số log theo thời gian và mức độ, ứng dụng nào đang lỗi nhiều, lỗi nào lặp lại nhiều nhất."
        actions={
          <Button variant="secondary" size="sm" onClick={() => setAnchor(Date.now())}>
            <RefreshCw className={cn("size-4", stats.isFetching && "animate-spin")} /> Làm mới
          </Button>
        }
      />
      <div className="flex flex-wrap gap-3 border-b border-slate-200 bg-white px-8 py-4 dark:border-slate-800 dark:bg-slate-900">
        <Select className="w-48" value={app} onChange={(e) => setFilter("app", e.target.value)} aria-label="Ứng dụng">
          <option value="">Mọi ứng dụng</option>
          {apps.data?.map((a) => (
            <option key={a.id} value={a.slug}>
              {a.name}
            </option>
          ))}
        </Select>
        <Select className="w-48" value={env} onChange={(e) => setFilter("env", e.target.value)} aria-label="Môi trường">
          <option value="">Mọi môi trường</option>
          <option value="production">production</option>
          <option value="staging">staging</option>
          <option value="development">development</option>
        </Select>
        <Select className="w-48" value={range} onChange={(e) => setFilter("range", e.target.value === "24h" ? "" : e.target.value)} aria-label="Thời gian">
          {Object.entries(RANGES).map(([k, r]) => (
            <option key={k} value={k}>
              {r.label}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-6 p-8">
        {stats.isError && <ErrorBox>{stats.error.message}</ErrorBox>}
        {!d ? (
          stats.isPending && <Spinner />
        ) : (
          <>
            <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
              <Tile label="Tổng số log" value={total} />
              <Tile label="Warning" value={warnings} href={logsLink({ minLevel: "Warning" })} accent="amber" />
              <Tile label="Error và Fatal" value={errors} href={logsLink({ minLevel: "Error" })} accent="red" />
              <Tile label="Ứng dụng có log" value={d.apps.length} />
            </div>

            <Section title="Số log theo thời gian" note={`Mỗi cột ${bucketLabel(d.bucketMinutes)}`}>
              {total === 0 ? <Empty title="Chưa có log nào trong khoảng thời gian này" /> : <LevelChart data={d} />}
            </Section>

            <div className="grid gap-6 xl:grid-cols-[2fr_3fr]">
              <Section title="Theo ứng dụng">
                {d.apps.length === 0 ? (
                  <Empty title="Chưa có ứng dụng nào gửi log" />
                ) : (
                  <table className="w-full text-sm">
                    <thead className="text-left text-xs uppercase tracking-wide text-slate-500">
                      <tr>
                        <th className="py-2 font-medium">Ứng dụng</th>
                        <th className="py-2 text-right font-medium">Tổng</th>
                        <th className="py-2 text-right font-medium">Warning</th>
                        <th className="py-2 text-right font-medium">Error+</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                      {d.apps.map((a) => (
                        <tr key={a.app}>
                          <td className="py-2">
                            <Link href={logsLink({ app: a.app })} className="font-medium text-blue-700 hover:underline dark:text-blue-400">
                              {a.app}
                            </Link>
                          </td>
                          <td className="py-2 text-right font-mono">{a.total.toLocaleString("vi-VN")}</td>
                          <td className="py-2 text-right font-mono">{a.warnings.toLocaleString("vi-VN")}</td>
                          <td className={cn("py-2 text-right font-mono", a.errors > 0 && "font-semibold text-red-700 dark:text-red-400")}>
                            {a.errors.toLocaleString("vi-VN")}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </Section>

              <Section title="Lỗi lặp lại nhiều nhất" note="Gom theo mẫu log (template)">
                {d.topErrors.length === 0 ? (
                  <Empty title="Không có lỗi nào">Không có log Error hay Fatal trong khoảng thời gian này.</Empty>
                ) : (
                  <ul className="divide-y divide-slate-100 dark:divide-slate-800">
                    {d.topErrors.map((e) => (
                      <li key={e.templateHash}>
                        <Link href={logsLink({ tpl: e.templateHash, app: e.app })} className="flex items-start gap-3 py-2.5 hover:bg-slate-50 dark:hover:bg-slate-800/50">
                          <LevelBadge level={e.level} />
                          <div className="min-w-0 flex-1">
                            <p className="truncate font-mono text-[13px] text-slate-900 dark:text-slate-100" title={e.message}>
                              {e.message}
                            </p>
                            <p className="text-xs text-slate-500">
                              {e.app} · lần cuối {formatRelative(e.lastSeen)}
                            </p>
                          </div>
                          <span className="rounded bg-red-50 px-2 py-0.5 font-mono text-xs font-semibold text-red-700 dark:bg-red-950 dark:text-red-300">
                            {e.count.toLocaleString("vi-VN")}×
                          </span>
                        </Link>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>
            </div>
          </>
        )}
      </div>
    </div>
  );
}

function bucketLabel(minutes: number) {
  if (minutes < 60) return `${minutes} phút`;
  if (minutes < 1440) return `${minutes / 60} giờ`;
  return `${minutes / 1440} ngày`;
}

function Tile({ label, value, href, accent }: { label: string; value: number; href?: string; accent?: "amber" | "red" }) {
  const body = (
    <>
      <p className="text-sm text-slate-500">{label}</p>
      <p
        className={cn(
          "mt-1 text-3xl font-semibold tabular-nums text-slate-900 dark:text-white",
          accent === "red" && value > 0 && "text-red-700 dark:text-red-400",
          accent === "amber" && value > 0 && "text-amber-700 dark:text-amber-400",
        )}
      >
        {value.toLocaleString("vi-VN")}
      </p>
    </>
  );
  const cls = "block rounded-xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900";
  return href ? (
    <Link href={href} className={cn(cls, "hover:border-blue-300 dark:hover:border-blue-800")}>
      {body}
    </Link>
  ) : (
    <div className={cls}>{body}</div>
  );
}

function Section({ title, note, children }: { title: string; note?: string; children: ReactNode }) {
  return (
    <section className="rounded-xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
      <div className="mb-4 flex items-baseline justify-between gap-2">
        <h2 className="font-semibold text-slate-900 dark:text-white">{title}</h2>
        {note && <span className="text-xs text-slate-500">{note}</span>}
      </div>
      {children}
    </section>
  );
}
