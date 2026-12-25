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
  /** How many people a game needs, as the matchmaker uses it. */
  players: { min: number; max: number };
  /** Rounds in one game, as the server plays it. */
  rounds: number;
  /** How the game plays, three short steps. */
  rules: readonly [MessageKey, MessageKey, MessageKey];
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
    players: { min: 2, max: 8 },
    rounds: 5,
    rules: ["activities.trivia.rule1", "activities.trivia.rule2", "activities.trivia.rule3"],
  },
  {
    id: "would-you-rather",
    title: "activities.wouldYouRather.title",
    description: "activities.wouldYouRather.description",
    icon: "split",
    accent: "terracotta",
    art: wouldYouRatherArt,
    players: { min: 2, max: 8 },
    rounds: 5,
    rules: ["activities.wouldYouRather.rule1", "activities.wouldYouRather.rule2", "activities.wouldYouRather.rule3"],
  },
  {
    id: "impostor",
    title: "activities.impostor.title",
    description: "activities.impostor.description",
    icon: "eye",
    accent: "sand",
    art: findTheImpostorArt,
    players: { min: 4, max: 8 },
    rounds: 3,
    rules: ["activities.impostor.rule1", "activities.impostor.rule2", "activities.impostor.rule3"],
  },
];

export function activityById(id: ActivityId): Activity {
  return activities.find((activity) => activity.id === id) ?? (activities[0] as Activity);
}
