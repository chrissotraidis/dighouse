import XCTest
@testable import Dighouse

/// The day-one basics and account-safety guards that can be checked without the window: version and release parsing,
/// isolating Codex from third-party proxies and ~/.codex/auth.json, guarding unattended sessions on consumer plans,
/// freeing disk space safely, and keeping locations out of problem reports.
final class BasicsTests: XCTestCase {
    func testNewerVersions() {
        XCTAssertTrue(Updates.isNewer("v0.3.0", than: "0.2.0"))
        XCTAssertTrue(Updates.isNewer("0.10", than: "0.9.4"))
        XCTAssertFalse(Updates.isNewer("v0.2.0", than: "0.2.0"))
        XCTAssertFalse(Updates.isNewer("0.2", than: "0.2.0"))
        XCTAssertFalse(Updates.isNewer("v0.1.9", than: "0.2.0"))
    }

    /// Release parsing picks the signed `.dmg` asset on GitHub's own HTTPS hosts and rejects other hosts or HTTP.
    func testUpdateReleaseParsingAndHostValidation() {
        let info: [String: Any] = [
            "tag_name": "v0.3.0",
            "html_url": "https://github.com/chrissotraidis/dighouse/releases/tag/v0.3.0",
            "body": "## Protective release\n\nRemoves proxy routing.",
            "assets": [
                ["name": "checksums.txt", "browser_download_url": "https://github.com/chrissotraidis/dighouse/releases/download/v0.3.0/checksums.txt"],
                ["name": "Dighouse-0.3.0.dmg", "browser_download_url": "https://github.com/chrissotraidis/dighouse/releases/download/v0.3.0/Dighouse-0.3.0.dmg"],
            ],
        ]
        let release = Updates.parseRelease(info)
        XCTAssertEqual(release?.version, "v0.3.0")
        XCTAssertEqual(release?.dmg?.absoluteString, "https://github.com/chrissotraidis/dighouse/releases/download/v0.3.0/Dighouse-0.3.0.dmg")
        XCTAssertEqual(release?.note, "Protective release")

        let badHost: [String: Any] = [
            "tag_name": "v0.3.0",
            "html_url": "https://github.com/chrissotraidis/dighouse/releases/tag/v0.3.0",
            "assets": [["name": "Dighouse-0.3.0.dmg", "browser_download_url": "https://evil.example.com/Dighouse-0.3.0.dmg"]],
        ]
        XCTAssertNil(Updates.parseRelease(badHost)?.dmg)
        XCTAssertFalse(Updates.allowedDownload(URL(string: "http://github.com/chrissotraidis/dighouse/releases/download/v0.3.0/Dighouse-0.3.0.dmg")!))
    }

    /// Dighouse strips OpenCodex proxy providers, custom base URLs and third-party catalogs from ~/.codex/config.toml
    /// while keeping safe plugins and feature flags (SAFE_LOOP S1).
    func testSanitizedCodexConfigStripsProxiesAndKeepsPlugins() {
        let codex = URL(fileURLWithPath: "/Users/someone/.codex")
        let raw = """
        model = "primary/gpt-6.1-terra"
        model_provider = "opencodex"
        openai_base_url = "http://127.0.0.1:10100/v1"
        model_catalog_json = "opencodex-catalog.json"
        notify = ["say", "done"]
        sandbox_mode = "danger-full-access"
        approval_policy = "on-request"
        default_permissions = "custom"

        [permissions.custom]
        extends = ":danger-full-access"

        [model_providers.opencodex]
        name = "OpenCodex"
        base_url = "http://127.0.0.1:10100/v1"

        [profiles.claude]
        model = "anthropic/claude-sonnet-5-5"

        [features]
        web_search = true

        [plugins.gmail]
        enabled = true
        """
        let clean = Paths.sanitizedCodexConfig(raw, in: codex)
        XCTAssertFalse(clean.contains("opencodex"))
        XCTAssertFalse(clean.contains("127.0.0.1"))
        XCTAssertFalse(clean.contains("model_providers"))
        XCTAssertFalse(clean.contains("profiles.claude"))
        XCTAssertFalse(clean.contains("openai_base_url"))
        XCTAssertFalse(clean.contains("model_catalog_json"))
        XCTAssertFalse(clean.contains("sandbox_mode"))
        XCTAssertFalse(clean.contains("approval_policy"))
        XCTAssertFalse(clean.contains("default_permissions"))
        XCTAssertFalse(clean.contains("[permissions"))
        XCTAssertTrue(clean.contains("[features]"))
        XCTAssertTrue(clean.contains("web_search = true"))
        XCTAssertTrue(clean.contains("[plugins.gmail]"))
    }

