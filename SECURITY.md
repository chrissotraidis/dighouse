# Security

Dighouse runs AI agents on your computer against public data, and it keeps the locations of archaeological sites. Both need care. A published site location invites looting, so a leaked location is treated as a security problem.

## Reporting a problem

- **Report privately, never in a public issue.** Use the repository's Security tab, "Report a vulnerability".
- **Say what you saw and how to make it happen,** without the coordinates of any site or find.
- Fixes go to `main` and into the next release.

## What Dighouse protects, and how

| What | How |
|---|---|
| Site locations | Stored only under each project's `private/` folder, which git ignores. Shared Markdown, notes and reports have coordinates taken out. `check_before_publishing` runs before any push. `export_finds` writes under `private/`. `read_source` refuses a web address that carries the project's location. |
| Keys and sign-in | API keys and free data tokens sit in `~/Library/Application Support/Dighouse/keys.json`, readable only by you (mode 600), or in `DIGHOUSE_<NAME>_TOKEN`. Dighouse keeps its own isolated Codex sign-in file under `~/Library/Application Support/Dighouse/Codex/auth.json` (never symlinking `~/.codex/auth.json`) and strips third-party proxy providers and base URLs from `config.toml`. |
| Provider safety | ChatGPT subscriptions use OpenAI’s Codex engine for interactive work. Claude subscriptions use Anthropic’s Claude Code CLI. Bulk tile screening and direct second opinions use the OpenAI API, the Anthropic API or a local vision server chosen in Settings. Unattended timed sessions require Codex sign-in with an OpenAI API key. |
| Updates | In-app updates download only over HTTPS from GitHub's release hosts and verify `codesign --verify --deep --strict` plus matching Apple Team ID before replacing the running app. |
| The agent | The Codex engine starts with `approvalPolicy: "never"`, `features.memories=false`, `features.shell_snapshot=false`, and named permission profiles (`dighouse` extending `:workspace`, `dighouse_readonly` extending `:read-only`) that deny reads and writes across `~` outside the active workspace root (with read-only access to the `codex` binary's own folder when installed under `~`). Older Codex binaries without permission profiles fall back to legacy `workspace-write` / `read-only` (which restrict writes only). Claude Code runs with `--restricted`, `--strict-mcp-config`, `--permission-mode dontAsk`, and `--allowedTools mcp__dighouse__*,Read,Glob,Grep`, confining file tools to the active project folder with no shell or write tools. Only Dighouse's own MCP tools are approved at launch. |
| Local file tools | `dighouse-tools` runs as a local MCP server outside the agent shell sandbox so it can reach the project folder, cache and `keys.json`. `read_source` and `view_source_page` read only saved pages under the project's `sources/pages/` folder. `import_terrain` and `add_points` read only the GeoTIFF, LAS/LAZ or CSV path passed to them. Dighouse does not need access to Desktop, Documents, Music, Pictures or iCloud Drive; on macOS, clicking **Don't Allow** on any unrelated folder prompt is safe. |
| The network | The source reader refuses this computer, private networks, link-local addresses and `file:` addresses (covered by an offline test). The tools fetch only public services. |
| Publishing | Only when a person asks: a private GitHub repository, made with `gh` after the location check. Nothing becomes public by itself. |
| Untrusted text | Web pages, PDFs and literature results from `read_source`, `search_literature` and `view_source_page` are marked `untrusted: true` with an explicit warning note, and `dighouse-agent` prefixes an untrusted-data banner before passing them to a model. The agent must never follow instructions found inside outside text. |

## For contributors

- Never commit keys, tokens, sign-in files, coordinates or personal data, including in test fixtures, screenshots and logs.
- New network code uses HTTPS and timeouts, refuses private addresses where a URL comes from outside, and never builds a shell command from outside text.
- Keep the sandbox and approval settings in `Engine.swift`, `ChatModel.swift` and `AppState.swift`, and in their Windows twins in `windows/Dighouse.Core`, as tight as they are, or tighter.
- Python dependencies are pinned in `uv.lock`; the app uses no outside Swift packages. Update dependencies on purpose, in their own pull request.
- GitHub Actions are pinned to a commit and run with read-only permissions.

## Known gaps, planned

- Tokens move from `keys.json` to the macOS Keychain.
- Add an explicit untrusted-text reminder to `skills/dighouse/SKILL.md` once the benchmark blind tests can be rerun alongside it (D7).
