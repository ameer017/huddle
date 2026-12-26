import { describe, expect, it } from "vitest";
import { parseActivitySnapshot, type ActivitySnapshot } from "@/features/activities/activities.api";
import { clueProblem } from "@/features/activities/activities.impostor";
import { activityMode, canStart, enoughPlayers, ranked, secondsLeft } from "@/features/activities/activities.view";
import { buildActivityPlayerJson, buildActivitySnapshotJson, OWL } from "@tests/factories/activities.factory";

const snapshot = (overrides: Parameters<typeof buildActivitySnapshotJson>[0] = {}) => parseActivitySnapshot(buildActivitySnapshotJson(overrides)) as ActivitySnapshot;

describe("activityMode", () => {
  it("lets the host pick when there's no game, and tells everyone else to wait", () => {
    expect(activityMode(null, { isHost: true })).toBe("pick");
    expect(activityMode(null, { isHost: false })).toBe("waitHost");
  });

  it("follows the server's status and phase", () => {
    expect(activityMode(snapshot({ status: "pending", phase: "lobby", endsAt: null }), { isHost: false })).toBe("ready");
    expect(activityMode(snapshot(), { isHost: false })).toBe("play");
    expect(activityMode(snapshot({ phase: "discussion" }), { isHost: false })).toBe("talk");
    expect(activityMode(snapshot({ status: "completed", phase: "completed", endsAt: null }), { isHost: false })).toBe("results");
    expect(activityMode(snapshot({ status: "abandoned", phase: "abandoned", endsAt: null }), { isHost: false })).toBe("stopped");
  });
});

describe("game helpers", () => {
  it("lets anyone start in a matched room, only the host elsewhere", () => {
    expect(canStart("matched", false)).toBe(true);
    expect(canStart("public", false)).toBe(false);
    expect(canStart("private", true)).toBe(true);
  });

  it("checks each game's minimum", () => {
    expect(enoughPlayers("would-you-rather", 2)).toBe(true);
    expect(enoughPlayers("impostor", 1)).toBe(false);
    expect(enoughPlayers("impostor", 2)).toBe(true);
  });

  it("counts down in whole seconds and never below zero", () => {
    const now = Date.parse("2026-12-25T10:00:00Z");
    expect(secondsLeft("2026-12-25T10:00:14.200Z", now)).toBe(15);
    expect(secondsLeft("2026-12-25T09:59:00Z", now)).toBe(0);
    expect(secondsLeft(null, now)).toBeNull();
  });

  it("ranks by score and keeps the server's order on ties", () => {
    const players = [buildActivityPlayerJson({ score: 300 }), { ...OWL, score: 900 }, buildActivityPlayerJson({ publicId: "gst_bear", score: 300 })];
    expect(ranked(players).map((player) => player.publicId)).toEqual(["gst_owl", "gst_test", "gst_bear"]);
  });

  it("checks a clue the same way the server does", () => {
    expect(clueProblem("crust")).toBeNull();
    expect(clueProblem("  crust ")).toBeNull();
    expect(clueProblem("")).toBe("clueLength");
    expect(clueProblem("a".repeat(41))).toBe("clueLength");
    expect(clueProblem("deep dish")).toBe("clueOneWord");
  });
});
