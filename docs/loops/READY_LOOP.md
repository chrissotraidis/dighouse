# Dighouse ready loop: can a newcomer download it and use it?

Started 2026-12-03. Run it after any change people will notice, and before pointing anyone at the release. It takes about an hour on Chris's Windows PC. Read AGENTS.md first. Each pass adds an entry to the Log: what was checked, what was found, what was fixed, what is left.

## Why this loop

Every pass so far found something a newcomer would trip on: the window that would not drag, icon buttons that ignored a mouse click, a first run that took five minutes while promising one, a guide with no Windows in it. The interface tests press buttons through UI Automation, which a lost mouse click does not show, so this loop uses the mouse itself.

## The checks

| # | Check | How | Passes when |
|---|---|---|---|
| R1 | **Every button answers a mouse click** | The Debug build with the stand-in engine on the shared test project (`tests/fixtures/shared/project`), at 1500 by 950. A sweep clicks each button of a screen with real mouse input and compares what is on screen before and after. Screens: the sidebar and top bar, Home, the project page with each tab, Decide, the Toolbox's three tabs, New project, Settings' six parts. It skips buttons that delete, publish, report, open a browser or a file picker, or start a run; those are pressed by hand once. | No button leaves the screen unchanged, apart from one pressed where it already is (Home on Home). |
| R2 | **The window moves and sizes** | `WindowTests` (real mouse), and a drag of the top bar by hand on the installed copy. | It passes, and the window moves, maximizes on a double click and restores. |
| R3 | **A newcomer's first run** | The installed copy on an empty home (`DIGHOUSE_HOME`), with no uv on the PATH and an empty uv cache (`UV_CACHE_DIR`), timed from launch to the sign-in choices. | The engine and tools set themselves up, the words on screen say how long it takes, and the three ways to sign in show. Signing in needs a person and is in "Left". |
| R4 | **The download** | The latest release page: the Windows file is the build from `main` (its version names the commit), `SHA256SUMS` covers every file, and a download of `releases/latest/download/DighouseApp-win-Setup.exe` has that SHA-256. | All three hold, and the notes say which commit each file is from. |
| R5 | **The words a newcomer reads** | README (Download and set up, Questions), GETTING_STARTED, SETUP, CONTRIBUTING, SECURITY, the issue forms and the repository's description, read as someone on Windows and as someone on a Mac. | Nothing says Mac where both are meant, every Windows step is there, and nothing claims what was not checked. |
| R6 | **Every outside link** | Each `https://` link in those files, fetched with a browser's user agent. | Each answers. A site that refuses scripts (403) is opened in a browser by hand. |
| R8 | **An update over an open copy** | `windows\scripts\package.ps1`, then `windows\scripts\check-update.ps1`: the build packed twice under a test name, the first installed and opened on an empty home, the second's installer run while it is open. | It installs, and the test copy is uninstalled again. |
| R7 | **Both apps the same** | `uv run pytest -q tests/test_windows_parity.py`, `scripts/words_parity.py --check` and PARITY.md's rows not Works (`scripts/release.py publish vX --dry-run` lists them). | The tests pass, and the rows not Works are in "Left". |

Fix what a check finds in a pull request, with the checks green. If the Windows app changed, build the installer from `main` and put it on the release page (R4 again).

## Tools on Chris's PC

Under `D:\DighouseDev\tmp`: `frame\frame.ps1` (place a window, drag, double click, click, take its picture, by process id), `frame\uia.ps1` (press by name, list names), `ready\launch.ps1` (the Debug build on the test project), `ready\sweep.ps1` (R1, one screen per run), `ready\links.ps1` (R6). They act on one process id, so Chris's own copy is left alone.

## Log

Newest first.

