import type { Metadata } from "next";
import { AppDetail } from "./app-detail";

export const metadata: Metadata = { title: "Chi tiết ứng dụng" };

export default async function AppDetailPage({ params }: PageProps<"/apps/[id]">) {
  const { id } = await params;
  return <AppDetail id={id} />;
}
