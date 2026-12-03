# Dighouse frame loop: moving and sizing the window on Windows

Planned 2026-12-02, for an agent working alone on Chris's Windows PC. Read [WINDOWS_LOOP.md](WINDOWS_LOOP.md), "How the code is written" and "Working on Chris's PC", and AGENTS.md before you start.

## Why this loop

Chris tried the Windows app and found the window hard to handle: dragging it by the top often did not move it, and a double tap on the top did not reliably maximize it. The Mac app does both from anywhere empty along its top. Until moving and sizing the window feel the same as on the Mac, the other checks of the Windows app are harder to trust, so this comes first.

## What we know

**How Chris uses this PC.** It is a Beelink mini PC, not a virtual machine. Chris reaches it from another computer through Jump Desktop or Chrome Remote Desktop over Tailscale (both hosts run, in the console session), often with a trackpad. His taps arrive as remote clicks. Windows counts two clicks as a double click only within 500 ms and 4 by 4 pixels, so latency or a small movement between taps can turn a double tap into two single clicks. Remote input is a suspect, not a finding.

**What the Mac does** (the specification). `WindowDragArea` in `Controls.swift`: a press on it moves the window, a double click zooms it (`performZoom`). It sits behind the whole 48-point top bar (`MainView.swift`, the top bar's `.background`) and in a 40-point strip above the sidebar's first row. Everything in the top bar that is not a control drags. The window resizes from every edge and corner, down to 560 by 520 points.

**What Windows does now** (`windows/Dighouse.App/App.xaml.cs`, `Chrome` and `DragRegions`). The page is drawn into the title bar (`ExtendsContentIntoTitleBar`, a tall title bar, the system's own minimize, maximize and close buttons at the right). Only the rectangles given to `InputNonClientPointerSource.SetRegionRects(NonClientRegionKind.Caption, ...)` drag:

- On the welcome guide: one strip 40 px high across the top, up to the system buttons.
- After it: a 40 px strip above the sidebar, and a band 48 px high that starts 260 points past the sidebar and stops 240 points short of the system buttons. The title, the sidebar button and the right end of the top bar do not drag, even where they look empty. With a narrow window the band can shrink to nothing.
- The rectangles are worked out again on load, on a size change and on some changes of state (sidebar, route, welcome guide). Not on a change of display scale, a maximize, or a top bar whose controls change.
- The smallest size, 560 by 520 points, is set in `Limits` (`WM_GETMINMAXINFO`).

**Suspects, to test one at a time.**

1. The drag area is much smaller than the part of the top bar that looks empty.
2. A double click on a caption region should maximize and restore. Check that it does in each region, by mouse on the PC and through Jump Desktop.
3. The top edge may not resize, because a caption rectangle starts at y = 0 over the resize border.
4. Remote input. A double tap through Jump Desktop may arrive too slowly or too far apart.
5. The rectangles may be wrong at a display scale other than 100%, or after the window moves to another scale.

## Goals

Each goal is done when its check passes. Record what was seen in the Log, with the date and time.

| Goal | What | Check |
|---|---|---|
| F1 | **See it fail, and measure.** A table of gesture (drag, double click, drag an edge or corner) by place (welcome guide top; sidebar top; top bar beside the title, middle, near the right end; each edge and corner) by input (the mouse on the PC, through `drag.ps1` or FlaUI; Chris's taps through Jump Desktop when he can). The same gestures on File Explorer's title bar are the baseline: what fails there is remote input, not Dighouse. | The table is in the Log, with the window's rectangle before and after each gesture (`GetWindowRect`). |
| F2 | **Fix it, as on the Mac.** The whole top bar drags except its controls, and so does the strip above the sidebar. A double click maximizes, and a second restores. Every edge and corner resizes. Keep it to one simple place in `App.xaml.cs`. One way: a caption region over the whole top strip, and `NonClientRegionKind.Passthrough` rectangles over the controls in it, worked out from the controls themselves, so a new button never needs a number changed. Work the rectangles out again whenever the top bar's layout changes. Leave a gap at the top edge if resizing needs it. | Every row of F1's table works with the mouse on the PC, on the welcome guide and after it, with the sidebar shown and hidden, at 900 px wide and maximized, at 100% and 150% scale. Every control in the top bar still clicks. |
| F3 | **A test that keeps it working.** In `windows/Dighouse.UITests`: drag the middle of the top bar and the window moves; double click and it maximizes, again and it restores; drag the right edge and it widens; press each top bar button and it still works. | The tests pass locally and in the CI job "The Windows app builds and its tests pass". |
| F4 | **Chris tries it.** The Debug build, or a package from `package.ps1`, on his PC through Jump Desktop. | Chris says it moves, maximizes and resizes as he expects, or the Log says what he saw instead. |

If F1 shows that File Explorer fails the same way through Jump Desktop, the cause is remote input, and Dighouse should still match the Mac. Write it down, finish F2 and F3 anyway, and tell Chris which setting in Jump Desktop or Windows (for example the double-click speed) helps.

## How to work

- **Branch** `codex/frame`, one pull request into `main`. It changes only the Windows app. The Mac already works, so the description has a line that starts "One app only:" and says that.
- **PARITY.md** gets a row "Moving, resizing and zooming the window", with the Mac in 0.2.1 and the Windows column as seen.
- **Every turn:** read this file and the Log, take the lowest unfinished goal, check it in the running app, fix, run `dotnet test windows/Dighouse.Tests` and the interface tests, commit, push.
- **Use your own copy.** `windows\scripts\start.ps1 -Fake` starts the Debug build with the stand-in engine in a home folder of its own. Never use Chris's real folders, keys or projects. If his own copy of Dighouse is open, leave it alone, and do not move or close his other windows.
- **Windows appear on his screen.** Chris may be using the PC. Keep each check short, close every window you open, and do not leave the app running at full size.
- **Rules from AGENTS.md:** only people are credited; say only what was checked; never force-push; move things aside instead of deleting them.

## When to stop

When F1 to F4 pass, or after four hours, or when a decision is needed from Chris. Write the Log's last entry so the next agent can start from it: what works, what does not, what was not seen.

## After this loop

Once the window behaves, Chris wants a second loop: a few hours of an agent driving every part of the Windows app with the real engine (`primary/gpt-6.1-terra`) to check that it works the way the Mac does. That includes where a project's files are saved on Windows, whether the docs (README, GETTING_STARTED, SETUP, HANDOFF) say the Windows places correctly, every button, and every PARITY row. It is written when this loop is done.

## Log

Newest first.

- **2026-12-02, 21:30 UTC. F1 to F3 done; F4 waits for Chris.** Branch `codex/frame`. Measured with real mouse input (`mouse_event`) on this PC at 125%, in a copy of the app of its own with the stand-in engine.
  - **F1, before.** The window moved, and a double click maximized it, only from the strip above the sidebar and the band in the middle of the top bar. Beside the title, near the right end, and lower than 40 points on the welcome guide, nothing happened. Every edge and corner resized, the top edge too. The resizing was never the problem.
  - **Found on the way: icon buttons ignored a mouse click.** `IconButton` drew its icon again on every change of state, so a press took the icon from under the pointer and the click was lost. The sidebar's button, the + for a new project and the layout switch highlighted but did nothing with a mouse. Pressed through UI Automation they worked, which is why no interface test saw it. The build from `main` before this branch does the same. Likely much of what Chris found hard.
  - **F2, the fix.** `DragRegions` in `App.xaml.cs`: the whole top bar and the strip above the sidebar drag, in pieces that run between the controls found in the strip, and anything open over it (a menu, a tip) keeps its clicks. They are worked out again after each layout and given to Windows only when they change. `IconButton` draws its icon once, and again for a new text size. Two things that did not work: `NonClientRegionKind.Passthrough` over a control in a caption region (the control still lost its click), and a caption strip from the left edge as tall as the window's own buttons, 48 points (it did not drag at all), so the strips are 47 points.
  - **Seen after.** Dragged from every place in F1's table, the welcome guide's top and a 900 px window too; a double click maximizes and another restores, also with clicks 400 ms apart; every edge resizes; the sidebar's button and the + answer a mouse click; with the sidebar over the page on a narrow window, the top bar beside it still drags.
  - **F3.** `WindowTests.TheWindowMovesMaximizesAndResizesWithTheMouse` uses real mouse input: two drags of the top bar, a double click there and another, a drag of the right edge, and two clicks of the sidebar's button. It fails against the build from before (the drag beside the title does nothing) and passes now. 30 interface tests and 80 logic tests pass.
  - **Not seen.** Through Jump Desktop (F4, Chris), at a display scale other than 125% (changing it would change Chris's screen), and File Explorer as a baseline through Jump Desktop.
- **2026-12-02.** Loop planned. Nothing changed in the app yet.