- **2026-12-03, second pass: a QA system.** Branch `codex/qa`. docs/QA.md now says what checks both apps on every pull request and what is run on each system before a release, with `windows\scripts\qa.ps1` and `app/scripts/qa.sh`.
  - **R1 is automatic now.** `SweepTests` clicks every button of the main screens with the mouse itself: the project and its five tabs, Home, the Toolbox's three tabs, New project, Settings' six parts, the sidebar, the top bar and Decide. It runs on every pull request as its own job. A click that opens a dialog counts, and the dialog is closed; Windows' file pickers belong to PickerHost, so they are looked for there.
  - **Found: three shortcuts listed but not wired.** /help on Windows promised Ctrl+R (Decide), Ctrl+Shift+R (the research record) and Ctrl+Shift+E (export); none did anything. They work now, as on the Mac (Ctrl+Shift+E runs the export on the project's Data tab, which says how it went). A test fails when a listed letter is not wired, and `TheMenuShortcutsListedOnWindowsWork` presses all three.
  - **Found: an update over an open copy failed.** The new version's installer closed Dighouse, then could not replace its folder, and left the old version (exit 1). The programs Dighouse starts (the engine, the tools, uv) inherited its working folder, inside the app's own, and kept running. They now start in Dighouse's data folder, the app moves there itself at start, and uv is given `--project` instead of `--directory`. Seen: the same test passes now (R8). A copy installed before this fix still holds its folder while open, so the release notes say to close Dighouse before installing a newer version; closing it stops its engine and tools.
  - **Found: the words check counted comments.** "Open Decide" sat in a C# comment, so the check passed while the Windows button was missing. It reads code only now; five Mac texts it then found are allowed, with reasons (file dialogs' message lines, a Mac folder, Apple Maps).
  - **Checked and fine.** Drag and drop onto the message box and the Data tab, on both. The Mac's taps that are not buttons each have a Windows twin. Settings' button goes back where you were when Settings is open, on both: by design.
  - **Left.** The Mac has no interface tests or sweep; its screens are pressed through by hand before a release. Nothing compares the two apps' pictures.
- **2026-12-03, first pass (about an hour).** Branch `codex/ready`.
  - **R1, the mouse.** Every button answered a real mouse click on the project page (30, its Map tab included), the sidebar and top bar, Home, the Toolbox's three tabs (10, 16 and 17) and Settings' Account and models (12). Settings' other parts and a change of look were pressed by hand. In Decide the nine close views, the slice's direction, Show on the map, a decision, Skip and the way back answered. **Found:** the count in a project's top bar ("5 need you · 2 to agree with") did nothing on Windows; on the Mac it opens Decide. It is a button now, with the Mac's tip, and was seen opening Decide. The sweep could not move between Settings' parts by name, so those were pressed by hand; it also reads the buttons under an open sheet, which correctly do nothing.
  - **R2.** `WindowTests` passes in the interface tests.
  - **R3, R4.** Done on 2026-12-03 by the newcomer pass (WINDOWS_LOOP Log): about five minutes to the sign-in choices with no uv on the PC; the release's Windows file was the build from `65e8489` and its download matched. Since the app changed here, the file is built again from `main` once this merges, and checked the same way.
  - **R5, the words.** The bug form asked only for a macOS version and the Mac's menu; it now asks for the computer and its system, and points to Settings, About. CONTRIBUTING called Dighouse a macOS app; it now names both apps, how to build the Windows one, and that a change goes into both. SECURITY said "your Mac"; it now says your computer and names the Windows twins of the sandbox settings. The README now says Windows on ARM runs under emulation and has not been tried. The repository's description and topics already name Windows. The release page opened on "your Mac" and an Install heading with the Mac's steps alone; its headings now say which system.
  - **R6, links.** 61 outside links; 58 answered at once and hoydedata.no on a second try. Historic England's list refuses scripts (403) and the USGS page on historical maps timed out twice; neither was opened in a browser.
  - **R7.** The parity tests pass. Four rows are not Works on both: signing in from a fresh install, Publish privately and a real key (Chris), and the window on a second screen.
  - **Left.** A person: sign in, a real key, Publish privately, a second screen, the two links in a browser, and the unsigned-file warning from a browser download. Swept by no one yet: the Records, Notes, Sources and Data tabs' own buttons, New chat and Find a chat, and the buttons that start a run (pressed once each by the stand-in engine in the sweep). The Mac app was not run in this pass.
