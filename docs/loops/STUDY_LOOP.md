# Dighouse study loop: a place you already know

Planned 2026-12-01. Nothing in it is built yet. Read [HANDOFF.md](../HANDOFF.md) first. This loop takes the place of goal W7 in [WINDOWS_LOOP.md](WINDOWS_LOOP.md).

## Why this loop

Dighouse is built to find things: search the lidar, mark what might be built, check it, decide. Many archaeologists come to it with a place they already work on. They want to measure it, see it beside their own samples, and share what they see.

An archaeologist and the colleague who leads her project asked for three things:

- **The layout of a known site.** Which mound is which, and what else shows in the ground.
- **Heights for old lake levels.** Their pollen and radiocarbon profiles sit at different lake levels in a Nevada basin. They want to see the shorelines as benches and read their heights above sea level.
- **Coverage for a new region.** Whether open lidar reaches a site in southern New Mexico.

A rehearsal at Poverty Point on 2026-12-01 showed where Dighouse falls short:

- A slice says how far it "rises above the line between its ends". It gives no height above sea level and names no datum.
- The slice picture is stretched up and down to fit, by a different amount each time (about 2.4 times and 7.7 times in two slices), and does not say so.
- A person's own sample points cannot be put on the map or on a slice.
- Opening a known site starts an agent run to fetch the ground, and shows no names for what is on record.
- Checking coverage means starting a new project.
- Opening your own lidar works (`import_terrain`) but is hard to find.

## How a person uses it

1. **Check a place.** Drop a pin or paste coordinates. See which open lidar covers it, how fine it is, when it was flown, and whether the raw points can be fetched. Nothing is saved.
2. **Open it to study.** A known site, a pin or your own file opens as a project with the ground and the recorded features named. No search runs and no model is used.
3. **Add your points.** Import a CSV of samples, cores or test units. They stay in `private/` and show on the map.
4. **Cut a slice.** It shows heights above a named datum, how much the heights are stretched, and your points near the line.
5. **Follow a height.** Shade the ground below a chosen height to follow an old lake level.
6. **Share it.** A picture and a CSV of a slice hold distances and heights only, with no coordinates. The ground and your points export for QGIS or ArcGIS into `private/`.

## Decisions

Assumed on 2026-12-01 so the plan could be written. Chris confirms or changes each before S1 starts.

- **Heights come from a model that names its datum.** In the United States that is the USGS 3DEP 1 m ground model (`us:3dep-dem-1m`), in metres above NAVD88. The points still draw the shape and the trees. Where no datum is known, the slice says "datum not stated" and shows heights relative only.
- **Studying uses no model.** Getting the ground, naming what is on record and cutting slices run the tools directly. The agent answers only when asked.
- **The logic goes in the Python tools.** The screens show the result. That way it reaches Windows with the shared app ([AGENTS.md](../../AGENTS.md)).
- **The points format is simple.** A CSV with `name`, `lat`, `lon`, and optionally `elevation_m` and `note`.
- **Mac first.** Each goal adds its row to [PARITY.md](../PARITY.md) when it is built.

## Goals

Each goal is done when its check passes in the running app. Record the date and what was seen in the Log.

| Goal | What | Reuses | Check |
|---|---|---|---|
| S1 | **Heights on slices.** Height above the datum at each end, at the highest point and under the pointer. The datum and units named. The stretch printed ("heights ×7.7"), with a choice of ×1, ×2 or ×5. Save the slice as a picture and a CSV (distance, ground height, ground returns). | `cut_section`, `section.py`, `us:3dep-dem-1m` | At Poverty Point and at a public slope in a Nevada lake basin, the heights at both ends match USGS's spot heights within 0.3 m. The CSV holds no coordinates. |
| S2 | **Your points.** Import a CSV of points into `private/`. They show on the map with their names. Points within 10 m of a slice show on it at their height. | Mark a spot, `private/` | Five made-up samples at the public slope show on the map and on a slice. Publish to GitHub still finds no location leaving the Mac. |
| S3 | **Follow a height.** A slider shades the ground below a chosen height on the project's map. | The map's render styles | At the public slope, the shaded edge follows a bench seen in a slice. |
| S4 | **Study a known site.** Places to start and a pin open a project with the ground fetched directly, and the features on open record named on the map. No search, no model. | `find_data`, the records in What is this? (`quick_look`) | Poverty Point opens with its ridges and mounds named where open records name them, in under two minutes, with no model usage. |
| S5 | **Check a place, and open your own data.** A pin or coordinates give a short coverage answer. Home has a button to open a GeoTIFF or a LAS/LAZ file. | `find_data`, `import_terrain` | Three pins: one covered, one not and one partly covered, each answered correctly. A GeoTIFF and a LAZ file each open, with their datum read or asked for. |
| S6 | **Export for GIS.** The ground as heights (GeoTIFF) and your points and slices as GeoJSON, written into `private/`. | `export_finds` | Both open in QGIS in the right place, with heights in the stated units. |

The order is S1 to S6. S1 and S2 answer the lake-level question. S4 answers the layout question, and S5 the coverage one.

None of S1 to S6 changes how finds are made. If one does, for example by teaching the agent to recognise shorelines, `scripts/smoke_test.py` and the blind tests run again and must be no worse.

## Test places

Use public places only, until the people who asked share their own:

- **Poverty Point, Louisiana:** the known site.
- **A public slope in a Nevada lake basin:** the lake-level case, standing in for the private study area.
- **A public place in southern New Mexico:** the coverage case, until a site pin is shared privately.

## The loop (every turn)

1. Read this file and the log below.
2. Pick the lowest unfinished goal.
3. Build it in the tools first, then the screen. Run its check in the running app and look at the result.
4. Fix what the check shows, and repeat until it passes.
5. Record the result in the log, run `uv run pytest -q` and `swift test`, add the PARITY.md row, and commit.
6. Stop when S1 to S6 are checked, or when a decision is needed from Chris.

## Not checked yet

- Whether the 3DEP ground model gives NAVD88 metres everywhere these test places lie.
- Whether open lidar covers the Nevada basin or the New Mexico site.
- Whether OpenStreetMap or Wikidata name the mounds at Poverty Point.
- How a person's own file states its vertical datum, and how often it does not.

## Log

Nothing built yet.
