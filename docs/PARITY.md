# Parity

Dighouse for Mac and Dighouse for Windows are one app. Before every release, each row here is checked on both systems in the running app, and the date goes in the row. A release ships only when every row says **Works** on both, unless Chris has said otherwise in writing. The rule is in [AGENTS.md](../AGENTS.md). The plan for Windows is [WINDOWS_LOOP.md](loops/WINDOWS_LOOP.md).

**Works** means seen working in the running app on that system. **Not built** and **Not checked** mean what they say. A new feature adds its row in the same pull request that adds the feature.

## Allowed differences

The same feature, done in each system's own way:

- ⌘ on the Mac and Ctrl on Windows, with the same letters.
- Folder names (`~/Library/Application Support` and `%LOCALAPPDATA%`).
- The installer (a disk image on the Mac, a Velopack `Setup.exe` on Windows). The Windows file is unsigned until a signing service is set up, so Windows asks the person to confirm the first time.
- Maps and 3D drawn with each system's means (MapKit and SceneKit on the Mac, MapLibre and three.js in WebView2 on Windows).
- The screen reader (VoiceOver and Narrator) and the system's setting for less motion.

## The list

The Mac column says what 0.2.1 has, or the date a newer feature was seen working. The Windows column is filled in as the Windows app is built ([WINDOWS_LOOP.md](loops/WINDOWS_LOOP.md)).

