import type { Metadata } from "next";
import { Suspense } from "react";
import { Spinner } from "@/components/ui/states";
import { LiveTail } from "./live-tail";

export const metadata: Metadata = { title: "Live tail" };

export default function LivePage() {
  return (
    <Suspense fallback={<Spinner />}>
      <LiveTail />
    </Suspense>
  );
}
