import { expect, it } from "vitest";
import { summarizeCohorts } from "./cohorts";
import type { Cohort } from "./types";

function cohort(id: string, state: Cohort["state"], count: number, readyAt: string): Cohort {
  return {
    id,
    origin: "origin",
    destination: "destination",
    stationId: "station",
    count,
    accessible: false,
    state,
    createdAt: "2026-11-17T08:00:00Z",
    readyAt,
    patienceSeconds: 300,
    legs: [],
    legIndex: 0,
    returnScheduled: false,
  };
}

const cohorts = [
  cohort("outside", "outside", 3, "2026-11-17T08:05:00Z"),
  cohort("platform", "platform", 5, "2026-11-17T08:05:00Z"),
  cohort("transfer", "transfer", 7, "2026-11-17T08:10:00Z"),
];

it("counts outside and platform cohorts only when ready", () => {
  expect(summarizeCohorts(cohorts, "2026-11-17T08:04:59Z")).toEqual({
    waiting: 0,
    outside: 0,
    platform: 0,
    transfers: 7,
  });

  expect(summarizeCohorts(cohorts, "2026-11-17T08:05:00Z")).toEqual({
    waiting: 8,
    outside: 3,
    platform: 5,
    transfers: 7,
  });
});

it("includes transfers in transfer totals without inflating waiting counts", () => {
  expect(summarizeCohorts([cohort("transfer", "transfer", 7, "2026-11-17T08:10:00Z")], "2026-11-17T08:04:00Z")).toEqual({
    waiting: 0,
    outside: 0,
    platform: 0,
    transfers: 7,
  });
});
