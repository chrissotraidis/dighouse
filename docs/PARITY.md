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
| Install, open, and one-click verified update (SAFE_LOOP S5) | Works (2026-12-09, not released) | Works in 0.2.1 (`DighouseApp-win-Setup.exe`); update check wired, 0.3.0 port pending | |
| Welcome guide: the engine and tools set themselves up | In 0.2.1 (updated 2026-12-09 for Claude-only) | Works (2026-12-01). As a newcomer (2026-12-03): the installed copy, on an empty home with no uv on the PC and nothing cached, fetched the engine and uv itself and had the 68 tools ready in about five minutes, about 330 MB downloaded; then the three ways to sign in showed | |
| Sign in with ChatGPT (Codex), Claude (native Claude Code harness), OpenAI API key, or Anthropic API key; direct local MCP tools server needs zero Codex for Claude-only users (SAFE_LOOP S1–S3, S10–S13) | Works (2026-12-09, live verified on GPT-6.1 Terra and Claude Haiku 5.5) | Pending Windows port (`SAFE_LOOP`) | |
| Isolated Codex auth and proxy-free config; unattended timed sessions gated to API keys (SAFE_LOOP S1, S4) | Works (2026-12-09, live verified) | Pending Windows port (`SAFE_LOOP`) | |
| Per-project API dollar spend cap, cached-token accounting and live spend readout (SAFE_LOOP S8) | Works (2026-12-09, offline verified) | Python ready (`spend.py`); UI pending Windows port | |
| Local vision model setup (Ollama, LM Studio, MLX) for free offline screening and second opinions | Works (2026-12-09, offline verified) | Python ready (`review.py`, `triage.py`); UI pending Windows port | |
| Provider-agnostic Python agent loop over official OpenAI, Anthropic and local APIs (SAFE_LOOP S9) | CLI ready (`dighouse-agent`, offline verified) | CLI ready (`dighouse-agent`, not checked on Windows) | |
| The engine's sandbox and approvals | In 0.2.1 | Works (2026-12-02): from a chat in the running app with the real engine, a write inside the chat's folder worked and a write to the home folder was refused. The engine starts with the Mac's settings and `windows.sandbox="unelevated"`. Approvals were not seen: the engine never asks, as on the Mac | |
| Home: Find something, Start your first project, Places to start, Test it blind, Waiting for you | In 0.2.1 | Works (2026-12-02): Home for a first visit and for someone coming back, Find something starting a timed session, Places to start making a project, Start your first project up to its second step, Test it blind run to its scorecard, Where you left off, Waiting for you opening Decide, and the map of where open data reaches on its third tab. Nearest towns come from OpenStreetMap, where the Mac asks Apple | |
| What is this? | In 0.2.1 | Works (2026-12-02): a place typed on Home, a quick look with the real engine, the two views in the chat, and Search this properly making the project and starting Find and report back | |
| New project: the map of open lidar, surveys and searched areas | In 0.2.1 | Works (2026-12-02): the world map with where open data reaches, a place found by name, a click moving the area, the open data under it, and Create making a project whose ground the real engine then fetched. Drawn with MapLibre on OpenFreeMap; there is no photo layer | |
| A search shown live on the map, with the strongest leads | In 0.2.1 | Works (2026-12-02): tiles lit by verdict, finds arriving, and the strongest so far, during two real searches. A tile's glow and a new pin's pulse are not drawn | |
| Find and report back, and timed sessions | In 0.2.1 | Works (2026-12-02): Find and report back from Search this properly, and a 30-minute timed session from Find something, each started in its own project by the real engine and ended with Stop, which cleared the goal and Working. Not seen: a timed session running to its end, and the report opening by itself at the end of a search outside a test | |
| Calibration and blind tests with a scorecard | In 0.2.1 | Works (2026-12-02): the ten known sites with the last score on each, and a test at Mound City Group run by the real engine to its scorecard, 19 of 19. Calibration has no screen of its own on either system: during a real search at Chillicothe the agent calibrated at Mound City on the same Ohio survey and scored 19 of 19, seen in its files. That test went into a folder one level down, so the sidebar does not list it | |
| Slices, second opinions, map checks and old maps | In 0.2.1 | Works (2026-12-02): a slice cut from a line on the map; a second opinion asked from a record with the real engine and written to the record; a map check run again from a record's button by the real engine, which then wrote its suggestion; old maps arriving by themselves on a find's card | |
| Slices give heights above a named datum, how much they are stretched, and a table to save (STUDY_LOOP S1) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Your own points from a CSV, on the map and on slices (STUDY_LOOP S2) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Follow a height: the ground below it shaded on the map (STUDY_LOOP S3) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| New project takes typed coordinates and lists the open lidar there, saving nothing (STUDY_LOOP S5) | Works (2026-12-01, not released) | Works (2026-12-02): typed into the form's place box; there is no map to show the place on yet | |
| Export the ground as GeoTIFF heights and your points as GeoJSON (STUDY_LOOP S6) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Slices open large, with Auto, ×1, ×2, ×5 or ×10 for the stretch (DEMO_LOOP D2, D3) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| Follow a height takes a typed height (DEMO_LOOP D4) | Works (2026-12-01, not released) | Works (2026-12-02) | |
| The window reopens where it was closed, on any attached screen (DEMO_LOOP D1) | Works (2026-12-01, not released) | Works on one screen (2026-12-01). A second screen was not tried | |
| Moving, resizing and zooming the window: drag the top bar, double click it to zoom, resize from any edge (FRAME_LOOP) | In 0.2.1 | Works (2026-12-02): dragged from anywhere empty along the top bar and above the sidebar, and along the welcome guide's top; a double click there maximizes and another restores, also with clicks 400 ms apart; every edge and corner resizes; the buttons in the top bar answer a mouse click. Seen with a mouse on this PC at 125%, and by `WindowTests`. Not seen: through Jump Desktop, or at another display scale | |
| Full screen, over the Dock or the taskbar: the green button or ⌃⌘F on the Mac, F11 on Windows, listed in /help | In 0.2.1 (macOS's own) | Works (2026-12-03): F11 fills the screen over the taskbar and F11 again gives the window back at its size, seen on this PC and by `ResizeTests` | 2026-12-03 |
| The literature search and the Sources tab | In 0.2.1 | Works (2026-12-02): a literature search asked in a project's chat, run by the real engine, every source logged as read, not relevant or could not open; the Sources tab with what was read, a page opened inside the app, Back to the list, and Give this page to the agent | |
| Decide: close views, ranks, For and Against, keys, Agree in bulk, Done with Undo | In 0.2.1 | Works (2026-12-02): a find with its rank, suggestion and checks; the nine close views on keys 1 to 9; For and Against; the slice turned with D; a decision with its reason written to the record; Agree in bulk; Done with Undo. Keys pressed by the interface test: S, Left, M, Escape and 1 to 9; Escape with no choice pending closes Decide | |
| Compare two flights | In 0.2.1 | Works (2026-12-02): on a find's card in Decide the tools compared two dated USGS flights by themselves (2013 and 2019) and filed the answer; the two flights showed side by side with a divider that followed the pointer, the change map beside them and the heights below. The find was a made-up mark moved, in a copy of a project, to ground two flights cover | |
| Turn it in 3D | In 0.2.1 | Works (2026-12-02): a find's ground turned with the pointer and the wheel, stretched ×4, and Close back on the same find. Drawn with three.js | |
| Mark a spot, and Ask the agent about it | In 0.2.1 | Works (2026-12-02): a spot marked on real ground at Chillicothe became a find in the person's name, its slice and map check came back, and the real engine suggested what it is. From the map's card, 3D opened its ground. Not seen: an area marked with a box | |
| A project's Map, Records, Notes, Sources and Data tabs | In 0.2.1 | Works (2026-12-02), on real lidar at Poverty Point and Chillicothe fetched by the real engine, with the project's own page (the next step, what was found, its chats, the search so far, its folder and its history), and Export project as a zip (28 KB, without private/ or data/) | |
| Publishing a project to GitHub | In 0.2.1 | Built (2026-12-02). Seen: the panel up to the question before it publishes, then Cancel. Not pressed on purpose, so nothing was sent to GitHub | |
| A lead's progress, and the letter to the records office | In 0.2.1 | Works (2026-12-02), with the stand-in engine: a lead marked Sent to the office and taken back, and the letter's chat started from Data | |
| Export finds as GeoJSON, under `private/` | In 0.2.1 | Works (2026-12-02) | |
| Chat: `/` commands, `@` mentions, ⌘K, the usage dial, Stop | In 0.2.1 | Works (2026-12-02): commands, mentions, Ctrl+K, the dial opening the account page, Stop, a failure with Try again, and Edit and send again with the real engine | |
| The Toolbox | In 0.2.1 | Works (2026-12-02): its parts, the data sources with their status, the walk through one real search, and Size up a place run by the real engine | |
| Settings: accounts, models, How it runs, keys, Space used with Clear | In 0.2.1 | Works in part (2026-12-03): the six parts; Claude's account saying how Claude Code stands; Check on a second model answered by the real 6.1 Terra; Space used, and Clear on a cache of made-up files, which emptied only the part pressed, kept its folder and said "Freed 2.1 MB"; a made-up OpenAlex key refused by OpenAlex itself, the box kept open and nothing saved; Tools found by a word; How it runs; and the row for new versions. Not seen: a Claude Code sign-in, and a real key accepted | |
| Three looks and five text sizes | In 0.2.1 | Works (2026-12-01) | |
| Notifications when a search is done | In 0.2.1 | Works (2026-12-02): the installed copy, minimised during a real search, sent "The search report is ready"; minimised while second opinions ran on a copy of a project (the stand-in engine as the second model), the app sent "Second opinions are in". Windows recorded both. The note on screen was not looked at | |
| Staying awake while a search runs | In 0.2.1 | Works (2026-12-02): while the agent worked the app held the PC awake, and let go when it closed; Windows' own answer to the app, kept in perf.log, shows the hold. Found on the way: the timer behind it stopped by itself, so the PC had never been held; fixed, with an interface test | |
| Report a problem, with coordinates taken out | In 0.2.1 | Works (2026-12-02): Report… on About opened the browser at GitHub, which asks to sign in first and then goes to a new issue on this repository, filled in with the versions, the engine and the models; the coordinates are taken out by a test read by both apps. The line for Windows now reads "Windows 10.0 (build 26300)": before, the filter took the build out as if it were a coordinate. Not seen: the issue form after signing in, since the browser here is not signed in to GitHub | |
| Projects kept out of temporary and synced folders | In 0.2.1 | Works (2026-12-02), from the tools: a project asked for in Temp went to `~\Dighouse`, and one asked for in OneDrive Documents was refused with the reason. Home's offer to move projects out of OneDrive was not seen | |
| A project's history in git | In 0.2.1 | Works (2026-12-02): each project the real engine made here has its history, and the project page lists it. A project on a drive that does not record owners (D: here) now keeps its history too, seen from the tools in a shell without the checkout's settings | |

## Before a release

One release holds both apps, built from one commit under one version. Both apps' update checks read GitHub's latest release, so a release with one app's file would tell the other system's users about a version they cannot get.

1. Give both apps the new version in one pull request: `CFBundleShortVersionString` (and `CFBundleVersion` one higher) in `app/Info.plist`, and `<Version>` in `windows/Dighouse.App/Dighouse.App.csproj`. A test fails while they differ.
2. Run the QA for each system ([QA.md](QA.md), "Before a release"). Check every row on both systems in the running app, and put the date in the last column. Install each build on a new user account and finish the welcome guide.
3. `uv run python scripts/release.py start v0.3.0` makes a draft release for the tip of `main` under your name and pushes the tag. The Release workflow builds the Windows installer from it and adds it to the draft. `--dry-run` checks first.
4. On the Mac, at the same tag: `DIGHOUSE_NOTARY_PROFILE=<name> app/scripts/release.sh`, then `uv run python scripts/release.py draft v0.3.0 app/build/Dighouse-0.3.0.dmg`.
5. Write the notes on the draft, then `uv run python scripts/release.py publish v0.3.0`. It refuses until the draft holds both files, the notes are written, and every row says Works on both (`--known-gaps` only when Chris has said so in writing). It writes `SHA256SUMS` and publishes the release as the latest. `--dry-run` checks without publishing.

0.2.1 is the one exception: its Windows file was added on 2026-12-02, built from `main` after the Mac's, and replaced on 2026-12-03 by a build from `main` that fixes moving the window, icon buttons and the first-run words (the release notes give its SHA-256). The next release brings both back to one commit.
