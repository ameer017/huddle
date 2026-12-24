import { existsSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { avatarIds, avatarLabel, avatarSetOf, avatarSets, avatarSrc, isAvatarId, randomAvatarId } from "@/features/guest/guest.avatars";
import { isValidNickname, NICKNAME_MAX, randomNickname } from "@/features/guest/guest.nickname";
import { allMessages } from "@/internationalization/internationalization.messages";
import { createTranslator } from "@/internationalization/internationalization.translate";

describe("nicknames", () => {
  it("follow the API's 3 to 20 character rule, after trimming spaces", () => {
    expect(isValidNickname("Jo")).toBe(false);
    expect(isValidNickname("  Jo  ")).toBe(false);
    expect(isValidNickname("Joe")).toBe(true);
    expect(isValidNickname("x".repeat(NICKNAME_MAX))).toBe(true);
    expect(isValidNickname("x".repeat(NICKNAME_MAX + 1))).toBe(false);
  });

  it("come out random as an adjective and an animal, always valid, never the one you had", () => {
    for (let index = 0; index < 50; index++) {
      const name = randomNickname();
      expect(name).toMatch(/^[A-Z][a-z]+ [A-Z][a-z]+$/);
      expect(isValidNickname(name)).toBe(true);
    }
    const same = () => 0;
    expect(randomNickname(same, randomNickname(same))).not.toBe(randomNickname(same));
  });
});

describe("avatars", () => {
  it("has three sets of twelve, each with an image in public/avatars", () => {
    expect(avatarSets.map((set) => [set.id, set.ids.length])).toEqual([
      ["animals", 12],
      ["masks", 12],
      ["faces", 12],
    ]);
    for (const id of avatarIds) {
      expect(existsSync(join(__dirname, "..", "..", "..", "public", avatarSrc(id)))).toBe(true);
    }
  });

  it("knows which set an avatar is in, and rejects ids it doesn't know", () => {
    expect(avatarSetOf("fox")).toBe("animals");
    expect(avatarSetOf("mask-07")).toBe("masks");
    expect(avatarSetOf("face-12")).toBe("faces");
    expect(isAvatarId("avatar-01")).toBe(false);
  });

  it("gives every avatar a name in every language", () => {
    for (const messages of Object.values(allMessages)) {
      const t = createTranslator(messages);
      for (const id of avatarIds) expect(avatarLabel(id, t)).not.toMatch(/guest\.avatars|\{/);
    }
    expect(avatarLabel("mask-03", createTranslator(allMessages.en))).toBe("Mask 3");
  });

  it("shuffles to a different avatar", () => {
    expect(randomAvatarId(() => 0, "bear")).not.toBe("bear");
  });
});
