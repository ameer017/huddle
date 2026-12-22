import type { StaticImageData } from "next/image";
import type { IconName } from "@/components/ui/ui.icon";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import findTheImpostorArt from "./art/find-the-impostor.jpg";
import triviaBattleArt from "./art/trivia-battle.jpg";
import wouldYouRatherArt from "./art/would-you-rather.jpg";

export type ActivityId = "trivia" | "would-you-rather" | "impostor";

export type Activity = {
  id: ActivityId;
  title: MessageKey;
  description: MessageKey;
  icon: IconName;
  /** Each game keeps its own accent: muted blue, terracotta, warm sand. Green is reserved for status. */
  accent: "blue" | "terracotta" | "sand";
  art: StaticImageData;
};

/** The three MVP activities. This is the product catalogue, not live activity data. */
export const activities: readonly Activity[] = [
  {
    id: "trivia",
    title: "activities.trivia.title",
    description: "activities.trivia.description",
    icon: "bolt",
    accent: "blue",
    art: triviaBattleArt,
  },
  {
    id: "would-you-rather",
    title: "activities.wouldYouRather.title",
    description: "activities.wouldYouRather.description",
    icon: "split",
    accent: "terracotta",
    art: wouldYouRatherArt,
  },
  {
    id: "impostor",
    title: "activities.impostor.title",
    description: "activities.impostor.description",
    icon: "eye",
    accent: "sand",
    art: findTheImpostorArt,
  },
];
