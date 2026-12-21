import type { Metadata } from "next";
import { AppList } from "./app-list";

export const metadata: Metadata = { title: "Ứng dụng & API key" };

export default function AppsPage() {
  return <AppList />;
}
