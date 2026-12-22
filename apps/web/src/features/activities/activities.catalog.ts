import type { StaticImageData } from "next/image";
import type { IconName } from "@/components/ui/ui.icon";
import findTheImpostorArt from "./art/find-the-impostor.jpg";
import triviaBattleArt from "./art/trivia-battle.jpg";
import wouldYouRatherArt from "./art/would-you-rather.jpg";

export type ActivityId = "trivia" | "would-you-rather" | "impostor";

export type Activity = {
  id: ActivityId;
  title: string;
  description: string;
  icon: IconName;
  /** Each game keeps its own accent: muted blue, terracotta, warm sand. Green is reserved for status. */
  accent: "blue" | "terracotta" | "sand";
  art: StaticImageData;
};

/** The three MVP activities. This is the product catalogue, not live activity data. */
export const activities: readonly Activity[] = [
  {
    id: "trivia",
    title: "Trivia Battle",
    description: "Timed questions, live scores, one winner.",
    icon: "bolt",
    accent: "blue",
    art: triviaBattleArt,
  },
  {
    id: "would-you-rather",
    title: "Would You Rather",
    description: "Pick a side, then see how the room split.",
    icon: "split",
    accent: "terracotta",
    art: wouldYouRatherArt,
  },
  {
    id: "impostor",
    title: "Find the Impostor",
    description: "One player has the wrong word. Spot them.",
    icon: "eye",
    accent: "sand",
    art: findTheImpostorArt,
  },
];
