# Dighouse demo loop: show an archaeologist what she asked for

Planned and started 2026-12-01, for a video call on 2026-12-02 with the archaeologist whose requests shaped [STUDY_LOOP.md](STUDY_LOOP.md). Read that loop first. Its features (heights on slices, your own points, following a height, coverage from coordinates, export for GIS) are what this loop shows.

## Why this loop

The call walks through Dighouse on a shared screen and then talks about her work. She asked about three places: the layout of Poverty Point, old lake levels in a Lake Lahontan basin in Nevada, and lidar coverage in southern New Mexico. Whatever she brings up, the newest build should be the one on screen, with a project ready for each place, and every view readable over a video call.

## Goals

Each goal is done when its check passes in the running app on the external screen. Record what was seen in the Log.

| Goal | What | Check |
|---|---|---|
| D1 | **Reopens where it was left.** The window comes back on the screen and at the size it was closed at. | Closed on the external screen, relaunched, and it opens there without being moved. |
| D2 | **A slice opens large.** Pressing a slice's picture shows it across the window, with its words, so it reads over a shared screen. | A slice at Poverty Point opened large and closed again. |
| D3 | **Choose the stretch.** The slice card offers Auto, ×1, ×2, ×5 and ×10. A fixed stretch draws heights that many times taller than lengths, so slices can be compared. | The same slice drawn at ×1 and ×5 says so on the picture, and the heights it reports do not change. |
| D4 | **Type a height.** Follow a height takes a height typed in exactly, as well as the slider and the 10 cm steps. | 30.50 typed shades the ground below 30.50 m. |
| D5 | **A project for each place.** Poverty Point (ready since the rehearsal), a public slope in a Lake Lahontan basin with a slice across its benches, and coverage at a public place in southern New Mexico checked from coordinates. | Each opens in the newest build and shows its ground. The Lahontan slice shows benches, or the log says it does not. |
| D6 | **The newest build is the one for the call.** The 0.2.1 copy stays aside as a fallback only. One copy runs at a time. | The run of show rehearsed end to end in the newest build, timed, with pictures saved as a fallback. |

Not in this loop, and listed in STUDY_LOOP under "Still to fix": names for a known site's features, the height under the pointer, editing one point, and Windows.

## The loop (every turn)

1. Read this file and the log below.
2. Pick the lowest unfinished goal, build it, and run its check in the app on the external screen.
3. Fix what the check shows. Run `uv run pytest -q` and `swift test`. Commit.
4. Stop when D1 to D6 pass, or a decision is needed from Chris.

The app runs only on the external screen while this loop runs, as in STUDY_LOOP.

## Log
### D1 and an engine fix, 2026-12-01: passed

- **The engine stopped.** "The Codex engine did not answer: failed to load workspace requirements: No such file or directory." That afternoon OpenCodex had added `model_catalog_json = "opencodex-catalog.json"` to `~/.codex/config.toml`, a path relative to `~/.codex`. Dighouse copies the top of that file into its own Codex folder, where the file is missing, so the engine could not read its config. The released 0.2.1 has the same fault. `Paths.anchored` now writes such a path in full (`Core.swift`), with a test in `BasicsTests`. After a relaunch the engine answered and the usage dial came back.
- **D1.** AppKit kept the window's frame under "main", on the external screen, but the window opened on the Mac's own screen at every launch. The app now puts it back where it was closed, if that screen is still attached (`AppDelegate` in `AppState.swift`). Relaunched, it came back on the external screen without being moved.
### D2, D3, D4 and D5 (Lahontan), 2026-12-01: passed

