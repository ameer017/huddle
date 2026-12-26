"use client";

import type { ReactNode } from "react";
import { useLobbyHeartbeat } from "@/features/lobby/lobby.presence";
import { useGuestRoute } from "./guest.route";
import { RestoringScreen, UnreachableScreen } from "./guest.status-screens";

/**
 * Wraps every page inside the app. Only a guest who confirmed they're 18+ and finished onboarding
 * gets through; anyone else is sent to the entry screen, to "Make your guest", or told their session ended.
 */
export function GuestGate({ children }: { children: ReactNode }) {
  const route = useGuestRoute("onboarded");
  if (route.status === "unreachable") return <UnreachableScreen framed={false} onRetry={route.retry} retrying={route.retrying} />;
  if (route.status === "loading") return <RestoringScreen framed={false} />;
  return <OnboardedApp>{children}</OnboardedApp>;
}

function OnboardedApp({ children }: { children: ReactNode }) {
  useLobbyHeartbeat();
  return children;
}
