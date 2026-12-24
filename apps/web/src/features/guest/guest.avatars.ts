import type { MessageKey, Translate } from "@/internationalization/internationalization.translate";

const animals = ["bear", "bunny", "cat", "fox", "owl", "sprout", "bot", "ghost", "star", "moon", "cloud", "drop"] as const;
const numbered = <P extends string>(prefix: P) =>
  Array.from({ length: 12 }, (_, index) => `${prefix}-${String(index + 1).padStart(2, "0")}` as `${P}-${string}`);
const masks = numbered("mask");
const faces = numbered("face");

/**
 * The guest avatar sets. An id is what the API stores as avatarId; its image is public/avatars/<id>.webp.
 * Keep this list in sync with Domain.Guests.GuestAvatars. Add a set by adding its images and a line here.
 * Never rename an id: guests already use them.
 */
export const avatarSets = [
  { id: "animals", label: "guest.avatarSets.animals", ids: animals },
  { id: "masks", label: "guest.avatarSets.masks", ids: masks },
  { id: "faces", label: "guest.avatarSets.faces", ids: faces },
] as const satisfies ReadonlyArray<{ id: string; label: MessageKey; ids: readonly string[] }>;

export type AvatarSetId = (typeof avatarSets)[number]["id"];
export type AvatarId = (typeof animals)[number] | (typeof masks)[number] | (typeof faces)[number];

export const avatarIds: readonly AvatarId[] = avatarSets.flatMap((set) => set.ids as readonly AvatarId[]);

export function isAvatarId(value: unknown): value is AvatarId {
  return typeof value === "string" && avatarIds.includes(value as AvatarId);
}

export function avatarSetOf(id: AvatarId): AvatarSetId {
  return avatarSets.find((set) => (set.ids as readonly string[]).includes(id))?.id ?? "animals";
}

export function avatarSrc(id: AvatarId): string {
  return `/avatars/${id}.webp`;
}

/** What a screen reader says for an avatar: "Fox", "Mask 3", "Carved face 7". */
export function avatarLabel(id: AvatarId, t: Translate): string {
  const [prefix, number] = id.split("-");
  if (prefix === "mask") return t("guest.avatars.mask", { number: Number(number) });
  if (prefix === "face") return t("guest.avatars.face", { number: Number(number) });
  return t(`guest.avatars.${id}` as MessageKey);
}

export function randomAvatarId(random: () => number = Math.random, except?: AvatarId): AvatarId {
  const pool = except ? avatarIds.filter((id) => id !== except) : avatarIds;
  return pool[Math.min(pool.length - 1, Math.floor(random() * pool.length))] ?? "fox";
}