    /// Legacy symlinks to ~/.codex/auth.json are removed without touching the target, while Dighouse's own auth file stays.
    func testIsolateCodexAuthRemovesOnlySymlink() throws {
        let base = FileManager.default.temporaryDirectory.appendingPathComponent("auth-\(UUID().uuidString)")
        let home = base.appendingPathComponent("dighouse-codex")
        let target = base.appendingPathComponent("codex-auth.json")
        try FileManager.default.createDirectory(at: home, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: base) }
        try "{\"token\":\"keep\"}".write(to: target, atomically: true, encoding: .utf8)
        let link = home.appendingPathComponent("auth.json")
        try FileManager.default.createSymbolicLink(at: link, withDestinationURL: target)

        Paths.isolateCodexAuth(in: home)
        XCTAssertFalse(FileManager.default.fileExists(atPath: link.path))
        XCTAssertTrue(FileManager.default.fileExists(atPath: target.path))

        // A real isolated auth.json file created by Dighouse is kept.
        try "{\"token\":\"isolated\"}".write(to: link, atomically: true, encoding: .utf8)
        Paths.isolateCodexAuth(in: home)
        XCTAssertTrue(FileManager.default.fileExists(atPath: link.path))
    }

    /// Codex rejects third-party routed model IDs and Google routes, and unattended timed sessions require an API key.
    func testRoutedModelsRejectedAndTimedResearchRequiresAPIKey() {
        XCTAssertTrue(ModelInfo.unsupported("primary/gpt-6-luna"))
        XCTAssertTrue(ModelInfo.unsupported("anthropic/claude-sonnet-5-5"))
        XCTAssertTrue(ModelInfo.unsupported("google/gemini-2.5-pro"))
        XCTAssertFalse(ModelInfo.unsupported("gpt-6.1-terra"))
        XCTAssertFalse(ModelInfo.unsupported("gpt-6-luna"))

        XCTAssertFalse(AppState.canRunTimedResearch(isAPIKey: false))
        XCTAssertTrue(AppState.canRunTimedResearch(isAPIKey: true))
        XCTAssertTrue(AppState.spendCapChoices.contains { $0.value == 5 && $0.title == "$5" })
        XCTAssertTrue(AppState.spendCapChoices.contains { $0.value == 0 && $0.title == "No cap" })

        // Local vision server validation accepts Ollama/LM Studio loopback URLs and blocks OpenCodex port 10100 and remote hosts.
        XCTAssertEqual(Keys.allowedLocalURL("http://127.0.0.1:11434/v1/")?.absoluteString, "http://127.0.0.1:11434/v1")
        XCTAssertEqual(Keys.allowedLocalURL("http://localhost:1234/v1")?.absoluteString, "http://localhost:1234/v1")
        XCTAssertNil(Keys.allowedLocalURL("http://127.0.0.1:10100/v1"))
        XCTAssertNil(Keys.allowedLocalURL("https://example.com/v1"))
    }

    /// Freeing space removes only downloads no project holds: a file linked from a project stays, and counts once.
    func testFreeingKeepsWhatProjectsHold() throws {
        let base = FileManager.default.temporaryDirectory.appendingPathComponent("disk-\(UUID().uuidString)")
        let cache = base.appendingPathComponent("cache"), project = base.appendingPathComponent("project")
        try FileManager.default.createDirectory(at: cache.appendingPathComponent("points"), withIntermediateDirectories: true)
        try FileManager.default.createDirectory(at: project.appendingPathComponent("data"), withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: base); unsetenv("DIGHOUSE_CACHE") }
        setenv("DIGHOUSE_CACHE", cache.path, 1)
        let loose = cache.appendingPathComponent("points/loose.npz"), held = cache.appendingPathComponent("points/held.npz")
        try Data(count: 200_000).write(to: loose)
        try Data("{}".utf8).write(to: cache.appendingPathComponent("points/loose.json"))
        try Data(count: 300_000).write(to: held)
        try FileManager.default.linkItem(at: held, to: project.appendingPathComponent("data/points.npz"))

        let use = DiskUse.measure([project.path])
        XCTAssertEqual(use.looseFiles, [loose.path])
        XCTAssertGreaterThanOrEqual(use.projects, 300_000)
        XCTAssertLessThan(use.cache, 300_000)   // the linked file counted once, in the project
        XCTAssertGreaterThan(DiskUse.free(use.looseFiles + [held.path]), 0)
        XCTAssertFalse(FileManager.default.fileExists(atPath: loose.path))
        XCTAssertFalse(FileManager.default.fileExists(atPath: cache.appendingPathComponent("points/loose.json").path))
        XCTAssertTrue(FileManager.default.fileExists(atPath: held.path))   // held by a project: never removed
    }

    func testReportsCarryNoLocations() {
        // Made-up numbers, put together here so no coordinate is written in the repository.
        let north = "34." + "123456", west = "-91." + "654321"
        let text = "Tile at \(north), \(west) in " + Paths.home + "/Dighouse/x; version 0.2.0, 12.5 m"
        let clean = ProblemReport.clean(text)
        XCTAssertFalse(clean.contains(north))
        XCTAssertFalse(clean.contains(west.dropFirst()))
        XCTAssertFalse(clean.contains(Paths.home + "/"))
        XCTAssertTrue(clean.contains("version 0.2.0, 12.5 m"))
        XCTAssertTrue(clean.contains("~/Dighouse/x"))
    }

    /// Official Claude Code auth status parsing, stream-json event translation, and harness labeling.
    func testClaudeHarnessAuthAndStreamTranslation() {
        let loggedIn = ClaudeHarness.parseAuthStatus(#"{"loggedIn":true,"email":"chris@example.com","subscriptionType":"max","authMethod":"claudeai"}"#)
        XCTAssertTrue(loggedIn.loggedIn)
        XCTAssertEqual(loggedIn.account, "chris@example.com")
        XCTAssertEqual(loggedIn.plan, "max")

        let loggedOut = ClaudeHarness.parseAuthStatus(#"{"loggedIn":false,"authMethod":"none"}"#)
        XCTAssertFalse(loggedOut.loggedIn)
        XCTAssertNil(loggedOut.account)

        XCTAssertEqual(ModelInfo.harnessName("claude/sonnet"), "Claude Code")
        XCTAssertEqual(ModelInfo.harnessName("gpt-6.1-terra"), "Codex")
        XCTAssertEqual(ModelInfo.harnessName("anthropic/claude-sonnet-5-5"), "Anthropic API")
        XCTAssertEqual(ModelInfo.harnessName("local/qwen2.5-vl"), "Local server")
        XCTAssertTrue(ChatModel.isClaudeThread("claude-123"))
        XCTAssertFalse(ChatModel.isClaudeThread("thr-123"))

        var toolMeta: [String: (server: String?, tool: String, args: JSON)] = [:]

        // Streaming text delta maps to ChatModel's live agentMessage delta.
        let deltaOut = ClaudeHarness.translateStreamJSON(
            ["type": "stream_event", "session_id": "sess-99", "event": ["type": "content_block_delta", "delta": ["type": "text_delta", "text": "Looking at the mound."]]],
            threadID: "claude-1", turnID: "t1", assistantItemID: "m1", toolMeta: &toolMeta
        )
        XCTAssertEqual(deltaOut.sessionID, "sess-99")
        XCTAssertEqual(deltaOut.events.first?.0, "item/agentMessage/delta")
        XCTAssertEqual(deltaOut.events.first?.1["delta"] as? String, "Looking at the mound.")

        // Dighouse MCP tool call translates to mcpToolCall item/started and item/completed.
        let useOut = ClaudeHarness.translateStreamJSON(
            ["type": "assistant", "message": ["content": [["type": "tool_use", "id": "tu-1", "name": "mcp__dighouse__view_tile", "input": ["tile": "T1"]]]]],
            threadID: "claude-1", turnID: "t1", assistantItemID: "m1", toolMeta: &toolMeta
        )
        XCTAssertEqual(useOut.events.first?.0, "item/started")
        let startedItem = useOut.events.first?.1["item"] as? JSON
        XCTAssertEqual(startedItem?["server"] as? String, "dighouse")
        XCTAssertEqual(startedItem?["tool"] as? String, "view_tile")

        let doneOut = ClaudeHarness.translateStreamJSON(
            ["type": "user", "message": ["content": [["type": "tool_result", "tool_use_id": "tu-1", "content": "ok", "is_error": false]]]],
            threadID: "claude-1", turnID: "t1", assistantItemID: "m1", toolMeta: &toolMeta
        )
        XCTAssertEqual(doneOut.events.first?.0, "item/completed")
        XCTAssertEqual((doneOut.events.first?.1["item"] as? JSON)?["status"] as? String, "completed")

        // Rate-limit event translates utilization (0.25 used -> 75% left) transparently.
        let rateOut = ClaudeHarness.translateStreamJSON(
            ["type": "rate_limit_event", "rate_limit_info": ["utilization": 0.25, "rateLimitType": "five_hour"]],
            threadID: "claude-1", turnID: "t1", assistantItemID: "m1", toolMeta: &toolMeta
        )
        XCTAssertEqual(rateOut.usageLeft, 75)
        XCTAssertEqual(rateOut.usageNote, "five_hour")

        // Internal ToolSearch plumbing is hidden from chat tool cards, while per-step assistant usage is emitted.
        let searchOut = ClaudeHarness.translateStreamJSON(
            ["type": "assistant", "message": [
                "usage": ["input_tokens": 1000, "cache_read_input_tokens": 20_000, "output_tokens": 200],
                "content": [["type": "tool_use", "id": "ts-1", "name": "ToolSearch", "input": ["query": "find_data"]]],
            ]],
            threadID: "claude-1", turnID: "t1", assistantItemID: "m1", toolMeta: &toolMeta
        )
        XCTAssertFalse(searchOut.events.contains { $0.0 == "item/started" })
        let usageEvent = searchOut.events.first { $0.0 == "thread/tokenUsage/updated" }
        XCTAssertEqual(((usageEvent?.1["tokenUsage"] as? JSON)?["last"] as? JSON)?["totalTokens"] as? Int, 21_200)
    }

    @MainActor
    func testToolsClientRunsDirectMCPWithoutCodex() async throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dighouse-tools-test-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: dir) }

        let script = dir.appendingPathComponent("fake-mcp.py")
        let py = """
        #!/usr/bin/env python3
        import json, sys
        for raw in sys.stdin:
            raw = raw.strip()
            if not raw:
                continue
            msg = json.loads(raw)
            mid = msg.get("id")
            method = msg.get("method")
            if method == "initialize":
                out = {"jsonrpc": "2.0", "id": mid, "result": {"protocolVersion": "2024-11-05", "capabilities": {"tools": {}}, "serverInfo": {"name": "fake", "version": "0.1"}}}
            elif method == "tools/list":
                out = {"jsonrpc": "2.0", "id": mid, "result": {"tools": [{"name": "ping"}, {"name": "rows"}, {"name": "fail"}]}}
            elif method == "tools/call":
                name = msg["params"]["name"]
                args = msg["params"].get("arguments", {})
                if name == "ping":
                    out = {"jsonrpc": "2.0", "id": mid, "result": {"content": [{"type": "text", "text": json.dumps({"echo": args.get("msg")})}], "isError": False}}
                elif name == "rows":
                    out = {"jsonrpc": "2.0", "id": mid, "result": {"content": [{"type": "text", "text": "{\\"a\\":1}"}, {"type": "text", "text": "{\\"a\\":2}"}], "isError": False}}
                else:
                    out = {"jsonrpc": "2.0", "id": mid, "result": {"content": [{"type": "text", "text": "boom"}], "isError": True}}
            else:
                continue
            sys.stdout.write(json.dumps(out) + "\\n")
            sys.stdout.flush()
        """
        try py.write(to: script, atomically: true, encoding: .utf8)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: script.path)

        let client = ToolsClient()
        await client.start(toolsBinary: script.path, path: "/usr/bin:/bin")
        defer { client.stop() }

        XCTAssertTrue(client.ready)
        XCTAssertEqual(client.toolCount, 3)

        let ping = try await client.callTool("ping", ["msg": "hello"])
        XCTAssertTrue(ping.contains("\"echo\""))
        XCTAssertTrue(ping.contains("hello"))

        let rows = try await client.callTool("rows", [:])
        XCTAssertEqual(Engine.rows(rows).count, 2)

        do {
            _ = try await client.callTool("fail", [:])
            XCTFail("Expected isError tool call to throw")
        } catch {
            XCTAssertTrue(error.localizedDescription.contains("boom"))
        }
    }

    @MainActor
    func testClaudeHarnessSubprocessMultiSegmentAndResume() async throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dighouse-claude-test-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: dir) }

        let argsLog = dir.appendingPathComponent("argv.log")
        let script = dir.appendingPathComponent("fake-claude.py")
        // Emits: text delta -> tool_use -> tool_result (with huge base64 data) -> post-tool text delta -> rate_limit_event -> result (NO trailing newline!)
        let py = """
        #!/usr/bin/env python3
        import json, sys
        with open(\(String(reflecting: argsLog.path)), "a") as f:
            f.write(json.dumps(sys.argv[1:]) + "\\n")
        _ = sys.stdin.readline()
        events = [
            {"type": "stream_event", "session_id": "sess-live-1", "event": {"type": "content_block_delta", "delta": {"type": "text_delta", "text": "Checking lidar..."}}},
            {"type": "assistant", "message": {"content": [{"type": "tool_use", "id": "tu-42", "name": "mcp__dighouse__find_data", "input": {"west": -83.0}}]}},
            {"type": "user", "message": {"content": [{"type": "tool_result", "tool_use_id": "tu-42", "content": [{"type": "text", "text": "found 2 surveys"}, {"type": "image", "source": {"data": "A" * 10000}}], "is_error": False}]}},
            {"type": "stream_event", "session_id": "sess-live-1", "event": {"type": "content_block_delta", "delta": {"type": "text_delta", "text": "Found two surveys."}}},
            {"type": "rate_limit_event", "rate_limit_info": {"utilization": 0.2, "rateLimitType": "five_hour"}},
            {"type": "result", "session_id": "sess-live-1", "is_error": False, "result": "Found two surveys.", "usage": {"input_tokens": 120, "output_tokens": 30}},
        ]
        for idx, ev in enumerate(events):
            line = json.dumps(ev)
            # Omit trailing newline on the final line to prove termination drain flushes partial buffers.
            sys.stdout.write(line + ("\\n" if idx < len(events) - 1 else ""))
            sys.stdout.flush()
        """
        try py.write(to: script, atomically: true, encoding: .utf8)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: script.path)

        let harness = ClaudeHarness()
        harness.directoryOverride = dir
        let thread = harness.createThread(cwd: dir.path, title: "Test", named: true, model: "claude/sonnet")

        func runTurn(_ prompt: String) async -> [(String, JSON)] {
            var seen: [(String, JSON)] = []
            await withCheckedContinuation { (done: CheckedContinuation<Void, Never>) in
                harness.onNotification = { method, params in
                    seen.append((method, params))
                    if method == "turn/completed" { done.resume() }
                }
                harness.sendTurn(
                    threadID: thread.id, cwd: dir.path, model: "claude/sonnet", effort: "medium",
                    instructions: "test", text: prompt, imagePaths: [],
                    claudeBinary: script.path, toolsBinary: "/bin/echo", pathEnv: "/usr/bin:/bin"
                )
            }
            return seen
        }

        let events1 = await runTurn("Search Ohio")
        // Expect chronological ordering: agentMessage seg 0 -> mcpToolCall started/completed -> agentMessage seg 1 -> tokenUsage -> turn/completed.
        let startedTypes = events1.filter { $0.0 == "item/started" }.compactMap { ($0.1["item"] as? JSON)?["type"] as? String }
        XCTAssertEqual(startedTypes, ["agentMessage", "mcpToolCall", "agentMessage"])
        let completedTurn = events1.last { $0.0 == "turn/completed" }?.1["turn"] as? JSON
        XCTAssertEqual(completedTurn?["status"] as? String, "completed")
        XCTAssertEqual(harness.usageLeft, 80)
        XCTAssertEqual(harness.usageNote, "five_hour")
        XCTAssertEqual(harness.thread(id: thread.id)?.sessionId, "sess-live-1")
        XCTAssertTrue(events1.contains { $0.0 == "thread/tokenUsage/updated" })

        // Turn 2 must pass `--resume sess-live-1` to Claude Code.
        _ = await runTurn("Next step")
        let logged = try String(contentsOf: argsLog, encoding: .utf8).split(separator: "\n")
        XCTAssertEqual(logged.count, 2)
        XCTAssertFalse(logged[0].contains("--resume"))
        XCTAssertTrue(logged[1].contains("--resume"))
        XCTAssertTrue(logged[1].contains("sess-live-1"))

        // Fork (duplicate), move into a project folder, and undo last turn all work locally without Codex.
        let copy = harness.duplicate(threadID: thread.id, title: "Copy of Test")
        XCTAssertNotNil(copy)
        XCTAssertNotEqual(copy?.id, thread.id)
        XCTAssertNil(copy?.sessionId)
        XCTAssertEqual(copy?.messages.count, harness.thread(id: thread.id)?.messages.count)

        let projectDir = dir.appendingPathComponent("ohio-project").path
        let moved = harness.move(threadID: thread.id, toCwd: projectDir, title: "Choosing Ohio")
        XCTAssertEqual(moved?.cwd, projectDir)
        XCTAssertEqual(moved?.title, "Choosing Ohio")
        XCTAssertNil(moved?.sessionId)
        XCTAssertEqual(harness.listThreads(cwd: projectDir).map(\.id), [thread.id])

        let undone = harness.undoLastTurn(threadID: thread.id)
        XCTAssertEqual(undone, "Next step")
        XCTAssertEqual(harness.readItems(threadID: thread.id).filter { $0.kind == .user }.count, 1)

        // Safe update filename sanitization blocks path traversal tags.
        XCTAssertEqual(Updates.safeVersionFilename("v0.3.0"), "0.3.0")
        XCTAssertEqual(Updates.safeVersionFilename("0.3.1-beta_1"), "0.3.1-beta_1")
        XCTAssertEqual(Updates.safeVersionFilename("../../etc/passwd"), "update")
        XCTAssertEqual(Updates.safeVersionFilename("   "), "update")

        // Claude OAuth URL extraction strips ANSI escapes cleanly.
        let osc = "Opening browser to sign in…\r\nIf the browser didn't open, visit: \u{001B}]8;;https://claude.com/cai/oauth/authorize?code=true\u{0007}https://claude.com/cai/oauth/authorize?code=true\u{001B}]8;;\u{0007}\r\nPaste code here if prompted > "
        XCTAssertEqual(ClaudeHarness.extractAuthURL(from: osc)?.absoluteString, "https://claude.com/cai/oauth/authorize?code=true")

        // Clean environment strips IDE/proxy vars that break Claude browser OAuth or nested CLI runs.
        let cleaned = ClaudeHarness.cleanEnvironment(
            from: ["HOME": "/Users/test", "BROWSER": "/bad/browser", "CLAUDECODE": "1", "CLAUDE_CODE_ENTRYPOINT": "cli", "ANTHROPIC_BASE_URL": "http://127.0.0.1:10100"],
            pathEnv: "/usr/bin:/bin"
        )
        XCTAssertNil(cleaned["BROWSER"])
        XCTAssertNil(cleaned["CLAUDECODE"])
        XCTAssertNil(cleaned["CLAUDE_CODE_ENTRYPOINT"])
        XCTAssertNil(cleaned["ANTHROPIC_BASE_URL"])
        XCTAssertEqual(cleaned["PATH"], "/usr/bin:/bin")
        XCTAssertEqual(cleaned["HOME"], "/Users/test")
    }

    @MainActor
    func testClaudeHarnessSignInSubmitsCodeOverStdin() async throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dighouse-claude-auth-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: dir) }

        let marker = dir.appendingPathComponent("logged-in.txt")
        let script = dir.appendingPathComponent("fake-claude-auth.py")
        let py = """
        #!/usr/bin/env python3
        import json, os, sys
        marker = \(String(reflecting: marker.path))
        if len(sys.argv) >= 3 and sys.argv[1] == "auth" and sys.argv[2] == "status":
            if os.path.exists(marker):
                print(json.dumps({"loggedIn": True, "email": "ada@example.org", "subscriptionType": "pro", "authMethod": "claude.ai"}))
            else:
                print(json.dumps({"loggedIn": False, "authMethod": "none"}))
            sys.exit(0)
        if len(sys.argv) >= 3 and sys.argv[1] == "auth" and sys.argv[2] == "login":
            sys.stdout.write("Opening browser to sign in…\\nIf the browser didn't open, visit: https://claude.com/cai/oauth/authorize?code=true&redirect_uri=https%3A%2F%2Fplatform.claude.com%2Foauth%2Fcode%2Fcallback\\nPaste code here if prompted > ")
            sys.stdout.flush()
            code = sys.stdin.readline().strip()
            if code == "test-code#state1":
                with open(marker, "w") as f:
                    f.write(code)
                sys.exit(0)
            sys.stderr.write("Invalid code\\n")
            sys.exit(1)
        """
        try py.write(to: script, atomically: true, encoding: .utf8)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: script.path)

        let harness = ClaudeHarness()
        let loginTask = Task { @MainActor in
            try await harness.signIn(claude: script.path, pathEnv: "/usr/bin:/bin")
        }
        // Wait until the fake CLI prompts for the OAuth code, then submit it via stdin.
        for _ in 0..<40 where !harness.awaitingCode {
            try await Task.sleep(for: .milliseconds(50))
        }
        XCTAssertTrue(harness.signingIn)
        XCTAssertTrue(harness.awaitingCode)
        XCTAssertEqual(harness.signInURL?.host, "claude.com")
        harness.submitSignInCode("test-code#state1")

        try await loginTask.value
        XCTAssertTrue(harness.loggedIn)
        XCTAssertEqual(harness.account, "ada@example.org")
        XCTAssertEqual(harness.plan, "pro")
        XCTAssertFalse(harness.signingIn)
    }

    /// Codex engine arguments disable shell snapshots and define named permission profiles blocking reads across `~`.
    func testCodexEngineArgumentsIncludeReadConfinementProfiles() {
        let home = "/Users/example"
        let insideHome = home + "/Library/Application Support/Dighouse/engine/codex"
        let args = Engine.engineArguments(
            codexBinary: insideHome,
            toolsBinary: "/opt/dighouse/dighouse-tools",
            extraServers: [],
            withPermissionProfiles: true,
            home: home
        )
        XCTAssertTrue(args.contains("features.memories=false"))
        XCTAssertTrue(args.contains("features.shell_snapshot=false"))
        XCTAssertTrue(args.contains("default_permissions=\"dighouse\""))
        XCTAssertTrue(args.contains("permissions.dighouse.extends=\":workspace\""))
        XCTAssertTrue(args.contains("permissions.dighouse_readonly.extends=\":read-only\""))
        let wsFs = args.first { $0.hasPrefix("permissions.dighouse.filesystem=") } ?? ""
        XCTAssertTrue(wsFs.contains("\"~\"=\"deny\""))
        XCTAssertTrue(wsFs.contains("\":workspace_roots\"=\"write\""))
        XCTAssertTrue(wsFs.contains("\"\(home)/Library/Application Support/Dighouse/engine\"=\"read\""))

        // A codex binary outside home (e.g. Homebrew) needs no home-dir read exception.
        let brewArgs = Engine.engineArguments(
            codexBinary: "/opt/homebrew/bin/codex",
            toolsBinary: "/opt/dighouse/dighouse-tools",
            extraServers: [],
            withPermissionProfiles: true,
            home: home
        )
        let brewFs = brewArgs.first { $0.hasPrefix("permissions.dighouse.filesystem=") } ?? ""
        XCTAssertEqual(brewFs, "permissions.dighouse.filesystem={\"~\"=\"deny\",\":workspace_roots\"=\"write\"}")

        // Legacy fallback omits permission profile flags cleanly.
        let legacy = Engine.engineArguments(
            codexBinary: "/opt/homebrew/bin/codex",
            toolsBinary: "/opt/dighouse/dighouse-tools",
            extraServers: [],
            withPermissionProfiles: false,
            home: home
        )
        XCTAssertFalse(legacy.contains { $0.hasPrefix("default_permissions=") || $0.hasPrefix("permissions.") })
    }

    /// Paths under ~/Dighouse are never flagged as iCloud and require no Mobile Documents probe; Mobile Documents is flagged directly.
    func testInCloudMatchesMobileDocumentsWithoutFlaggingLocalProjects() {
        let prev = getenv("DIGHOUSE_HOME").map { String(cString: $0) }
        let fakeHome = FileManager.default.temporaryDirectory.appendingPathComponent("dh-home-\(UUID().uuidString)").path
        setenv("DIGHOUSE_HOME", fakeHome, 1)
        defer {
            if let prev { setenv("DIGHOUSE_HOME", prev, 1) } else { unsetenv("DIGHOUSE_HOME") }
        }
        XCTAssertFalse(Paths.inCloud(fakeHome + "/Dighouse/serpent-mound"))
        XCTAssertFalse(Paths.inCloud(fakeHome + "/GitHub/dighouse"))
        XCTAssertTrue(Paths.inCloud(fakeHome + "/Library/Mobile Documents/com~apple~CloudDocs/Dighouse"))
    }
}
