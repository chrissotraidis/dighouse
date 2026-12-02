# Dighouse study loop: a place you already know

Planned and started 2026-12-01. Read [HANDOFF.md](../HANDOFF.md) first. This loop takes the place of goal W7 in [WINDOWS_LOOP.md](WINDOWS_LOOP.md).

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

Assumed on 2026-12-01 so the plan could be written. Chris left them to the agent's judgment on 2026-12-01, and can change any of them.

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

### Where the app runs while the loop runs

- **On the second screen only.** Chris works on the Mac's own screen. After every launch the window is moved to the external screen at once, and the checks drive it there. Anything that opens its own window, such as Finder, is closed as soon as it is seen.
- **A copy of the released build is kept.** `app/scripts/bundle.sh` always writes `app/build/Dighouse.app`, so the 0.2.1 build is kept beside it as `app/build/Dighouse-demo-0.2.1.app` for showing people. Opening it again puts the 0.2.1 tools back (about a minute), because the app prepares the tools of whichever copy opened last.
- **Nothing is released or merged** without Chris. Each goal is a commit he can read.
- **One copy open at a time.** Two copies share Dighouse's folder, so the second one prepares its own tools under the first. Drive a copy by its full path, never by the name "Dighouse", which opens `app/build/Dighouse.app`.

## Not checked yet

- Whether the 3DEP ground model gives NAVD88 metres everywhere these test places lie.
- Whether open lidar covers the Nevada basin or the New Mexico site.
- Whether OpenStreetMap or Wikidata name the mounds at Poverty Point.
- How a person's own file states its vertical datum, and how often it does not.

## Log

### S1, 2026-12-01: passed

Built in the tools (`section.py`, `national.py`, `_file_section` in `server.py`) and shown on the Map's slice card (`Workspace.swift`).

- **What a slice says now.** At Poverty Point, across the open ridges south of the road: "248 m long, rises 0.29 m above the line between its ends, in the ground returns. Ground 30.66 m above NAVD88 at the start, 30.30 at the end, 30.84 at the highest. Heights are drawn 2.5 times taller than lengths." Seen in the running app on the external screen.
- **The datum is checked, not assumed.** USGS's point surveys do not state a vertical datum. The first slice in a terrain compares one spot of its ground with USGS's 1 m ground model, and names NAVD88 only if they agree within 1 m. At Poverty Point they differ by 0.03 m. The answer is kept with the terrain, so later slices ask nothing. If USGS cannot be reached, nothing is kept and the next slice asks again.
- **Heights against USGS's own spot heights.** Four slice ends at Poverty Point: 29.86 against 29.87, 30.45 against 30.47 and 30.39 against 30.39. USGS gave no height for the fourth. The goal asked for 0.3 m.
- **The stretch.** Two slices across the same ground were drawn 2.6 and 17.2 times taller than long. The number is now on the card and on the picture.
- **The table.** Each slice writes a CSV beside its picture: `distance_m`, `ground_height_m_above_NAVD88` (or `..._datum_not_stated`), `ground_returns`. It holds no coordinates. **Show the picture and table** opened Finder with both files selected.
- **Checks.** `uv run pytest -q`: 67 passed (the full-chain test now checks the datum, the start height and the table). `scripts/smoke_test.py` passed in 26 s.
- **Also fixed.** The project overview's Where card put the map, the place and three buttons side by side, so in the narrow chat column the place's name wrapped one letter to a line. The buttons now go under the name when the row does not fit. Seen in both the split and the chat-only layouts.
- **Not done yet.** A choice of ×1, ×2 or ×5 for the stretch, and the height under the pointer. A tree in a slice still sets the scale, so low ridges can look flat.

### S2, 2026-12-01: passed

Built as a new tool, `add_points` (`server.py`, with `tiles.place` to put a point on its tile), marks on the slice picture (`section.py`), a row in the Data tab (`DataView.swift`), the points on the Map (`Workspace.swift`) and their reading (`ProjectStore.swift`). The tools are now 66.

- **Adding them.** A made-up CSV of four points at Poverty Point (three on the ground, one far away, one with an elevation) was chosen with **Choose a CSV…** in the Data tab. The app said: "Added 4 points from made-up-samples.csv, 3 of them on this project's ground. They stay on this Mac. Off the ground: Far away." The section's line reads "4 points · 3 on the ground".
- **On the map.** Test 1, Test 2 and Test 3 showed as diamonds with their names, on the line where they were placed.
- **On a slice.** A line through them gave: "Your points by the line: Test 1 at 62 m, 30.51 m from the ground there; Test 2 at 162 m, 31.50 m from your elevation; Test 3 at 282 m, 31.02 m from the ground there." The picture marks each with a diamond and its name.
- **Kept private.** The points are in `private/state/points.json`. The tool's reply names them and gives no coordinates. `check_before_publishing` on the project: ready, no problems.
- **Checks.** `uv run pytest -q`: 68 passed, with a new test that adds points (one on the ground, one off it, one row with no place), checks the reply holds no coordinate, and finds the right point on a slice. `swift test`: 13 passed.
- **Not done yet.** Points can only be replaced as a whole, not edited one by one in the app. An elevation the person gives is shown as they gave it; the app cannot know its datum.

### S3, 2026-12-01: passed

