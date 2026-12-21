import type { Metadata } from "next";
import { Suspense } from "react";
import { Spinner } from "@/components/ui/states";
import { LogExplorer } from "./log-explorer";

export const metadata: Metadata = { title: "Tìm kiếm log" };

export default function LogsPage() {
  return (
    <Suspense fallback={<Spinner />}>
      <LogExplorer />
    </Suspense>
  );
}
