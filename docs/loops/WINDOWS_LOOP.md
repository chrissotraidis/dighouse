# Dighouse Windows loop: one app on Mac and Windows

Planned 2026-11-30. Nothing in it is built yet. Read [HANDOFF.md](../HANDOFF.md) first, and [PARITY.md](../PARITY.md), the list every release is checked against.

## Why this loop

After the public release, an archaeologist wrote to ask about sharing Dighouse with colleagues, some of whom may not have a Mac. Dighouse runs only on Apple silicon Macs. Chris asked whether archaeologists mostly use Windows or macOS, and asked for a Windows version with "complete parity" at every release: "they need to be like the same."

Most archaeologists work on Windows. No recent worldwide survey was found, and the regional ones agree.

- A 2012 survey of Australian archaeologists found 69% on Windows, 20% on a Mac and 11% on both. ([academia.edu](https://www.academia.edu/10315717/Surveying_the_Use_of_Technology_among_Australian_Archaeologists_a_Report))
- An Irish survey from about 2013 found about 91% on Windows and 7% on a Mac. ([iai.ie](https://www.iai.ie/wp-content/uploads/2025/04/IE_DISCO_2014_Ireland_national_report_english.pdf))
- ArcGIS Pro, the GIS most archaeology firms list, runs only on Windows. ([Esri](https://doc.esri.com/en/arcgis-pro/latest/get-started/arcgis-pro-system-requirements.html))

## Decisions

Assumed on 2026-11-30 so the plan could be written. Chris confirms or changes each before W1 starts.

- **One app for both systems.** The same screens and the same logic run on Mac and Windows. A second app written only for Windows was ruled out, because every feature would be built twice and the two would drift apart. Windows tools without the app were ruled out too, because Decide lives in the app.
- **The logic moves into Python.** Today the app's logic is in Swift: `AppState`, `ProjectStore`, `ChatModel`, `Engine` and `Setup` hold about 4,000 lines. It moves into a Python app server beside the tools. Python already runs the tools on both systems, and pytest can check the logic on both.
- **Thin screens and a thin window.** The screens are a web interface that shows the app server's state and sends a person's actions back. The window, the installer and a few system services come from [Tauri](https://v2.tauri.app/).
- **Windows on Intel and AMD first** (x86-64). Windows on ARM follows once its Python packages are checked.
- **The Swift app gets fixes only** until the Mac moves to the shared app (W6). New work goes into the Python tools or the shared app, so nothing is built twice. Work in the tools reaches the Swift app too.
- **One release for both.** The same version, from the same commit, on the same day. The rule is in [AGENTS.md](../../AGENTS.md), and it starts with the first Windows release.

## How the app is built

| Part | What it does | Written in | The same on both systems |
|---|---|---|---|
| Tools (`src/dighouse`) | The 65 archaeology tools, over the Model Context Protocol | Python | Yes |
| App server (`src/dighouse/app/`) | Starts the Codex engine (`codex app-server` over stdio, as `Engine.swift` does), prepares the tools with uv, keeps the projects list and settings, reads records for the screens, and answers the interface | Python | Yes |
| Interface (`desktop/ui/`) | Every screen | TypeScript, HTML and CSS | Yes |
| Shell (`desktop/shell/`) | The window, the installer, notifications, keeping the computer awake during a search, and the system's credential store | Tauri (Rust) | Small parts differ |

- **The connection stays on the computer.** The app server listens on 127.0.0.1 only and needs a new random token at each launch, so another program or a web page cannot drive it.
- **The engine is as tight as it is now.** Memories off, sandbox `workspace-write`, approval policy `never`, and only Dighouse's own tools approved ahead (`Engine.swift`, `ChatModel.swift`). If Windows cannot match this, the Windows release waits.
- **Text from outside stays text.** Web pages, PDFs and data services are untrusted. The interface shows their words as text and never runs or renders their HTML.
- **The design rules carry over.** `Theme`'s colours become CSS colours with the same names. `Controls.swift`'s buttons become components with the same names. [DESIGN.md](../DESIGN.md) applies to the shared app unchanged.

### What replaces each Mac-only part

| On the Mac now | In the shared app |
|---|---|
| MapKit maps (New project, a project's map) | A web map library such as MapLibre, with a tile source whose terms allow an app |
| SceneKit (Turn it in 3D) | A web 3D library such as three.js |
| WKWebView (the Sources tab) | The window's own web view |
| UserNotifications | Tauri's notification plugin |
| `beginActivity` to keep the Mac awake | The shell, on each system (`SetThreadExecutionState` on Windows) |
| UserDefaults (`com.chrissotraidis.dighouse`) | One settings file in Dighouse's folder, read from the old plist once when a Mac moves over |
| `keys.json` | The same file at first. The macOS Keychain and Windows Credential Manager later, together |
| A zsh login shell to find `codex`, `uv` and `claude` | Each system's own PATH and install folders |
| `tools-env/bin/dighouse-tools` | `tools-env\Scripts\dighouse-tools.exe` on Windows |
| The engine from `codex-aarch64-apple-darwin.tar.gz` | `codex-x86_64-pc-windows-msvc.exe.zip` on Windows, from the same release page ([Codex releases](https://github.com/openai/codex/releases)) |
| ⌘ shortcuts | Ctrl on Windows, with the same letters |

### Where files go

| What | Mac | Windows |
|---|---|---|
| Projects | `~/Dighouse` | `%USERPROFILE%\Dighouse` |
| The engine, the tools and settings | `~/Library/Application Support/Dighouse` | `%LOCALAPPDATA%\Dighouse` |
| Downloaded lidar | `~/.cache/dighouse` | `%LOCALAPPDATA%\Dighouse\cache` |

The app passes these folders to the tools in the variables that exist already: `DIGHOUSE_PROJECTS_HOME`, `DIGHOUSE_CACHE` and `DIGHOUSE_KEYS`.

### What the tools need for Windows

- `project.py` locks state files with `fcntl`, which Windows does not have. It needs a lock that works on both, such as `msvcrt.locking` on Windows.
- `history.py`, `national.py` and `project.py` write `~/Library/Application Support` into their paths. One function returns Dighouse's folder on each system.
- `project.py` keeps projects out of `/tmp`, which macOS empties, and out of iCloud. Windows needs the same for its temp folder and for OneDrive.
- `scripts/funnel.py` reads the projects list with the macOS `defaults` command. It reads the shared settings file instead.
- Projects keep a history with git when git is there (`project.py`). Windows often has no git, so a project there has no history until git is installed. Settings says so.

## Building and testing

- **On the Mac, day to day.** Tauri can build the Windows installer on macOS with `cargo-xwin`, NSIS and LLVM: `cargo tauri build --runner cargo-xwin --target x86_64-pc-windows-msvc`. Tauri calls this experimental. It makes the NSIS `.exe` installer only, because MSI needs WiX, which runs only on Windows. ([Tauri](https://v2.tauri.app/distribute/windows-installer/))
- **Release builds.** A GitHub Actions Windows runner builds the Windows installer from the release tag. The Mac disk image is built from the same tag with `app/scripts/release.sh` on Chris's Mac, which holds the Developer ID and the notary profile.
- **Checks on every pull request.** The offline tests run on Ubuntu, macOS and Windows runners. The interface's tests run on macOS and Windows against the app server, with a stand-in engine that replays a saved chat, so a check spends no model usage.
- **By hand.** Chris's Windows machine, and a new Windows user account for the first run. The Mac checks are as now.
- **Signing.** An unsigned Windows installer makes SmartScreen warn the person who opens it. Chris chooses a signing service or certificate before the first public Windows release.

## Goals

Each goal is done when its check passes on both systems. Record the date and what was seen in the Log.

| Goal | What | Check |
|---|---|---|
| W0 | **The tools run on Windows.** The fixes above, a Windows job in `checks.yml`, and a short page on searching from Claude Code or Codex on Windows, for anyone who needs it before the app. | Offline tests pass on the Windows runner. `scripts/smoke_test.py` and one search through Codex or Claude Code run on Chris's Windows machine. |
| W1 | **The app server.** Engine start, setup, the projects list and settings move from Swift into Python. The Swift app is unchanged. | Pytest drives a chat to a tool through the stand-in engine on all three runners. On Chris's Mac and Windows machine, the server starts the real engine and a tool answers. |
| W2 | **The window and the first screens.** The Tauri shell, the welcome guide, Home and a chat. | The guide finished on a new account on each system, with ChatGPT, an API key and Claude. |
| W3 | **The first real use.** What is this?, a project's map, slices and Decide. | The Poverty Point starting point opened, a slice cut and a find decided, on each system. |
| W4 | **Everything else in PARITY.md.** | Every row checked on both systems. |
| W5 | **Installers and one release.** The disk image and the NSIS installer from one tag, in one GitHub release. The update check offers each system its own file. | Installed and opened on a new account on each system. A faked newer version shows the right file. |
| W6 | **The Mac moves to the shared app.** The projects list, look, text size, model and keys are read from the 0.2.1 settings once. The Swift app is moved aside. | A Mac holding 0.2.1 data opens with every project, key and setting in place. |
| W7 | **What the archaeologist asked for.** Heights above sea level on slices and under the pointer, and the ground shaded at a chosen height, to follow an old lake level. A place studied without a search for finds. The ground exported as heights alone for QGIS or ArcGIS. A picture to share, with no coordinates in it. A question after a first search on how it went. | Each one used on both systems. |

W7's parts in the tools can land before W4, because they reach the Swift app through the tools too. None of W0 to W7 changes how finds are made. If one does, the blind tests run again and must be no worse.

## Not checked yet

- Whether Codex's sandbox on Windows matches `workspace-write` on the Mac.
- Whether `codex app-server` over stdio behaves on Windows as on the Mac. One report says it opens a console window for each tool server started through `npx` or a `.cmd` file. ([openai/codex #48023](https://github.com/openai/codex/issues/48023))
- What Claude Code needs on Windows, and where it is installed.
- Whether rasterio, laspy with lazrs, pyproj and pypdfium2 install on Windows on ARM.
- How long uv takes to prepare the tools on Windows, with antivirus scanning each file.
- The cost of signing the Windows installer.
- A map tile source whose terms fit, for MapLibre.

## Log

Nothing built yet.