| Feature | Mac | Windows | Last checked |
|---|---|---|---|
| Install, open, and the update check | In 0.2.1 | Not built | |
| Welcome guide: the engine and tools set themselves up | In 0.2.1 | Works (2026-12-01) | |
| Sign in with ChatGPT, an OpenAI API key, or Claude through Claude Code | In 0.2.1 | Built. Seen: an existing ChatGPT sign-in is used, and the three choices show. Not seen: a sign-in finished in the browser, a real key, Claude Code | |
| The engine's sandbox and approvals | In 0.2.1 | Built (2026-12-01). The app starts the engine with the Mac's settings and `windows.sandbox="unelevated"`. Seen from a script against the real engine: a write inside the chat's folder worked, and a write to the home folder was refused. Not seen from the running app | |
| Home: Find something, Start your first project, Places to start, Test it blind, Waiting for you | In 0.2.1 | Built in part (2026-12-02). Seen: Home for a first visit and for someone coming back, Find something's sheet with How long, Places to start (known sites, and open surveys from the live catalog) making a project, Start your first project up to its second step, Where you left off, and Waiting for you as leads and by project. Left: Test it blind and Decide are not built; the map of where open data reaches is not on Home yet | |
| What is this? | In 0.2.1 | Works (2026-12-01): a place typed on Home, a quick look with the real engine, the two views in the chat. Search this properly was not pressed | |
| New project: the map of open lidar, surveys and searched areas | In 0.2.1 | Built in part (2026-12-02). Seen: the form (name, question, a place by name, size, edges, the open data that covers the area, the folder) and Create, from Places to start. Left: the map itself, so an area cannot be clicked | |
| A search shown live on the map, with the strongest leads | In 0.2.1 | Works (2026-12-02): tiles lit by verdict, finds arriving, and the strongest so far, during two real searches. A tile's glow and a new pin's pulse are not drawn | |
| Find and report back, and timed sessions | In 0.2.1 | Built (2026-12-02). Seen: Find and report back running as a goal with its bar and Stop, in a blind test with the real engine. Not seen: a timed session started and ended, and the report opening by itself at the end of a search outside a test | |
| Calibration and blind tests with a scorecard | In 0.2.1 | Built in part (2026-12-02). Seen: the ten known sites with the last score on each, and a test at Mound City Group run by the real engine to its scorecard, 19 of 19. Not seen: calibration | |
| Slices, second opinions, map checks and old maps | In 0.2.1 | Built in part (2026-12-02). Seen: a slice cut from a line on the map; a second opinion asked from a record with the real engine, answered by another model and written to the record; a record's checks listed with their buttons. Not seen: a map check run from its button, old maps | |
| Slices give heights above a named datum, how much they are stretched, and a table to save (STUDY_LOOP S1) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Your own points from a CSV, on the map and on slices (STUDY_LOOP S2) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Follow a height: the ground below it shaded on the map (STUDY_LOOP S3) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| New project takes typed coordinates and lists the open lidar there, saving nothing (STUDY_LOOP S5) | Works (2026-12-01, not released) | Works (2026-12-02): typed into the form's place box; there is no map to show the place on yet | |
| Export the ground as GeoTIFF heights and your points as GeoJSON (STUDY_LOOP S6) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Slices open large, with Auto, ×1, ×2, ×5 or ×10 for the stretch (DEMO_LOOP D2, D3) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Follow a height takes a typed height (DEMO_LOOP D4) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| The window reopens where it was closed, on any attached screen (DEMO_LOOP D1) | Works (2026-12-01, not released) | Works on one screen (2026-12-01). A second screen was not tried | |
| The literature search and the Sources tab | In 0.2.1 | Built in part (2026-12-02). Seen: the Sources tab with what was read, a page opened inside the app, and Back to the list. Not seen: a literature search run, and Give this page to the agent | |
| Decide: close views, ranks, For and Against, keys, Agree in bulk, Done with Undo | In 0.2.1 | Built in part (2026-12-02). Seen: a find with its rank, suggestion and checks; a decision with its reason written to the record; Agree in bulk; Done with Undo. Left: the nine close views, For and Against, the two flights and the old maps on the find's card. The keys (N, M, P, R, S, Return, Ctrl+Z) are wired and were not pressed | |
| Compare two flights | In 0.2.1 | Not built | |
| Turn it in 3D | In 0.2.1 | Not built | |
| Mark a spot, and Ask the agent about it | In 0.2.1 | Built (2026-12-02). Seen: a spot marked on real ground became a find in the person's name and its checks were asked for, with the stand-in engine as the agent. Not seen: the agent's part with the real engine, and an area marked with a box | |
| A project's Map, Records, Notes, Sources and Data tabs | In 0.2.1 | Works (2026-12-02), on real lidar at Poverty Point fetched by the real engine, with the project's own page (the next step, what was found, its chats, the search so far, its folder). Left: 3D, Export project as a zip, and the folder's history in git | |
| A lead's progress, and the letter to the records office | In 0.2.1 | Built (2026-12-02), not seen: the steps show on a record decided worth reporting, and the letter is a button on Data. Neither was pressed | |
| Export finds as GeoJSON, under `private/` | In 0.2.1 | Works (2026-12-02) | |
| Chat: `/` commands, `@` mentions, ⌘K, the usage dial, Stop | In 0.2.1 | Works (2026-12-01). The dial opens Settings, whose account page is not built yet | |
| The Toolbox | In 0.2.1 | Not built | |
| Settings: accounts, models, How it runs, keys, Space used with Clear | In 0.2.1 | Built in part (2026-12-02). Seen: the six parts, and Account and models with who is signed in, the dial, your name, the model, thinking effort and the second-opinion model. Built and walked by the interface test: Data and keys with the folders and what leaves the PC, and About with the versions and the welcome guide. Left: Claude's account, checking a second model, the free keys, Space used with Clear, Tools, How it runs, and the check for new versions | |
| Three looks and five text sizes | In 0.2.1 | Works (2026-12-01) | |
| Notifications when a search is done | In 0.2.1 | Not built | |
| Staying awake while a search runs | In 0.2.1 | Not built | |
| Report a problem, with coordinates taken out | In 0.2.1 | Not built | |
| Projects kept out of temporary and synced folders | In 0.2.1 | Not built | |
| A project's history in git | In 0.2.1 | Not built | |

## Before a release

1. Build both from the same tagged commit, with the same version number.
2. Run the offline tests on the macOS and Windows runners, and the interface's tests on both.
3. Install each build on a new user account and finish the welcome guide.
4. Check every row on both systems, and put the date in the last column.
5. Publish both files in one GitHub release.
