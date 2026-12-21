import type { Metadata } from "next";
import { Suspense } from "react";
import { Spinner } from "@/components/ui/states";
import { AlertsView } from "./alerts-view";

export const metadata: Metadata = { title: "Cảnh báo" };

export default function AlertsPage() {
  return (
    <Suspense fallback={<Spinner />}>
      <AlertsView />
    </Suspense>
  );
}
