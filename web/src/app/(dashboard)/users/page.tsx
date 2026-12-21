import type { Metadata } from "next";
import { UserList } from "./user-list";

export const metadata: Metadata = { title: "Người dùng" };

export default function UsersPage() {
  return <UserList />;
}
