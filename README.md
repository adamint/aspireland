# Aspireland MetroOps

[![CI](https://github.com/adamint/aspireland/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/adamint/aspireland/actions/workflows/ci.yml)

A fictional metro you can operate, disrupt, and ask about. Twelve train workers
share a live world with passenger queues, crowded platforms, station equipment,
and demand from a synthetic city and airport. The passenger site plans journeys;
the dispatch desk can change what's running.

This is a simulator, not railway control software or a calibrated transit model.
Train movement, outages, and journey times follow the simulation clock.

## Run it locally

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) **10.0.404**
  (see [`global.json`](global.json)) and the standalone
  [Aspire CLI](https://aspire.dev/get-started/install-cli/) **17.0.1**.
- Docker Engine or Docker Desktop, running. Aspire starts Postgres, RabbitMQ,
  and Redis for you.
- [Node.js](https://nodejs.org/) **24 LTS** with npm, and
  [`uv`](https://docs.astral.sh/uv/getting-started/installation/) with Python
  **3.13** (`uv python install 3.13`).

From the clone, use its physical path. Check that `aspire --version` reports
17.0.1 before starting. By default, Aspire names the Postgres
volume from the AppHost path, so worktrees don't share it. To reuse the old
default volume, set `MetroOps__PostgresVolume=aspireland-metroops-postgres`.
Don't share an explicit volume name across running instances; `--isolated`
doesn't change it.

```sh
cd -P .
aspire --version
npm ci --prefix web
aspire start --isolated --non-interactive
aspire wait operations-web --timeout 180 --non-interactive
aspire wait passenger-web --timeout 180 --non-interactive
aspire describe --non-interactive
```

The AppHost and core integrations are pinned to GA 17.0.1. The optional
`Aspire.Hosting.Foundry` and
`Aspire.Azure.AI.Extensions.OpenAI` integrations only ship as
`17.0.1-preview.1.26602.2` in that release train; those two packages remain
preview. Normal local starts use an existing Foundry deployment for text chat
and don't provision Azure resources.

Open **Rider site** on `passenger-web` or **Dispatch console** on
`operations-web` in the Aspire Dashboard's Resources view. Local ports change
between starts.

The ungrouped resource list starts with **Rider site** and **Dispatch console**,
then AI, simulation, fleet, services, and infrastructure. Config parameters are
in their own section.
Use **Filters** to show only `interactive` without changing that order.

**Group resources** > **Tags** starts with alphabetical tag groups. For the
demo, drag the group headers into this order: `interactive`, `ai`, `simulation`,
`fleet`, `services`, `infrastructure`, `config`. The dashboard remembers that
order in your browser. The AppHost's display order doesn't apply inside tag groups.

Use the dashboard to follow a request across the graph or run
**Check passenger inventory** on `analytics` and **Inspect Airport arrivals**
on `information`.

On `operations-api`, **Set simulation time** offers Morning rush, Weekday
midday, Evening rush, Weekend leisure, and Quiet overnight. Confirming starts
a fresh scenario with the same seed for each preset and resets trains, riders,
incidents, and dispatch settings. The preset names map to fixed New York
simulation instants; watch the clock and passenger demand in Dispatch after
switching. **Trigger random service alert** opens one ordinary audited alert
without resetting the scenario.

`aspire stop --non-interactive` stops the instance, not its database volume.
See [the runbook](docs/deploy.md#keep-the-world) before relying on a saved world.

## Temporary talk AppHost

The temporary [`talk/apphost.cs`](talk/apphost.cs) uses the same resource wiring
as the main AppHost and selects a three-train, fixed-seed slice for the Try the
loop demo. AI is off and the incident flow remains enabled. From the repository
root, start it with:

```sh
aspire start --apphost talk/apphost.cs --launch-profile talk --non-interactive
aspire wait operations-web --timeout 180 --non-interactive
aspire wait passenger-web --timeout 180 --non-interactive
```

The talk slice uses ports 17481–17483 for the two web apps and passenger API.
This second AppHost is temporary; when Aspire launch groups are available in a
supported version, move the selection to the main AppHost and remove `talk/`.

## Try the loop

1. Plan an accessible **Airport → Medical Center** journey on the passenger
   site. Note where it transfers.
2. In Dispatch, open an **Elevator Outage** at that interchange for `1200`
   simulated seconds. Inspect the station board, then plan the journey again.
   The station should show the restriction and the planner should avoid the
   affected accessible transfer.
3. Clear that incident from **Needs attention**. Watch the station board and
   plan the journey again.

Trip Chat uses the existing Foundry deployment in local development. Run
`az login` with an account that has inference access before using it. To run
without Azure, start with `ConnectionStrings__chat=''`. The simulation,
Dispatch controls, and trip planner still work. See [Foundry setup](docs/foundry.md)
to use a different deployment or enable voice.

For a longer check, [`tests/smoke.py`](tests/smoke.py) exercises train turnbacks,
passenger conservation, accessible rerouting, forecast comparisons, and
rejection of stale commands. **It resets the scenario**. Run it only against a
local instance whose state you can replace:

```sh
uv run --python 3.13 tests/smoke.py \
  --operations "$OPERATIONS_WEB_URL" --passenger "$PASSENGER_WEB_URL"
```

Set both variables from `aspire describe`. Allow up to 20 minutes for the
turnback check; achieved clock speed depends on the host. `--voice` is opt-in
and sends real, billable requests to Foundry.

## What's running

[`apphost.cs`](apphost.cs) declares the graph. The two local Vite sites forward to
separate ASP.NET gateways. Scenario, Control, Dispatch and Incidents share a
PostgreSQL transaction boundary for the world and audit history. Scenario
keeps one pending passenger snapshot and publishes it to RabbitMQ.
Information consumes it and writes a disposable Redis projection. Planner
uses the scenario state for journeys. Signal's step-free check verifies station
access and onward rail options against the same fresh checkpoint. It ranks
substitute stations by shortest modeled road distance across the authored
links in `src/MetroOps.Domain/SurfaceNetwork.cs`, not by rail adjacency or the
schematic map. Those distances are not verified walking routes. Riders who
need accessible transit can get a free on-demand ride to a station; Signal
does not book rides. Two Python services generate demand
and summarize passenger inventory. The train
workers talk to Control, and the optional model connections go only to the
separate AI host. See [the resource table and walkthroughs](LEARNING.md).

Scenario doesn't export successful standalone PostgreSQL spans, including the
frequent checkpoint and outbox calls. PostgreSQL errors and spans that belong to
a request still export, and database logs and metrics are unchanged.

## Run the tests

Run `dotnet test MetroOps.slnx` for the .NET tests. Persistence tests opt in
with `METROOPS_TEST_POSTGRES`, a connection string to a dedicated, disposable
`metroops_test_*` database. The paired publisher/subscriber test also needs
`METROOPS_TEST_BROKER_PORT` and `METROOPS_TEST_REDIS_PORT` for dedicated
loopback RabbitMQ and Redis instances. It uses the app's normal queue and
cache key, so don't point it at a running demo's broker or cache.

## Put it on a demo host

The [single-host runbook](docs/deploy.md) is the first deployment path, with no
cloud subscription required. Put **only** the separate, loopback-only attendee
origin behind HTTPS. It serves the passenger bundle, public status, station
boards and ordinary journeys. No operations or AI/voice flows are forwarded.
Keep Vite, both APIs, Dispatch, the Dashboard, and infrastructure ports off
public ingress. If you're carrying over a saved world, follow the
[database upgrade steps](docs/deploy.md#upgrade-an-existing-world) before
starting the new revision.

## License and assets

No license has been declared for this repository. See
[third-party notices](docs/third-party-notices.md) for the bundled font and
frontend dependencies, and [the brand notes](BRAND.md) for the Aspireland mark
and palette.
