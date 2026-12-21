"use client";

import { Field, Input } from "@/components/ui/field";
import type { Retention } from "@/lib/api";

export const DEFAULT_RETENTION: Retention = { debugDays: 3, informationDays: 30, warningDays: 90 };

export function RetentionFields({ value, onChange, disabled }: { value: Retention; onChange: (r: Retention) => void; disabled?: boolean }) {
  const set = (key: keyof Retention) => (e: React.ChangeEvent<HTMLInputElement>) =>
    onChange({ ...value, [key]: Number(e.target.value) });
  return (
    <div className="grid grid-cols-3 gap-3" title="Số ngày giữ log theo mức độ (1–365)">
      <Field label="Debug">
        <Input type="number" min={1} max={365} value={value.debugDays} onChange={set("debugDays")} disabled={disabled} />
      </Field>
      <Field label="Information">
        <Input type="number" min={1} max={365} value={value.informationDays} onChange={set("informationDays")} disabled={disabled} />
      </Field>
      <Field label="Warning+">
        <Input type="number" min={1} max={365} value={value.warningDays} onChange={set("warningDays")} disabled={disabled} />
      </Field>
    </div>
  );
}