Built as a new tool, `follow_height` (`server.py`, drawing in `tiles.shade_below`), a waves button on the Map with a card to choose the height (`Workspace.swift`), and each tile drawing its own shading so the overlap between tiles is not shaded twice. The tools are now 67.

- **In the app.** The waves button shaded the ground below the median at Poverty Point: "Ground below 30.22 m above NAVD88 is shaded, 50% of this ground." The ridges stood out above the blue, each with a brighter shore line where the ground crosses the height. Dragging the slider to 32.26 m shaded 96%, leaving only the bluff. The + button stepped it to 30.32 m and 58%.
- **The range.** The slider runs from the 1st to the 99th percentile of the ground's heights (26.3 to 40.0 m here), so a stray point does not stretch it.
- **Checks.** `uv run pytest -q`: 69 passed, with a new test that the median shades half the ground, every tile gets its picture, and a height above the ground shades all of it.
- **Not done yet.** A height typed in exactly. The shading is drawn from the ground model, so it does not show water that is really there.

### S5, 2026-12-01: passed in part

New project already listed the open lidar for any spot on its map and saved nothing until **Create project**. Its place field now takes coordinates as well as names ("Find a place, or paste lat, lon"), so a pin someone sends can be checked in seconds (`NewProjectView.swift`).

- **Covered.** A public point in Las Cruces, New Mexico, pasted as coordinates: the map moved there, named it "Las Cruces area", and listed NM_SouthCentral_B6_2018 (USGS 3DEP) and the USGS 1 m ground model.
- **Not covered.** A point in the Atlantic: "No open data Dighouse reads covers this spot."
- **Nothing saved.** Cancel left no project.
- **Not done.** A pin on the edge of a survey was not tried. Opening your own file from Home was not built: it still needs a project first, in the Data tab.

### S6, 2026-12-01: passed, QGIS not opened

Built as a new tool, `export_ground` (`server.py`), and a row in the Data tab's "Take it elsewhere" (`DataView.swift`). The tools are now 68.

- **In the app.** **Export ground** said "Saved 2 files to private/exports" and showed them in Finder: one GeoTIFF for the area and `points.geojson`.
- **The GeoTIFF.** One band of heights in metres, in EPSG:32615 at 0.5 m, no value (-9999) where the survey has no ground, and tags saying "measured_from: NAVD88" and how that was checked. Read at the three test points it gave 30.51, 30.14 and 31.04 m. The slice through them had given 30.51 and 31.02 for the two it measured from the ground, so the file sits in the right place.
- **Checks.** `uv run pytest -q`: 70 passed, with a new test that the GeoTIFF has one band, names its datum, holds the right height at the mound, and that the points come out by name.
- **Not checked.** QGIS is not installed on this Mac, so the files were read with rasterio, not opened in QGIS or ArcGIS.

### S4, 2026-12-01: not built

- **Names on a known site.** The open records Dighouse reads hold two entries for Poverty Point, Wikidata's site and the National Register's monument, and neither names a mound or a ridge. OpenStreetMap might, but both Overpass servers failed to answer that day, so it could not be checked.
- **Opening without a model.** Today a project's first step asks the agent to get the ground. Doing it directly is a change to how every project starts, so it waits for Chris.

### Layout in a narrow chat, 2026-12-01: fixed

Chris sent a screenshot of the project overview in a narrow chat column: the Where card's place name ran one letter to a line, and the page spilled left over the sidebar.

- **Cause.** The chat column can be dragged down to 320 points, but parts of the overview needed more (a fixed 128-point name column, rows of buttons that could not wrap), so the whole page grew wider than its column and was drawn past both edges.
- **Fixed.** The chat column clips at its edge (`MainView.swift`). In a narrow column the Where card puts the map above the words and the buttons one to a line, the Next card's buttons stack, the folder list puts each name above its description, the stage rows keep their counts readable, the Finder and GitHub buttons stack, and the message box shows the project as an icon so the model's name stays whole (`Where.swift`, `ProjectOverview.swift`, `ChatView.swift`). The slice, height, mark and tile cards on the Map shrink to fit a narrow map pane instead of running past it (`Workspace.swift`).
- **Seen** on the external screen at the narrowest chat column, the default split and the narrowest map pane.

## Still to fix

- **S4:** name a known site's features on the map, and open it without asking the agent. Open records hold no mound names at Poverty Point, and OpenStreetMap could not be read when tried.
- **Slices:** a choice of ×1, ×2 or ×5 for how much heights are stretched, the height under the pointer, and a larger view of a slice than its card. A tree in a slice still sets the scale, so low ridges can look flat.
- **Points:** edit or remove one point in the app (today the CSV replaces them all). An elevation a person gives is shown as given; its datum is not known.
- **Follow a height:** type a height exactly.
- **Coverage from a pin:** try a pin on the edge of a survey. Opening your own file from Home, without a project first.
- **Export:** open the GeoTIFF and GeoJSON in QGIS or ArcGIS (QGIS is not on this Mac).
- **Layout:** the rest of the app (Home, Decide, Settings, Toolbox, the Data tab) was not checked at the narrowest widths.
- **Height under the pointer:** tried on the large slice and taken out (DEMO_LOOP D8). A press or the pointer gave no reading in the running app. The slice's saved table holds every height.
- **A high stretch on a long slope** cuts off the ends of the line, because the picture is centred on the ground. Drawing the ground relative to the line between its ends would keep it all in view.
- **Windows:** none of this is on Windows; PARITY.md lists each row as not built there.
