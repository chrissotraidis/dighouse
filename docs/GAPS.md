# Gaps

What Dighouse is missing, gathered in one place so the next loops can be planned from it. Written on 2026-12-02 from the code, the loop logs, [PARITY.md](PARITY.md) on the Windows branch, [ENHANCEMENTS.md](ENHANCEMENTS.md), [ROADMAP.md](ROADMAP.md), [HANDOFF.md](HANDOFF.md), and a call that day with an archaeobotanist who will try the Windows app.

Each line names where it came from. When a gap becomes a goal in a loop, link the loop beside it. When it ships, take the line out and note the pull request in ENHANCEMENTS' Done list.

## 1. Before the next release

The public release is 0.2.1, for the Mac only. Everything built since (heights on slices, your own points, Follow a height, export for GIS, coordinates in New project, the large slice) is on branches.

- **One release for both systems.** The rule in [AGENTS.md](../AGENTS.md) starts with the first Windows release. The Windows app is being built on `codex/windows` and `codex/windows-w5b`, and PARITY.md on that branch is the live list. On 2026-12-02 it still showed these as not built or not seen on Windows: the installer and update check, Compare two flights, Turn it in 3D, the Toolbox, notifications, staying awake during a search, Report a problem, keeping projects out of temporary and synced folders, a project's history in git, and most of Settings beyond Account and models. W5b was building the New project map, the find's card in Decide and the Toolbox. W6 (the installer) and W7 (every row checked on both, and a release rehearsal) follow. Source: [WINDOWS_LOOP.md](loops/WINDOWS_LOOP.md) on `codex/windows`.
- **The Windows download is unsigned.** Windows will say "Windows protected your PC" until Chris applies to SignPath Foundation after the first release. Install instructions for testers need to say how to get past it. Source: WINDOWS_LOOP, Signing.
- **Windows on ARM.** `uv sync` fails there because `cryptography` has no ARM wheel. Source: WINDOWS_LOOP probe.
- **The released Mac app stops with OpenCodex's newer config.** 0.2.1 cannot read a `~/.codex/config.toml` that names a file relative to `~/.codex`. The demo build fixes it (`Paths.anchored`). Until a release, 0.2.1 users with OpenCodex are stuck. Source: [DEMO_LOOP.md](loops/DEMO_LOOP.md), D1.
- **Setting up the tools fails for good after a half-made tools folder** on the Mac. `Setup.prepareTools` does not clear a `tools-env` that has no Python in it. The Windows twin does. Source: WINDOWS_LOOP log, "For the Mac".
- **The Mac app does not build with Xcode 26.6.** `ProjectStore.swift` is too slow to type-check there, so CI uses the `xcode-27` image. Source: WINDOWS_LOOP, W0.
- **The scorecard names the model the agent claims to be.** `score_project` takes the model name the agent wrote when it marked finds. A test run on 6.1 Terra showed another model's name. Waiting on Chris. Source: WINDOWS_LOOP log, 2026-12-02.
- **Updates that install themselves, keys in the Keychain and Windows Credential Manager, and a short page on running the tools on other computers.** Source: ROADMAP.
- **The README still says there is no Windows version,** and its line on working under water names NOAA only, though the tools also read INFOMAR's Irish waters (`ie:infomar` in `national.py`). Source: README, What it cannot do.

## 2. From the call on 2026-12-02

The archaeobotanist works on Windows with older Office, and pays for both ChatGPT and Claude. She studies places she already knows. Her questions follow, with what Dighouse has today. She will screen-record her first use, which should show which of these matter most.

