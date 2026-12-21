import { clsx, type ClassValue } from "clsx";
import { twMerge } from "tailwind-merge";

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

const dateTime = new Intl.DateTimeFormat("vi-VN", {
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  second: "2-digit",
});

const time = new Intl.DateTimeFormat("vi-VN", { hour: "2-digit", minute: "2-digit", second: "2-digit" });

export function formatDateTime(iso: string | null | undefined) {
  return iso ? dateTime.format(new Date(iso)) : "—";
}

/** Giờ:phút:giây.mili cho bảng log, ngày chỉ hiện khi khác hôm nay. */
export function formatLogTime(iso: string) {
  const d = new Date(iso);
  const ms = String(d.getMilliseconds()).padStart(3, "0");
  const sameDay = d.toDateString() === new Date().toDateString();
  const t = `${time.format(d)}.${ms}`;
  return sameDay ? t : `${d.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit" })} ${t}`;
}

const rtf = new Intl.RelativeTimeFormat("vi", { numeric: "auto" });

export function formatRelative(iso: string | null | undefined) {
  if (!iso) return "Chưa có";
  const seconds = Math.round((new Date(iso).getTime() - Date.now()) / 1000);
  const abs = Math.abs(seconds);
  if (abs < 60) return rtf.format(seconds, "second");
  if (abs < 3600) return rtf.format(Math.round(seconds / 60), "minute");
  if (abs < 86400) return rtf.format(Math.round(seconds / 3600), "hour");
  return rtf.format(Math.round(seconds / 86400), "day");
}

export const LEVELS = ["Verbose", "Debug", "Information", "Warning", "Error", "Fatal"] as const;
