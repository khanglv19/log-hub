import { cn } from "@/lib/utils";
import type { ReactNode } from "react";

export function Badge({ className, children }: { className?: string; children: ReactNode }) {
  return (
    <span className={cn("inline-flex items-center rounded px-1.5 py-0.5 text-xs font-medium", className)}>{children}</span>
  );
}

const levelStyles: Record<number, string> = {
  0: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-400",
  1: "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300",
  2: "bg-sky-100 text-sky-800 dark:bg-sky-950 dark:text-sky-300",
  3: "bg-amber-100 text-amber-800 dark:bg-amber-950 dark:text-amber-300",
  4: "bg-red-100 text-red-800 dark:bg-red-950 dark:text-red-300",
  5: "bg-red-700 text-white",
};

const levelShort = ["VRB", "DBG", "INF", "WRN", "ERR", "FTL"];

export function LevelBadge({ level }: { level: number }) {
  return <Badge className={cn("w-10 justify-center font-mono", levelStyles[level])}>{levelShort[level] ?? level}</Badge>;
}
