# Dighouse safe loop: protect people's AI accounts

Planned and started 2026-12-08. Read [HANDOFF.md](../HANDOFF.md) first, and [SECURITY.md](../../SECURITY.md).

## Why this loop

In 2026 both Anthropic and OpenAI tightened enforcement against third-party apps routing consumer subscriptions through unauthorized harnesses, proxies or unattended loops. Three parts of Dighouse 0.2.1 put a person's account at risk:

1. **Cross-harness proxying through OpenCodex (`127.0.0.1:10100`).** Dighouse copied `~/.codex/config.toml` (including OpenCodex's proxy providers and catalog) into its Codex folder, linked to OpenCodex in Settings and docs, and sent bulk tile screening and second opinions straight to `127.0.0.1:10100`. Routing Claude through the Codex harness, or pooling ChatGPT accounts through an unofficial local proxy, violates provider terms and gets accounts suspended.
2. **Spawning `claude -p` in automated background batches.** `review.py` ran up to four concurrent `claude -p --tools ""` subprocesses against a person's consumer Claude Pro or Max login to classify finds. Anthropic targets third-party apps that wrap the Claude CLI as a headless vision API over a consumer subscription.
3. **Unattended multi-hour loops on a consumer ChatGPT plan.** Dighouse symlinked `~/.codex/auth.json` and ran one-to-five-hour unattended `TimedResearch` sessions with automatic retries and background second-opinion floods on consumer ChatGPT sign-ins. OpenAI restricts consumer subscriptions to interactive human-in-the-loop use and requires pay-as-you-go API keys for unattended loops.

## Decisions

- **Same harness for subscriptions.** A ChatGPT subscription runs only in OpenAI's official Codex engine for interactive work. A Claude subscription uses Anthropic's official Claude Code CLI for chat inside Dighouse. **Add to Claude Code** also makes the archaeology tools available in terminal sessions. Dighouse never routes one provider's subscription through another provider's harness.
- **Official APIs for automated work.** Bulk tile screening (`look_at_tiles`) and direct second opinions (`ask_second_opinions`) use the OpenAI or Anthropic API, or a local vision server chosen in Settings. Unattended **Find something** sessions require Codex to be signed in with an OpenAI API key.
- **Isolated engine state.** Dighouse keeps its own `auth.json` under `~/Library/Application Support/Dighouse/Codex` instead of symlinking `~/.codex/auth.json`. It never imports proxy `model_providers`, `openai_base_url` or third-party model catalogs from `~/.codex/config.toml`.
- **Two phases.** Phase 1 (`S1` to `S6`) ships immediately as a protective release (`0.3.0`) with one-click verified updates so existing users can upgrade right away. Phase 2 (`S7` to `S9`) replaces `codex app-server` with a provider-agnostic Python agent loop aligned with [WINDOWS_LOOP.md](WINDOWS_LOOP.md).

## Goals

Each goal is done when its check passes. Record the date and what was checked in the Log.

### Phase 1: protective release (now)

| Goal | What | Check |
|---|---|---|
| S1 | **Drop OpenCodex and isolate Codex.** Stop importing proxy providers, base URLs and catalogs from `~/.codex/config.toml`. Stop symlinking `~/.codex/auth.json` and remove any existing symlink without touching `~/.codex/auth.json`. Remove OpenCodex probing (`127.0.0.1:10100`), links and routed model IDs from the app and docs. Allow signing out of Codex inside Dighouse so a person can switch cleanly between ChatGPT and an OpenAI API key. | Swift tests prove `prepareCodexHome` strips proxy keys and `model_providers`, removes a stale `auth.json` symlink without touching `~/.codex/auth.json`, and rejects routed model IDs. |
| S2 | **Remove `claude -p` subscription scraping.** Remove `ask_claude_code` from `review.py`, `ClaudeCode.describe` from `ClaudeCode.swift`, and `DIGHOUSE_CLAUDE` from `Engine.swift`. Keep official MCP integration (`Add to Claude Code` / `Remove`) so Claude subscribers still search from Claude Code and decide in Dighouse. | No code in `src/` or `app/` invokes `claude -p`. Offline tests pass without `claude -p`. |
| S3 | **Direct official APIs for bulk screening and second opinions.** Replace the OpenCodex router in `review.py` and `triage.py` with direct HTTPS calls to OpenAI (`api.openai.com/v1/responses`), Anthropic (`api.anthropic.com/v1/messages`) and an explicitly configured local OpenAI-compatible server (`DIGHOUSE_LOCAL_URL`). Store and validate OpenAI and Anthropic API keys in `keys.json` (mode 600), and pass `DIGHOUSE_KEYS` to the tool server. Add Anthropic API key setup and Claude Sonnet / Haiku direct API options in Settings. | Offline tests mock OpenAI, Anthropic and local endpoints for both `review.ask` and `triage.sort_tiles`, verify `look_at_tiles` gives a clear plain-language message when no API key is set, and verify `Keys.accepted` endpoints. |
| S4 | **Guard consumer ChatGPT plans against unattended loops.** Require an OpenAI API key for unattended `Find something` (`TimedResearch`) sessions; show a clear plain-language notice and a button to Settings when signed in with a ChatGPT subscription. Do not auto-flood background second opinions on a consumer ChatGPT subscription when no direct API key is configured. | Swift tests verify `AppState` / `TimedResearch` guard rejects unattended timed sessions on consumer ChatGPT plans and allows them with an OpenAI API key. |
| S5 | **One-click verified in-app updates.** Upgrade `Updates` in `Basics.swift` to read the latest GitHub release's `.dmg` asset URL, download it over HTTPS from GitHub, mount it read-only, verify `codesign --verify --deep --strict` and matching Team ID against the running app, and install and relaunch (or open the verified `.dmg` in Finder when running from a dev or read-only path). Add a **Check now** button in Settings, About. | Swift tests verify GitHub release asset parsing, host validation, and version checks. |
| S6 | **Protective release docs, parity and checks.** Update `README.md`, `docs/GETTING_STARTED.md`, `docs/SETUP.md`, `docs/HANDOFF.md`, `docs/PARITY.md`, `SECURITY.md`, `app/Info.plist` (`0.3.0`), and this log. | `uv run pytest -q`, `cd app && swift build && swift test`, `scripts/check_human_authors.sh` and `test_app_spacing.py` all pass. |

### Phase 2: provider-agnostic engine (next, aligned with WINDOWS_LOOP)

| Goal | What | Check |
|---|---|---|
| S7 | **Measure API cost per km².** Run one blind test and one 5 km² search on official OpenAI and Anthropic APIs and record the exact token and dollar cost in `GETTING_STARTED.md`. | Real costs measured and written down. |
| S8 | **Dollar spend caps.** Add a per-search dollar cap in Settings and the start sheet for API-key runs, stopping cleanly and saving the record when reached. | Offline test stops a run at its cap. |
| S9 | **Native Python agent loop.** Replace `codex app-server` in `WINDOWS_LOOP` W1 with a provider-agnostic Python agent loop over official OpenAI, Anthropic, Gemini and local APIs, keeping official MCP companion mode for subscription users. | `scripts/smoke_test.py` and the 13 blind tests score no worse than 67 of 105. |
| S10 | **Native Claude Code harness inside Dighouse (T3-Code-style).** Add `ClaudeHarness.swift` beside `Engine.swift` so people can sign in to Claude (`claude auth login`) and chat/search directly inside Dighouse on Anthropic's official Claude Code CLI (`stream-json` + Dighouse MCP tools + `--resume`), transparently labeled beside Codex in every model picker and usage dial, without ever routing Claude through Codex or scraping `claude -p --tools ""`. | Swift unit tests verify `claude auth status --json` parsing, `stream-json` text/tool/rate-limit translation, and harness labeling; `swift test`, `test_app_spacing.py`, and `app/scripts/bundle.sh` pass. |
| S11 | **Direct local MCP tools client & hardened Claude streaming.** Add `ToolsClient` in `Engine.swift` so non-chat buttons (New project, Map, Decide, Data, Records, second opinions) talk directly to `dighouse-tools` over stdio JSON-RPC without needing Codex; fix `ClaudeHarness` stdout drain race on exit, scrub large base64 payloads, split multi-segment tool turns chronologically, and support ⌘K search and unarchive for Claude threads. | Real subprocess Swift tests verify `ToolsClient` without Codex and `ClaudeHarness` multi-segment streaming + `--resume`; `swift test` passes with zero Swift 6 warnings. |
| S12 | **Untrusted external text, publish-check hardening, and CI audit.** Mark web/PDF/literature outputs (`read_source`, `search_literature`, `view_source_page`) with `untrusted: true` and an explicit warning note (plus a guard banner in `dighouse-agent`), fix `publish_problems` to inspect untracked non-ignored files before publishing, add `pip-audit` to `.github/workflows/checks.yml`, and verify `dighouse-agent` over a real loopback HTTP socket. | `tests/test_security_hygiene.py`, full offline `pytest`, `pip-audit`, and `check_human_authors.sh` all pass. |
| S13 | **Claude thread parity, Welcome unblock, cross-harness title guard, and updater hardening.** Support native Claude `fork`, `move` into project, `undo`, `compact`, and `stopGoal` without calling Codex; stop `nextTitle()` from ever sending Claude model IDs to Codex and stop listing Codex second-opinion models when signed out of Codex; unblock `WelcomeView` (`SetupChecklist`) for Claude-only users; verify post-redirect HTTPS host, sanitize version filenames, roll back failed swaps, and clean up temp files in `Updates.install()`. | `swift test` (20 passed, zero warnings), `test_app_spacing.py`, `test_docs_links.py`, `app/scripts/bundle.sh`, and `check_human_authors.sh` all pass. |

## The loop (every turn)

1. Read this file and the log below.
2. Pick the lowest unfinished goal in Phase 1, build it, and test it.
3. Run `uv run pytest -q` and `cd app && swift test`.
4. Update the log and move to the next goal until S1 to S6 pass.

## Log

### Phase 1 (S1 to S6), 2026-12-08: passed offline and Swift checks

- **S1 (Drop OpenCodex and isolate Codex):** `Paths.prepareCodexHome()` now calls `Paths.isolateCodexAuth(in:)` (removes any legacy symlink to `~/.codex/auth.json` without touching `~/.codex/auth.json` and never creates one) and `Paths.sanitizedCodexConfig(_:in:)` (strips `model_providers`, `profiles`, `openai_base_url`, `model_catalog_json`, and localhost/OpenCodex entries while keeping plugins, marketplaces, shell policy and features). Removed `Setup.ocxRunning` and `routerAnswers()` probing of `127.0.0.1:10100`, rejected routed `/` model IDs in `ModelInfo.unsupported`, added `Engine.signOut()`, and removed OpenCodex links from Settings, Welcome and docs.
- **S2 (Remove `claude -p` scraping):** Removed `ask_claude_code` from `src/dighouse/review.py`, `ClaudeCode.describe` from `app/Sources/Dighouse/ClaudeCode.swift`, and `DIGHOUSE_CLAUDE` from `Engine.swift`. Kept official Claude Code MCP integration (`Add to Claude Code` / `Remove`), now passing `DIGHOUSE_KEYS`.
- **S3 (Direct official APIs):** `src/dighouse/review.py` and `src/dighouse/triage.py` now call OpenAI's official Responses API (`api.openai.com/v1/responses`), Anthropic's official Messages API (`api.anthropic.com/v1/messages`), or an explicitly configured local OpenAI-compatible server (`DIGHOUSE_LOCAL_URL`). `Keys` validates `openai_api_key` and `anthropic_api_key` against each provider's official `/v1/models` endpoint and stores them in `keys.json` (mode 600). `SettingsView` adds an Anthropic API key row and Claude Sonnet 5.5 / Haiku 5.5 official API options on the Claude card; `DirectAPI.describe` powers Settings › Check.
- **S4 (Guard consumer ChatGPT plans):** `Engine.isAPIKey` / `Engine.isChatGPTSubscription` distinguish pay-as-you-go API keys from consumer ChatGPT sign-ins. `StartSheet` and `AppState.startTimedResearch` require an OpenAI API key for unattended `Find something` sessions and guide ChatGPT subscribers to interactive searches or Settings. `AppState.askSecondOpinions` skips automatic background Codex threads on consumer ChatGPT plans when no direct API key is configured.
- **S5 (Verified one-click updates):** `Updates` in `Basics.swift` parses the latest GitHub release's `Dighouse-*.dmg` asset (restricted to GitHub HTTPS hosts), downloads and mounts it read-only, verifies `codesign --verify --deep --strict` and matching Apple Team ID against the running bundle, and installs and relaunches cleanly (falling back to opening the verified `.dmg` in Finder for dev or read-only locations). Added **Update now** to `UpdateLine` and **Check now** to Settings, About.
- **S6 (Docs, parity, version and checks):** Bumped `app/Info.plist` to `0.3.0` (build `3`), updated `README.md`, `docs/GETTING_STARTED.md`, `docs/SETUP.md`, `docs/HANDOFF.md`, `docs/PARITY.md`, `docs/loops/README.md` and `SECURITY.md`. Verified:
  - `uv run pytest -q`: **75 passed, 10 deselected** (including 6 new direct-API and source-guardrail tests in `tests/test_direct_api.py`, `test_app_spacing.py`, and `test_docs_links.py`).
  - `cd app && swift test`: **17 passed, 0 failed** (including new tests for `sanitizedCodexConfig`, `isolateCodexAuth`, `unsupported`, `canRunTimedResearch`, and `Updates.parseRelease` / `allowedDownload`).
  - `uv run python -m py_compile src/dighouse/*.py`: passed.
  - `scripts/check_human_authors.sh`: passed ("Only people are credited.").
- **Not checked yet:**
  - Live interactive test of Settings › Account and models, StartSheet, and real OpenAI / Anthropic API keys in the running app window.
  - Building, signing, notarizing (`app/scripts/release.sh`), and publishing `v0.3.0` on GitHub so existing 0.2.0/0.2.1 installs see the update banner.
  - End-to-end test of `Updates.install()` self-replacement against a real signed GitHub `.dmg` release.

### Phase 2 (S7, S8, S9), 2026-12-08: S8 passed offline; S9 engine built and passed offline; S7 tool ready for live API key

- **S8 (Token accounting and dollar spend caps):** Added `src/dighouse/spend.py` tracking real input/output tokens and estimated USD per project (`private/state/spend.json`, updated atomically under `Project.change`) and enforcing `DIGHOUSE_SPEND_CAP_USD` / `keys.json` (`spend_cap_usd`). Wired `spend.check_cap` and `spend.record` into `review.py`, `triage.py`, and `server.py` (`run_status` reports `spend` when non-zero). Added an **API spend limit** selector (`$1`, `$2`, `$5`, `$10`, `$25`, `No cap`, defaulting to `$5`) in Settings › Account and models and in the `Find something` StartSheet; changing it writes `spend_cap_usd` to `keys.json` so it takes effect immediately without restarting the engine. Fixed a `CancelledError` bug caught by the new spend-cap test when `triage.sort_tiles` cancels queued tiles mid-sweep.
- **S9 (Provider-agnostic Python agent loop):** Added `src/dighouse/agent.py` and CLI entry point `dighouse-agent` in `pyproject.toml`. Introspects the 68 MCP tools from `server.py`, hides person-only tools (`ask_second_opinions`, `opinion_pictures`, `decide_many`, `undo_decision`, `raise_rise`), loads `skills/dighouse/SKILL.md` as system instructions, and executes multi-turn tool-calling loops (including multimodal `Image` tool outputs) over Anthropic's official Messages API (`anthropic/<model>`), OpenAI's official Responses API (`openai/<model>`), or a user-configured local OpenAI-compatible server (`local/<model>`), with spend-cap and deadline enforcement plus JSONL event streaming for `WINDOWS_LOOP` W1.
- **S7 (API cost measurement):** Added `scripts/measure_api_cost.py` (uses a 4-tile synthetic lidar project with a tight `$0.25` spend cap and refuses Opus per `AGENTS.md`). Verified `--dry-run` offline; no `OPENAI_API_KEY` or `ANTHROPIC_API_KEY` was present on this Mac, so live token/dollar measurement waits for a key.
- **Verified:**
  - `uv run pytest -q`: **82 passed, 10 deselected** (7 new tests in `tests/test_spend_and_agent.py`, plus `test_direct_api.py`, `test_app_spacing.py`, `test_docs_links.py`, `test_offline.py`).
  - `cd app && swift test`: **17 passed, 0 failed**.
  - `uv run python -m py_compile src/dighouse/*.py scripts/measure_api_cost.py`: passed.
  - `scripts/check_human_authors.sh`: passed.
### Phase 2 polish (prompt caching, retries, local vision UI & live spend), 2026-12-08: passed offline and release-bundle checks

- **Prompt caching & cached-token spend accounting:** `triage.py` splits `FEATURES.md` into Anthropic's cached `system` block (`cache_control: {"type": "ephemeral"}`), and `agent.py` marks both `SKILL.md` and the final tool schema with `cache_control: {"type": "ephemeral"}` to cut multi-turn and multi-tile Anthropic costs. `spend.extract_usage` and `spend.cost_usd` account for cached reads (`0.1×` input) and cache writes (`1.25×` input) on both Anthropic and OpenAI Responses payloads.
- **Resilient retries:** `review.post_with_retry` retries HTTP `429`, `500`, `502`, `503`, `504`, `529`, and transient transport errors up to 4 attempts, honoring `Retry-After` headers across `review.py`, `triage.py`, and `agent.py`.
- **Local vision model UI & hybrid ChatGPT + API key setup:** Settings › Account and models adds a **Local vision model** card (Ollama, LM Studio, MLX) saved in `keys.json` (`local_base_url`, `local_model`) with loopback-only validation that explicitly blocks port `10100` (OpenCodex) in both Swift (`Keys.allowedLocalURL`) and Python (`review.local_base_url`), plus `DirectAPI.describe` support for Settings › **Check**. Consumer ChatGPT subscribers also get an optional **OpenAI API key** row on the ChatGPT card to unlock bulk screening without signing out of ChatGPT.
- **Live project spend readout:** `ProjectOverview` reads `private/state/spend.json` and displays recorded API spend against the per-project cap (highlighting amber with a **Raise limit** shortcut when capped).
- **Verified:**
  - `uv run pytest -q`: **85 passed, 10 deselected**.
  - `cd app && swift test`: **17 passed, 0 failed**.
  - `app/scripts/bundle.sh`: built release `app/build/Dighouse.app` (`0.3.0`).
  - `scripts/check_human_authors.sh`: passed.

### S10 (Native Claude Code harness inside Dighouse), 2026-12-08: passed offline tests and release bundle

- **Multi-harness control surface (`ClaudeHarness.swift`):** Added a native `ClaudeHarness` sibling to `Engine.swift` so Dighouse drives OpenAI's official `codex app-server` for ChatGPT/OpenAI models AND Anthropic's official local `claude` CLI (`--print --input-format stream-json --output-format stream-json --include-partial-messages --mcp-config ... --strict-mcp-config --allowedTools "mcp__dighouse__*,Read,Glob,Grep" --permission-mode dontAsk --resume ...`) for Claude models—never routing Claude through Codex and never stripping tools to scrape consumer plans for batch vision APIs.
- **Official auth & transparent usage:** `ClaudeHarness` reads `claude auth status --json`, runs official browser login (`claude auth login --claudeai`) and `claude auth logout`, persists Claude threads per project (`~/Library/Application Support/Dighouse/Claude/threads.json`) so they appear right beside Codex threads, translates Claude's `stream-json` text deltas, `mcp__dighouse__*` tool calls, token usage, and `rate_limit_event` utilization into `ChatModel`, and labels every model picker row and composer pill with its active harness (`Codex` vs `Claude Code`) and remaining usage dial.
- **Claude-only users work 100% in-app:** Signing in with Claude Code in the Welcome guide or Settings unlocks the in-app chat, guided first search, live Map, slices, and Decide without requiring a ChatGPT account.
- **Verified:**
  - `cd app && swift test`: **18 passed, 0 failed** (including `testClaudeHarnessAuthAndStreamTranslation` in `BasicsTests.swift`).
  - `uv run pytest tests/test_direct_api.py tests/test_spend_and_agent.py tests/test_app_spacing.py tests/test_docs_links.py -q`: **18 passed**.
  - `cd app && ./scripts/bundle.sh`: built production `app/build/Dighouse.app` (`0.3.0`).
  - `scripts/check_human_authors.sh`: passed.
- **Not checked yet:** live interactive Claude Code sign-in (`claude auth login`) and live end-to-end Claude turn in the running app window (Claude Code is currently logged out on this Mac).

### S11 & S12 (Direct MCP tools client, Claude streaming fixes, untrusted text & CI audit), 2026-12-08: passed offline, subprocess, socket, and release-bundle checks

- **S11 (Zero-Codex direct tools + hardened `ClaudeHarness`):** Added `ToolsClient` in `Engine.swift` speaking stdio JSON-RPC 2.0 directly to `dighouse-tools`, started independently of Codex (`Engine.toolsReady`). Updated `AppState`, `MainView`, `NewProjectView`, `Workspace`, `Decide`, `HomeView` and `SettingsView` (`RunSettings`) so Claude-only users can open the full app and run every Map, Decide, New project, Data, and Records action with zero Codex running. Fixed `ClaudeHarness.swift` to drain `stdout`/`stderr` on a dedicated serial queue before `turn/completed` (eliminating dropped trailing `result` lines and data races), scrub base64 payloads over 4 KB off the main thread, split assistant text bubbles chronologically around tool calls, and wired Claude threads into ⌘K search and unarchive in `ChatModel.swift`. Cleared the remaining Swift 6 concurrency warnings (`TimedResearch.objectiveLimit` and `TurnAccumulator`).
- **S12 (Security hygiene & CI audit):** Tagged `read_source`, `search_literature` and `view_source_page` results in `server.py` with `untrusted: true` and an explicit warning note (and added a guard banner in `agent.py`), without touching `SKILL.md` so the blind-test benchmark stays intact. Fixed a real gap caught by the new coordinate-leak test: `project.publish_problems` now runs `git ls-files -z --cached --others --exclude-standard` so untracked non-ignored files with coordinates are caught before publishing. Added `pip-audit` to `.github/workflows/checks.yml` (verified clean locally: zero known vulnerabilities). Added `tests/test_security_hygiene.py` including a real loopback HTTP socket test of `dighouse-agent`.
- **Verified:**
  - `uv run pytest -q`: **88 passed, 10 deselected**.
  - `cd app && swift test`: **20 passed, 0 failed** (zero compiler warnings, including real subprocess tests `testToolsClientRunsDirectMCPWithoutCodex` and `testClaudeHarnessSubprocessMultiSegmentAndResume`).
  - `uv run --with pip-audit pip-audit --desc off`: **No known vulnerabilities found**.
  - `cd app && ./scripts/bundle.sh`: built production `app/build/Dighouse.app` (`0.3.0`).
  - `scripts/check_human_authors.sh`: passed ("Only people are credited.").

### S13 (Claude thread parity, Welcome unblock, title/opinion guards & updater hardening), 2026-12-08: passed tests and release bundle

- **No cross-harness leaks in `AppState.swift`:** `nextTitle()` now skips Claude threads and explicitly picks a signed-in Codex model (never sending a `claude/...` model ID to Codex). `opinionChoices` and `secondOpinionModels` include Codex models only when `engine.account != nil`.
- **Full Claude thread actions in `ClaudeHarness.swift` & `ChatModel.swift`:** Added native `duplicate`, `move` (into a project folder), and `undoLastTurn` to `ClaudeHarness` and wired `fork`, `move`, `undo`, `compact`, and `stopGoal` in `ChatModel` so Claude threads never call Codex RPCs.
- **Welcome & Settings polish (`WelcomeView.swift`, `SettingsView.swift`):** `SetupChecklist` marks the harness step ready when either Codex or Claude Code is installed, always shows **Sign in with Claude** on step 2 even if Codex is not running, refreshes models and boots `ToolsClient` immediately after Claude sign-in, and `RunSettings` displays model-family pills whenever any official models are available.
- **Updater hardening (`Basics.swift`):** `Updates.install()` now verifies the post-redirect final URL stays on allowed GitHub HTTPS hosts, sanitizes release version strings for `.dmg` filenames (`safeVersionFilename`, blocking path traversal), rolls back the original `.app` if staging replacement fails, and cleans up temporary mount/download folders on all exit paths.
- **Verified:**
  - `cd app && swift test`: **20 passed, 0 failed**, zero compiler warnings (expanded `BasicsTests` covering `duplicate`, `move`, `undoLastTurn`, and `safeVersionFilename`).
  - `uv run pytest tests/test_app_spacing.py tests/test_docs_links.py tests/test_security_hygiene.py tests/test_direct_api.py tests/test_spend_and_agent.py -q`: **21 passed**.
  - `cd app && ./scripts/bundle.sh`: built production `app/build/Dighouse.app` (`0.3.0`).
  - `scripts/check_human_authors.sh`: passed.

### Live interactive verification on `Dighouse.app` (`0.3.0`), 2026-12-09: passed Codex/Terra end-to-end check and fixed two live UX polish items

- **Verified live in the running app:**
  - Startup stripped all OpenCodex/proxy lines from live `~/Library/Application Support/Dighouse/Codex/config.toml` and removed the legacy `auth.json` symlink without touching `~/.codex/auth.json`.
  - Direct `dighouse-tools` (`ToolsClient`) and `codex app-server` both launched cleanly; Settings › Account and models showed the automatic migration banner (`primary/gpt-6.1-terra` → `GPT-6.2-Sol`), ChatGPT Pro `87% left` dial, Claude (Claude Code) card, and Local vision model card.
  - Model picker showed 8 official Codex models labeled `Codex` with zero proxy/routed models; switched cleanly to **GPT-6.1 Terra**.
  - **Find something** opened the consumer ChatGPT guard sheet (`Unattended multi-hour searches need an OpenAI API key...`) with Start blocked and **Open Settings** offered.
  - Live interactive search on **GPT-6.1 Terra** (*"Is there open lidar over the Newark Earthworks in Ohio?"*) auto-titled the chat (`Open lidar at Newark Earthworks`), executed `find_place`, `find_data`, and `survey_area` MCP tools, and streamed a clean answer citing `OH_Statewide_Phase2_4_2020` and `USGS 3DEP ground model`.
  - Settings › **How it runs** (`All four are ready`, `GPT-6.1 Terra`, `Codex 0.174.0`, `68 ready`) and **About** (`Dighouse 0.3.0`, **Check now**) rendered cleanly.
- **Two polish fixes caught by the live run:**
  - Picking a model anywhere (`AppState.modelID.didSet`) now clears the one-time `modelNotice` banner immediately instead of leaving it visible in Settings after switching models in chat.
  - Pressing **Check now** in Settings › About now displays quiet feedback (`You have the latest version (0.3.0).` or `Could not check GitHub right now.`) via `Updates.checkedNote`.
- **Two release-blocking bugs caught by Chris's live review & fixed (2026-12-09):**
  - Removed the noisy amber `"is no longer offered"` warning banner in `AppState.reconcileModels()` — Dighouse now silently switches unavailable/legacy models to an available official model without alarming the user.
  - Fixed `ClaudeHarness.signIn` spinning forever: (1) `ClaudeHarness.cleanEnvironment` strips inherited `BROWSER`, `CLAUDECODE`, `CLAUDE_CODE_ENTRYPOINT`, and `ANTHROPIC_BASE_URL` (and `Engine.swift` strips `OPENAI_BASE_URL`) so an IDE/shell `BROWSER` override (like T3 Code's auth interceptor) cannot hijack `claude auth login`'s native macOS browser open; (2) `ClaudeHarness.signIn` attaches `stdin`/`stdout`/`stderr` pipes with `PATH`, extracts the fallback authorization URL (`extractAuthURL`), and Settings + Welcome show an inline **Paste code from browser** + **Submit** + **Open browser** + **Cancel** bar while signing in. Verified end-to-end with `testClaudeHarnessSignInSubmitsCodeOverStdin`.
- **Live Claude Code verification (2026-12-09): passed end-to-end on Claude Haiku 5.5 (`Claude Max`)!**
  - Chris signed in via **Sign in with Claude** (`claude.ai`, `max` plan), dual-harness model picker showed all 8 Codex + 3 Claude Code models transparently labeled, and a live search on **Claude Haiku 5.5** (*"Is there open lidar over the Newark Earthworks in Ohio?"*) ran Dighouse's MCP tools (`find_place`, `survey_area`), displayed the live Claude usage dial, and returned a clean answer citing `OH_Statewide_Phase2_4_2020` and 20 known sites.
  - Caught and fixed two live Claude Code stream details: (1) use each `assistant` message's single-call `usage` (plus `modelUsage.contextWindow`) for the context-fill percentage instead of `result.usage`'s cumulative multi-step sum (which overstated one turn as `83% full`); (2) hide internal `ToolSearch` deferred-schema lookups so only archaeology steps appear in chat.
- **Still unchecked live:** live OpenAI/Anthropic API keys (`measure_api_cost.py`), blind-test scoring of `dighouse-agent` (S9), and live `.dmg` self-update against a published GitHub release.

- **Still to check with real keys / live runs:**
  - Run `scripts/measure_api_cost.py` with live OpenAI and Anthropic API keys and record real $/km² in `docs/GETTING_STARTED.md` (S7).
  - Run `scripts/smoke_test.py` and the 13 blind tests through `dighouse-agent` and wire `agent.py` into `WINDOWS_LOOP` W1 (S9 completion).

## Windows port review on 2026-12-09

- **Accounts and routing.** Compared Codex startup, config migration, model selection, title generation and logout with Swift. Temporary-home tests check that Dighouse keeps its own sign-in and drops proxy routes. Unattended Find something requires Codex API-key authentication even if an optional key is saved on the ChatGPT card.
- **Claude chat.** Compared official CLI authentication, code paste, stream events, context, tool labels and thread operations with ClaudeHarness.swift. A shared stream fixture exercises multi-step usage and hidden ToolSearch. Windows subprocess tests exercise the login pipe, native resume and saved conversation actions.
- **Local tools.** Traced Welcome, Chat, Map, Decide, New project, Data and Records to their readiness checks and tool calls. The independent MCP client starts the shared Python server. A Windows test lists and calls a real local tool with Codex stopped.
- **Project controls.** Compared direct API settings, loopback vision configuration, spend limits, the project ledger and update feedback against Swift. Windows offers the verified installer in its download folder. The person runs Setup. The checksum tests cover both a matching and a changed download.

On the PC the Python suite passed 100 tests, with 2 skipped and 10 live tests deselected. All 7 Windows parity tests passed, the words check found zero differences outside its stated exceptions, and both apps report 0.3.0. The Windows logic suite passed 89 tests with the opt-in fresh-PC test skipped. All 41 Windows UI tests passed against the running app with a stand-in engine. They exercised Welcome, chat, project tabs, Settings, Ctrl+K and both sides of the timed-search guard, including changing the spend cap and reopening the sheet. The WinUI app built and the packaged Setup matched its SHA-256 manifest.

The Windows app was opened signed out. Chris requested source comparison in place of signing in on this PC. Live ChatGPT and Claude turns, paid requests, a local vision model and an update from a published 0.3.0 release remain unchecked.

### Windows follow-up review on 2026-12-09

A fixture Claude CLI and the real Python tools ran in a fresh Windows app home with Codex absent. The UI test finished Welcome, sent a chat, changed from the chat to New project, created the project and reopened Map, Records, Data and Decide. The fixture held its turn open while the test read the usage dial. With 24 tokens and a 200-token window on the final result, the app showed 12% full. A separate check used the official Claude CLI and an isolated config directory to register the actual tools binary and verify its DIGHOUSE_KEYS path.

The composer now listens to Claude usage directly. Final usage supplies context when the CLI omits per-step counts. Startup can restore a saved Claude-only setup. If the local Claude chat index cannot be decoded, Dighouse preserves its bytes in a backup when saving the next chat. All 91 Windows logic tests that ran passed, including setup restore and recovery of a damaged index. The fresh-PC test stayed opt-in. The provider sign-in and live model checks above remain open.

### Packaged Windows UI checks on 2026-12-09

The previous package run passed 39 of 42 tests. Ask again was missing at both window sizes, and the export shortcut test timed out reading Data. A regression test reproduced a Windows file-sharing error when the test engine saved a chat reply and its background title together. It now writes one snapshot at a time. The export shortcut waits for the project's Data view to load before opening the save picker.

All 42 UI tests passed in one unfiltered run against the executable from the rebuilt 0.3.0 package. At 1280×800 and 1440×900, pressing Ask again started another turn and the action returned when the turn finished. Ctrl+Shift+E opened the picker and left the project on Data after cancellation. Ctrl+K opened the jump box. The installer matched its SHA-256 manifest. The offline Python suite passed 101 tests with 2 skipped and 10 live tests deselected. Windows logic passed 91 tests with the fresh-PC test skipped.

### 2026-12-14 · Discord

Verified the Kahris invite and the Citizen Science option in Channels & Roles. Dighouse and AstroHunter share science-news, science-chat and science-help.
