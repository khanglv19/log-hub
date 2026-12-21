"use client";

import { useQuery } from "@tanstack/react-query";
import { ApiError, type User } from "@/lib/api";

export function useMe() {
  return useQuery({
    queryKey: ["me"],
    queryFn: async () => {
      const res = await fetch("/api/auth/me");
      if (!res.ok) throw new ApiError(401, "Chưa đăng nhập.");
      return (await res.json()) as User;
    },
    staleTime: 5 * 60_000,
  });
}

export function useIsAdmin() {
  return useMe().data?.role === "Admin";
}
