import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { HangoutRooms } from "@/features/lobby/lobby.hangout-rooms";

export const metadata: Metadata = { title: "Hangouts" };

export default function RoomsPage() {
  return (
    <div className="flex flex-col gap-7">
      <PageHeader title="Hangouts" description="Public rooms to drop into, and private ones for your friends." />
      <div className="md:max-w-xl">
        <HangoutRooms />
      </div>
    </div>
  );
}