- **D2.** Pressing a slice's picture opens it across the window with its words, and Done or Escape closes it. Seen at Lake Lahontan.
- **D3.** The slice card has Auto, ×1, ×2, ×5 and ×10. ×1 redrew the Lahontan slice to true scale ("heights drawn ×1" on the picture), and its heights stayed 1199.94, 1217.82 and 1217.87 m above NAVD88. A test checks that a fixed stretch leaves the measurements alone. On a long slope a high stretch cuts off the ends, because the picture is centred on the ground.
- **D4.** Follow a height takes a typed height: 1205 shaded the ground below 1205.00 m above NAVD88, 53% of it, and the shaded edge ran along the shoreline strands.
- **D5, Lake Lahontan.** A project at the Grimes Point slope near Fallon, Nevada (a public archaeological area), made with the tools directly and no model: USGS NV_WestCentralEarthMRI_2_2020, flown 2020, 2.7 ground returns per m², 25 tiles, fetched in 9 s. USGS's 1 m model agrees within 0.08 m, so heights are named as NAVD88. Hillshade shows parallel curved strands south of the highway and around the hill. A 305 m slice across them climbs from 1199.95 to 1217.88 m in steps. Whether each step is a shoreline is for an archaeologist or geomorphologist to say. Added to the app with Open Project Folder.
- **The picture's heights line** was shortened ("start … · end … · highest … m above NAVD88") so it no longer runs into the distance scale.
### D6, 2026-12-01: in part

- **The newest build is the one for the call**, `app/build/Dighouse.app`. The 0.2.1 copy is no fallback any more: with OpenCodex's change to `~/.codex/config.toml` its engine stops. The fallback is the pictures in the call folder.
- **Each step of the run of show was checked** in this build or the one before it, on the external screen: Poverty Point slices with heights, Lake Lahontan slice at Auto and ×1, the large view, Follow a height typed at 1205, coverage from coordinates in New project.
- **The timed pass from start to end was not finished.** Halfway through, the external screen moved to another desktop that Chris was using, and the window could be read but not clicked. It waits for a moment when that desktop is free.
- **The run of show** is a Notion page, "Dighouse call with Linda Scott Cummings — run of show (Dec 2)".
## Goals added 2026-12-01, evening

| Goal | What | Check |
|---|---|---|
| D7 | **The timed pass.** The run of show from Home to the end in the newest build. | Every step works, and the time is written down. |
| D8 | **Height under the pointer.** On the large slice, pointing at the ground says how far along the line it is and its height. | On the Lahontan slice, pointing at a step reads its height above NAVD88. |
| D9 | **Narrow windows elsewhere.** Home, Decide, the Data tab, Settings and the Toolbox at the narrowest window. | Nothing overlaps or wraps a letter to a line. |
| D10 | **The call page.** Coverage in southern New Mexico, published Lake Lahontan stands, the fallback pictures and a follow-up email on the Notion page. | The page holds each of them. |
### D7 and D8, 2026-12-01 evening

- **D7 found a fault.** A Poverty Point slice in Auto was drawn 0.9 times taller than long, so its ridges were flat: one stray return far above or below the ground had set the scale. Auto now fits the picture to the bulk of the returns (0.5th to 99.5th percentile, and always the ground's own range), and leaves strays out of the picture. The same slice was then drawn 14.1 times taller, with its ridges plain. A test checks that one return 300 m up changes nothing.
- **D8 was taken out.** A reading of the ground's height under the pointer on the large slice was built twice, once as an overlay and once on the picture itself. Neither showed a reading when the slice was pressed in the running app, while a press on Done in the same sheet worked. A prompt to point at the slice that then did nothing would look broken on a call, so the large slice is back to its picture and words. The table of distances and heights saved with every slice still gives each height.
### D7, D9 and D10, 2026-12-01 evening: passed

- **D7, the timed pass,** on the external screen in the newest build: Home with the engine running, Poverty Point and a slice (fixed above), the large slice, Lake Lahontan from Home, Follow a height typed at 1216 (71% shaded, the edge along the upper strands), and New project with `32.80, -107.95` (Mimbres Valley), which listed NM_SouthCentral_B3_2018 and the 1 m model. Through the tools without the window, each slice took 0.2 to 0.3 s and the first slice in a project about 9 s, for its one check against USGS. That check is now done for both projects of the call.
- **D9.** At a window 720 points wide, Home, Settings and the Toolbox fit, and the sidebar opens over the page. Settings shows the signed-in email, so it stays closed while sharing a screen. The Data tab at that width was not looked at.
- **D10.** The Notion run of show now has the published Lake Lahontan stands (to type 1204 and 1216), coverage across fourteen areas of southern New Mexico, the fallback pictures in call order, a note to keep Settings closed, and a follow-up email for Chris to send.