| Gap | What she asked | What Dighouse has | Size |
|---|---|---|---|
| UTM coordinates | Her site locations are in UTM, "because archaeologists use that". Her climate work uses latitude and longitude | New project's place box and the points CSV take latitude and longitude only. Both could take easting, northing and zone | Small |
| Your own map layer, with an opacity slider | Lay her precipitation gradient for one state over the ground and fade it in and out. Later, maps of surface sediments from a Bureau of Reclamation scientist | Your own GeoTIFF opens only as ground heights, and only in a projected system in metres. Old maps already fade over the ground with a slider ([#147](https://github.com/chrissotraidis/dighouse/pull/147)), which a layer could reuse. Climate grids are often in latitude and longitude, so they need reprojecting | Medium |
| Drainage | See streams and drainages under forest, to trace where old carbon enters the water and why radiocarbon dates there come out too old | No tool works out where water runs. The feature guide treats drainage only as a look-alike to rule out. Flow lines from the ground model could be drawn the way Follow a height is | Medium |
| Areas the size of a state or basin | She thinks of the drainage question across a whole state | A project covers a few square km. Already in ENHANCEMENTS as "Areas the size of a basin" | Large |
| Subtle irrigation canals | Whether lidar shows shallow channels running downhill from a pit-house village to its fields, at a site in southern New Mexico that was walked and checked on the ground years ago | Slices, and the feature guide's banks and ditches. On the call Dighouse found the published description of the site and did not look at canals in the ground. Two parts could follow: slices at intervals along a suspected channel with a check that it falls steadily, and her checked canal map, shared privately, as a known answer. If it changes how finds are made, the blind tests run again | Medium |
| Lake beds with the land around them | Whether lidar and sonar can be shown together where there are thousands of lakes | Sonar is read for US coastal waters, the Great Lakes and Irish waters, as depth below a chart datum. Land is height above NAVD88. Inland lake surveys are not read, and which are open is not checked. Joining the two needs one datum | Large, research first |
| A notice on tribal land | She would respect tribal land and opposed vetoes over public, county or federal land | Nothing. A notice when a project's area lies on tribal land, from an open boundary layer, would match what she said. Which layer to use is not checked | Small to medium |
| Saying which tools were used | "We're quite in the habit in archaeology of acknowledging the tools we used" | No `CITATION.cff` and no "how to cite". Reports and slice pictures do not carry Dighouse's version | Small |
| Files Office opens | She uses Office 2007 and asks Mac users for Word files | Reports and letters to records offices are Markdown. A `.docx` copy would open in Office 2007. CSV tables already open in Excel | Small |
| Large files from colleagues | Her contacts at USGS and the Bureau of Reclamation can supply large files | LAS, LAZ and GeoTIFF open in a project's Data tab. Opening one from Home, without a project first, is not built (STUDY_LOOP S5). How large a file the app handles is not checked | Small |

Questions to ask her when the install instructions go out:

- What format and coordinate system are the precipitation files in?
- Can the checked canal map be shared privately?
- Does her collaborator on the Nevada lake basin hold the Bureau of Reclamation data as LAS, LAZ or GeoTIFF?

## 3. Studying a place you know

Left over from [STUDY_LOOP.md](loops/STUDY_LOOP.md) and the study list in ENHANCEMENTS.

- **A known site opened without a search or a model,** with its features named on the map (S4). Open records hold no mound names at Poverty Point, and OpenStreetMap could not be read when tried. Starting a project without the agent changes how every project starts, so it waits for Chris.
- **A study project beside a search project,** offering slices, heights and points as next steps. At Grimes Point the agent marked shoreline tiles "possible" because a search's verdicts were the only ones it had.
- **Slices.** The height under the pointer (tried twice in D8 and taken out). A high stretch on a long slope cuts off the line's ends. Ground-only surveys show no treetops.
- **Benches along a slice,** found and given height ranges, then matched across slices.
- **Follow a height** saved as a line and exported as GeoJSON, to compare with mapped shorelines.
- **Published heights on other datums.** Convert NGVD29 and others to NAVD88 with NOAA's VDatum, or say it cannot.
- **Points.** Edit or remove one point in the app (today a CSV replaces them all). Feet or metres, a datum column, the ground's height beside the height given, and an age column so a slice can show samples by height and age.
- **A slice as a figure for a report,** PDF or SVG with scale, stretch, datum and source, and no coordinates.
- **Sharing a project between two people on different systems,** with the private part sent separately in a way they choose.
- **Checked by hand.** The exported GeoTIFF and GeoJSON opened in QGIS or ArcGIS. A pin on the edge of a survey in New project.

## 4. Finding things

- **Small low mounds.** The weakest part of the method (the README gives Borre's and Navarre's numbers). The next lever is the raw points: a ground model with a lower ground-filter threshold, or a shape check on the points. Borre's points must be ordered from hoydedata.no by e-mail. Masking slopes and tracks would cut the extra spots `find_mounds` adds. Source: ROADMAP, PROVING_IT.
- **Finds pile up faster than people decide.** A short list on Home across all projects, Decide for a set time, decisions that change what is asked next, and finds per square km as a benchmark target. Changing how finds are put to a person needs the blind tests no worse. Source: ROADMAP.
- **Where you have already searched,** as a layer on Home's map and New project's. Sharing searched areas between people needs coarse squares and an opt-in. Source: ROADMAP.
- **Giving a records office the location** as its own step, where the person chooses the finds, sees what will be sent and sends it. Whether this is built was not checked on 2026-12-02. Source: ROADMAP.
- **Seeing a find.** Closed hollows as a view of their own, ground points per m² as a picture, the Netherlands' older AHN flights, and ADAF as an optional second detector (5.5 GB, PyTorch). Source: ENHANCEMENTS.
- **Looking at tiles in bulk through the model router,** for areas too large for one chat. Source: ROADMAP.
- **A browser of the agent's own,** for publishers that refuse a program. Today a person opens the page in the Sources tab. Source: HANDOFF.
- **The first real result.** No search has yet sent a find to a records office and heard back. Source: PROVING_IT.

## 5. More ground and more records

- **Ground.** Sweden and Finland (free accounts Chris has not made), Poland, Spain's national 2 m model, more German states, Navarre's 0.5 m model, the UK's Admiralty surveys and NOAA's coastal lidar under water. Two surveys do not build, `ot:NM16_Dorshow` and `ot:NM10_Dorshow`. Source: ROADMAP, HANDOFF.
- **Records.** Answer keys from England's and the Netherlands' registers. The Archaeology Data Service, EAMENA and tDAR are not yet checked. Historic aerial photographs and CORONA need an account or a key. The National Register withholds site locations, so it adds little near mounds. Source: ROADMAP, HANDOFF.

## 6. Not yet checked by hand

The full list is under "Not verified" in [HANDOFF.md](HANDOFF.md). The ones a new user is most likely to meet:

- The whole tutorial from start to end.
- Dragging with a real mouse, and pinch and pan on a trackpad, on both systems.
- Reduce Motion with the Mac's own setting, a whole search with VoiceOver, and Narrator on Windows.
- Two sign-in refreshes at once, and the network going off during a download.
- Find and report back when usage runs out part-way.
- On Windows: a sign-in finished in the browser, a real API key, Claude Code, a second screen, and the map with thousands of finds.

## 7. Rough edges people see

- Publishers refuse programs, the public Overpass servers are often down, OpenAlex turns away keyless requests when busy, and the national services in England, Norway and Estonia are slow. Source: HANDOFF, Known problems.
- The literature reader could not open two papers on Lake Lahontan's levels. Source: ENHANCEMENTS.
- Tile seams on the map. The sidebar lists every old test chat, which buries the projects. Source: ENHANCEMENTS.
- The app is in English only. Source: ROADMAP.

## 8. The docs

- **Out of date.** HANDOFF's brief still says the repository is private and nothing is released. The loop index marks STUDY_LOOP as planned, though S1 to S3, S5 and S6 passed. ROADMAP calls PLAIN_LOOP the newest log. The README's platform line will be wrong at the first Windows release.
- **Against the project's own rules.** DEMO_LOOP's D7 entry gives a public place as a pair of coordinates, and D6 names the archaeologist. AGENTS.md keeps coordinates out of Markdown, and the other logs leave people unnamed.

## 9. Later

- Archaeoastronomy, with `horizon_profile` and `alignment_check`. Source: ROADMAP.
- A second field for open astronomy ([research/open-astronomy.md](research/open-astronomy.md)).
- A button that sends records to Notion. Source: HANDOFF.
