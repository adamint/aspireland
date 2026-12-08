import { expect, it } from "vitest";
import type { Incident, LineDefinition, TrainState } from "./types";
import { lineIncidents } from "./passengerData";

const line: LineDefinition = {
  id: "red",
  name: "Red",
  color: "#c00",
  stations: ["A", "B", "C"],
  travelSeconds: 60,
  headwaySeconds: 120,
};

function train(id: string, trainLine: string): TrainState {
  return {
    id,
    line: trainLine,
    state: "travelling",
    stationId: "A",
    direction: 1,
    routeIndex: 0,
    capacity: 100,
    load: 20,
    version: 1,
    readyAt: "2026-01-01T00:00:00Z",
    depot: "A",
    compatibleLines: [trainLine],
  };
}

function incident(id: string, target: string, kind = "station-closure", state = "active"): Incident {
  return {
    id,
    kind,
    target,
    state,
    source: "test",
    description: id,
    startedAt: "2026-01-01T00:00:00Z",
    severity: 1,
  };
}

it("maps active station, train, line, and segment targets to their line", () => {
  const incidents = [
    incident("station", "A"),
    incident("station-detail", "B:elevator-1"),
    incident("train", "train-1"),
    incident("line", "red"),
    incident("line-detail", "red:signal"),
    incident("segment", "A>B", "segment-closure"),
    incident("reverse-segment", "C>B", "segment-closure"),
  ];

  expect(lineIncidents(line, [train("train-1", "red")], incidents).map(({ id }) => id).sort()).toEqual([
    "line",
    "line-detail",
    "reverse-segment",
    "segment",
    "station",
    "station-detail",
    "train",
  ]);
});

it("excludes cleared incidents and targets that do not apply to the line", () => {
  const incidents = [
    incident("cleared", "A", "station-closure", "cleared"),
    incident("other-line-train", "train-2"),
    incident("non-adjacent-segment", "A>C", "segment-closure"),
    incident("wrong-segment-kind", "B>C"),
    incident("other-line", "green"),
  ];

  expect(lineIncidents(line, [train("train-2", "green")], incidents)).toEqual([]);
});
