import type { Metadata } from "next";
import { Suspense } from "react";
import { Spinner } from "@/components/ui/states";
import { Overview } from "./overview";

export const metadata: Metadata = { title: "Tổng quan" };

export default function OverviewPage() {
  return (
    <Suspense fallback={<Spinner />}>
      <Overview />
    </Suspense>
  );
}
