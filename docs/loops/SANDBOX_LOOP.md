# Sandbox loop

Started 2026-12-23 in response to a private security report (GHSA-g34g-q6h3-p43v): during a 707-tile local lidar search on macOS with Codex (`0.3.0`), macOS prompted to grant Dighouse access to Desktop, Music and iCloud Drive.

## Root causes found

1. **Codex `workspace-write` restricted writes, not reads.** Under legacy `workspace-write`, Seatbelt blocked writes outside the project folder and `/tmp` while leaving filesystem reads open across `~`. Any shell command or helper subagent that poked `~` ran under `Dighouse.app`'s process tree and triggered macOS TCC prompts.
2. **Unconditional iCloud Drive probe.** Both `Paths.inCloud` (`Core.swift`) and `synced_by` (`project.py`) called `fileExists` / `.exists()` on `~/Library/Mobile Documents/com~apple~CloudDocs/Documents` even for local projects under `~/Dighouse/`.
3. **Codex `shell_snapshot` ran login shell rc files** under Dighouse's process tree on launch.
4. **Claude Code file tools were not path-confined.** `ClaudeHarness` excluded `Bash`, `Write` and `Edit`, but `Read`, `Glob` and `Grep` could still read outside the project folder.
5. **Service and title threads used `Paths.support` as `cwd`**, which sits beside `keys.json` and `Codex/auth.json`.

## Changes made (Mac, Windows and Python)

- **Codex permission profiles (`Engine.swift`, `Engine.cs`, `ChatModel.swift`, `ChatModel.cs`, `AppState.swift`, `AppState.*.cs`, `Core.swift`, `Paths.cs`):**
  - Pass `-c features.shell_snapshot=false`, `default_permissions="dighouse"`, and two named profiles (`dighouse` extending `:workspace` and `dighouse_readonly` extending `:read-only`) with `"~" = "deny"` and `":workspace_roots" = "write"` / `"read"`, plus read-only access to the resolved `codex` binary's parent folder when installed under `~` so Seatbelt's `execvp` succeeds.
  - Probe `permissionProfile/list` after `initialize` and pass `permissions` on every `thread/start`. If an older Codex binary rejects permission profiles on launch or lacks `permissionProfile/list`, retry once without them and fall back cleanly to legacy `sandbox: "workspace-write"` / `"read-only"`.
  - Strip `sandbox_mode`, `approval_policy`, `default_permissions` and `[permissions.*]` from `~/.codex/config.toml` in `sanitizedCodexConfig` / `EngineConfig`.
  - Move `serviceThread`, `checkModel` and `nextTitle` `cwd` to `Paths.general` (`Paths.General`) under the read-only profile.
- **No unconditional iCloud probe (`Core.swift`, `project.py`, `ProjectStore.swift`, `ProjectStore.cs`):**
  - Check path prefixes first in `Paths.inCloud` and `synced_by` so `~/Dighouse/...` returns `false` / `""` with zero syscalls touching `~/Library/Mobile Documents`, `~/Desktop` or `~/Documents`.
  - Guard `adoptNew` / `AdoptNew` so Dighouse never enumerates `~` if `projectsHome` is ever pointed at the home folder.
- **Claude Code confinement (`ClaudeHarness.swift`, `ClaudeHarness.cs`):**
  - Pass `--restricted` alongside `--strict-mcp-config`, `--allowedTools mcp__dighouse__*,Read,Glob,Grep` and `--permission-mode dontAsk`.
- **Docs and Settings (`README.md`, `SECURITY.md`, `docs/GETTING_STARTED.md`, `docs/PARITY.md`, `SettingsView.swift`, `SettingsView.cs`):**
  - Document agent filesystem confinement, older-Codex fallback, `dighouse-tools` import boundaries, and that clicking **Don't Allow** on unrelated macOS folder prompts is safe.

## Log

### 2026-12-23 (branch `codex/sandbox-read-confinement`)

- Verified locally on macOS (`codex-cli 0.177.1`, `claude`):
  - `codex app-server` started with resolved binary + `-c default_permissions="dighouse"` + `[permissions.dighouse]` / `[permissions.dighouse_readonly]`, returned both profiles in `permissionProfile/list`, and started threads inside `~` and `/tmp` with `activePermissionProfile`.
  - Seatbelt allowed reads/writes inside the workspace root and denied `~`, `~/Desktop`, `~/Music`, `~/Library/Mobile Documents` and `~/Library/Application Support/Dighouse/keys.json` with `Operation not permitted` and zero TCC prompts.
  - `claude --restricted` accepted Dighouse's exact stream-json + strict MCP + `dontAsk` flags cleanly.
- Automated checks run after changes (see PR / final verification).
- **Not checked yet:** Live Windows `unelevated` sandbox behavior with Codex permission profiles and live Windows `claude --restricted` turn (Windows twin code and unit tests updated; CI builds and runs `Dighouse.Tests`, live PC check before releasing `0.3.1`).
