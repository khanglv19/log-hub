"use client";

import { useMemo, useState } from "react";
import type { StatsOverview } from "@/lib/api";

/** Gộp 6 mức độ thành 4 nhóm để biểu đồ dễ đọc. Màu theo trạng thái, luôn đi kèm nhãn ở chú thích. */
export const LEVEL_GROUPS = [
  { key: "debug", label: "Verbose/Debug", levels: [0, 1], color: "#a3a3a3" },
  { key: "info", label: "Information", levels: [2], color: "#3b82f6" },
  { key: "warning", label: "Warning", levels: [3], color: "#fbb315" },
  { key: "error", label: "Error/Fatal", levels: [4, 5], color: "#dc3c3d" },
] as const;

const W = 960;
const H = 240;
const PAD = { top: 12, right: 8, bottom: 26, left: 44 };

function niceMax(v: number) {
  if (v <= 4) return 4;
  const pow = 10 ** Math.floor(Math.log10(v));
  const n = v / pow;
  const step = n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10;
  return step * pow;
}

function timeLabel(iso: string, bucketMinutes: number) {
  const d = new Date(iso);
  if (bucketMinutes >= 360) return d.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit" });
  return d.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" });
}

/** Biểu đồ cột chồng: số log theo thời gian, mỗi màu một nhóm mức độ. Rê chuột để xem số liệu từng cột. */
export function LevelChart({ data }: { data: StatsOverview }) {
  const [hover, setHover] = useState<number | null>(null);

  const rows = useMemo(
    () =>
      data.series.map((b) => ({
        time: b.time,
        groups: LEVEL_GROUPS.map((g) => g.levels.reduce<number>((s, l) => s + (b.counts[l] ?? 0), 0)),
      })),
    [data.series],
  );
  const max = niceMax(Math.max(0, ...rows.map((r) => r.groups.reduce<number>((a, b) => a + b, 0))));

  const plotW = W - PAD.left - PAD.right;
  const plotH = H - PAD.top - PAD.bottom;
  const slot = plotW / Math.max(rows.length, 1);
  const barW = Math.max(1, Math.min(18, slot - 2));
  const y = (v: number) => PAD.top + plotH - (v / max) * plotH;
  const ticks = [0, max / 2, max];
  const labelEvery = Math.max(1, Math.ceil(rows.length / 8));
  const hovered = hover !== null ? rows[hover] : null;

  return (
    <div className="relative">
      <div className="mb-3 flex flex-wrap gap-4 text-xs text-slate-600 dark:text-slate-400">
        {LEVEL_GROUPS.map((g) => (
          <span key={g.key} className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-sm" style={{ background: g.color }} />
            {g.label}
          </span>
        ))}
      </div>
      <svg viewBox={`0 0 ${W} ${H}`} className="h-auto w-full" role="img" aria-label="Số log theo thời gian và mức độ" onMouseLeave={() => setHover(null)}>
        {ticks.map((t) => (
          <g key={t}>
            <line x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} className="stroke-slate-200 dark:stroke-slate-800" strokeWidth={1} />
            <text x={PAD.left - 6} y={y(t)} dy="0.32em" textAnchor="end" className="fill-slate-500 text-[11px]">
              {t.toLocaleString("vi-VN")}
            </text>
          </g>
        ))}
        {rows.map((r, i) => {
          const x = PAD.left + i * slot + (slot - barW) / 2;
          let acc = 0;
          return (
            <g key={r.time}>
              {r.groups.map((v, gi) => {
                if (v === 0) return null;
                const y0 = y(acc);
                acc += v;
                const y1 = y(acc);
                // Chừa 1px giữa các đoạn chồng để phân biệt màu.
                const h = Math.max(1, y0 - y1 - (acc > v ? 1 : 0));
                return <rect key={gi} x={x} y={y1} width={barW} height={h} rx={barW > 6 ? 2 : 0} fill={LEVEL_GROUPS[gi].color} opacity={hover === null || hover === i ? 1 : 0.45} />;
              })}
              {i % labelEvery === 0 && (
                <text x={x + barW / 2} y={H - 8} textAnchor="middle" className="fill-slate-500 text-[11px]">
                  {timeLabel(r.time, data.bucketMinutes)}
                </text>
              )}
              {/* Vùng rê chuột rộng hơn cột cho dễ trỏ. */}
              <rect x={PAD.left + i * slot} y={PAD.top} width={slot} height={plotH} fill="transparent" onMouseEnter={() => setHover(i)} />
            </g>
          );
        })}
      </svg>
      {hovered && hover !== null && (
        <div
          className="pointer-events-none absolute top-8 z-10 w-48 rounded-md border border-slate-200 bg-white p-3 text-xs shadow-lg dark:border-slate-700 dark:bg-slate-900"
          style={{ left: `min(calc(${((PAD.left + (hover + 0.5) * slot) / W) * 100}% + 12px), calc(100% - 12rem))` }}
        >
          <div className="mb-1.5 font-medium text-slate-900 dark:text-white">
            {new Date(hovered.time).toLocaleString("vi-VN", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" })}
          </div>
          {LEVEL_GROUPS.map((g, gi) => (
            <div key={g.key} className="flex items-center justify-between gap-2 text-slate-600 dark:text-slate-300">
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-sm" style={{ background: g.color }} />
                {g.label}
              </span>
              <span className="font-mono">{hovered.groups[gi].toLocaleString("vi-VN")}</span>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
