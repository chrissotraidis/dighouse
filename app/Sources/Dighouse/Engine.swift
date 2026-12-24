import AppKit
import Foundation

struct EngineError: LocalizedError {
    let message: String
    var errorDescription: String? { message }

    /// Providers often wrap their message in JSON; show the sentence inside.
    static func plain(_ raw: String) -> String {
        guard let data = raw.data(using: .utf8), let outer = try? JSONSerialization.jsonObject(with: data) as? JSON else { return raw }
        return (outer["error"] as? JSON)?["message"] as? String ?? outer["message"] as? String ?? raw
    }
}

/// Splits the engine's output into messages on a background queue, so a large reply never stalls the window.
private final class LineParser: @unchecked Sendable {
    private var buffer = Data()

    func feed(_ data: Data) -> [JSON] {
        var out: [JSON] = []
        var rest = data[...]
        // Only the new bytes are searched for a line end, so a reply of many megabytes is read once.
        while let newline = rest.firstIndex(of: 0x0A) {
            buffer.append(rest[..<newline])
            if let message = try? JSONSerialization.jsonObject(with: buffer) as? JSON, let light = Self.scrub(message) as? JSON {
                out.append(light)
            }
            buffer.removeAll(keepingCapacity: true)
            rest = rest[rest.index(after: newline)...]
        }
        buffer.append(rest)
        return out
    }

    /// Tool results carry images as long base64 strings. The app shows the files instead, so drop them here.
    private static func scrub(_ value: Any) -> Any {
        if let dict = value as? JSON {
            var out = JSON(minimumCapacity: dict.count)
            for (key, inner) in dict {
                if key == "data", let text = inner as? String, text.count > 4096 { out[key] = "" } else { out[key] = scrub(inner) }
            }
            return out
        }
        if let list = value as? [Any] { return list.map(scrub) }
        return value
    }
}

struct Connection: Identifiable {
    let name: String
    let tools: Int
    var id: String { name }
}

/// Direct stdio JSON-RPC 2.0 client to Dighouse's own local Python MCP server (`dighouse-tools`).
///
/// Running direct UI tool calls (Map, Decide, New project, Data, Records, second opinions) straight against
/// `dighouse-tools` removes any dependency on `codex app-server` for Claude-only users and keeps direct tool
/// calls fast and available even while Codex is stopped or signed out.
@MainActor
final class ToolsClient {
    private(set) var ready = false
    private(set) var toolCount = 0
    private var process: Process?
    private var input: FileHandle?
    private var nextID = 0
    private var waiting: [Int: CheckedContinuation<JSON, Error>] = [:]
    private var lastBinary: String?
    private var lastPath: String?
    private var lastEnv: [String: String] = [:]

    func start(toolsBinary: String, path: String, envOverrides: [String: String] = [:]) async {
        stop()
        lastBinary = toolsBinary
        lastPath = path
        lastEnv = envOverrides
        let p = Process()
        p.executableURL = URL(fileURLWithPath: toolsBinary)
        p.arguments = []
        var env = ProcessInfo.processInfo.environment
        env["PATH"] = path
        env["DIGHOUSE_PROJECTS_HOME"] = Paths.projectsHome.path
        env["DIGHOUSE_GITHUB_HOME"] = Paths.githubHome.path
        env["DIGHOUSE_KEYS"] = Keys.file.path
        for (k, v) in envOverrides { env[k] = v }
        p.environment = env
        let stdin = Pipe(), stdout = Pipe()
        p.standardInput = stdin
        p.standardOutput = stdout
        p.standardError = FileHandle.nullDevice
        let parser = LineParser()
        stdout.fileHandleForReading.readabilityHandler = { [weak self] handle in
            let data = handle.availableData
            guard !data.isEmpty else { return }
            let messages = parser.feed(data)
            guard !messages.isEmpty else { return }
            DispatchQueue.main.async { MainActor.assumeIsolated { messages.forEach { self?.dispatch($0) } } }
        }
        p.terminationHandler = { [weak self] _ in
            DispatchQueue.main.async { MainActor.assumeIsolated { self?.ended() } }
        }
        do { try p.run() } catch { return }
        process = p
        input = stdin.fileHandleForWriting
        do {
            let version = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0.3.0"
            _ = try await request("initialize", [
                "protocolVersion": "2024-11-05",
                "capabilities": [:] as JSON,
                "clientInfo": ["name": "dighouse", "version": version],
            ])
            send(["jsonrpc": "2.0", "method": "notifications/initialized"])
            ready = true
            if let listed = try? await request("tools/list", [:]),
               let tools = listed["tools"] as? [JSON] {
                toolCount = tools.count
            }
        } catch {
            stop()
        }
    }

    func stop() {
        process?.terminationHandler = nil
        process?.terminate()
        process = nil
        input = nil
        ready = false
        let all = waiting
        waiting = [:]
        all.values.forEach { $0.resume(throwing: EngineError(message: "The Dighouse tools server stopped.")) }
    }

    func callTool(_ tool: String, _ arguments: JSON) async throws -> String {
        if !ready, let bin = lastBinary, let path = lastPath {
            await start(toolsBinary: bin, path: path, envOverrides: lastEnv)
        }
        guard ready else { throw EngineError(message: "The Dighouse tools server is not running.") }
        let out = try await request("tools/call", ["name": tool, "arguments": arguments])
        let texts = (out["content"] as? [JSON] ?? []).compactMap { $0["text"] as? String }
        if out["isError"] as? Bool == true { throw EngineError(message: texts.joined(separator: "\n")) }
        return texts.count > 1 ? "[" + texts.joined(separator: ",") + "]" : texts.first ?? ""
    }

    private func ended() {
        ready = false
        process = nil
        input = nil
        let all = waiting
        waiting = [:]
        all.values.forEach { $0.resume(throwing: EngineError(message: "The Dighouse tools server stopped.")) }
    }

    private func request(_ method: String, _ params: JSON = [:]) async throws -> JSON {
        guard input != nil else { throw EngineError(message: "The Dighouse tools server is not running.") }
        nextID += 1
        let id = nextID
        return try await withCheckedThrowingContinuation { waiter in
            waiting[id] = waiter
            send(["jsonrpc": "2.0", "id": id, "method": method, "params": params])
        }
    }

    private func send(_ message: JSON) {
        guard let input, var data = try? JSONSerialization.data(withJSONObject: message) else { return }
        data.append(0x0A)
        try? input.write(contentsOf: data)
    }

    private func dispatch(_ message: JSON) {
        guard let id = message["id"] as? Int, let waiter = waiting.removeValue(forKey: id) else { return }
        if let error = message["error"] as? JSON {
            waiter.resume(throwing: EngineError(message: error["message"] as? String ?? "The tools server reported an error."))
        } else {
            waiter.resume(returning: message["result"] as? JSON ?? [:])
        }
    }
}

/// The Codex engine, run as a child process and spoken to in JSON lines.
@MainActor
final class Engine: ObservableObject {
    @Published var ready = false
    /// True when Dighouse's local MCP tools server is ready for direct UI tool calls (independent of Codex).
    @Published var directToolsReady = false
    /// True when direct tool calls can execute (either via direct `ToolsClient` or via Codex).
    var toolsReady: Bool { directToolsReady || ready }
    @Published var problem: String?
    @Published var account: String?
    @Published var accountType: String?
    @Published var plan: String?
    /// True when the engine runs on a pay-as-you-go OpenAI API key rather than a consumer ChatGPT subscription.
    var isAPIKey: Bool { accountType == "apiKey" || account == "an OpenAI API key" }
    /// True when signed in with a consumer ChatGPT plan, which is limited to interactive human-in-the-loop work.
    var isChatGPTSubscription: Bool { account != nil && !isAPIKey }
    @Published var models: [ModelInfo] = []
    @Published var defaultModel: String?
    @Published var connections: [Connection] = []
    @Published var plugins: [String] = []
    @Published var toolCount = 0
    /// True when the Codex engine accepted Dighouse's named permission profiles (blocking reads outside the workspace).
    private(set) var usesPermissionProfiles = false

    nonisolated static let workspaceProfile = "dighouse"
    nonisolated static let readOnlyProfile = "dighouse_readonly"

    /// Sandbox parameters for `thread/start`: named permission profiles when the engine supports them,
    /// falling back to legacy `sandbox` on older Codex binaries.
    func sandboxParams(readOnly: Bool) -> JSON {
        if usesPermissionProfiles {
            return ["permissions": readOnly ? Self.readOnlyProfile : Self.workspaceProfile]
        }
        return ["sandbox": readOnly ? "read-only" : "workspace-write"]
    }

    /// Build the CLI arguments for `codex app-server`. When `withPermissionProfiles` is true, defines named profiles
    /// that deny filesystem reads across `~` except the active workspace root (and the codex binary's folder if inside `~`).
    nonisolated static func engineArguments(
        codexBinary: String,
        toolsBinary: String,
        extraServers: [ToolServer],
        withPermissionProfiles: Bool = true,
        home: String = Paths.home
    ) -> [String] {
        var arguments = [
            "app-server",
            // Codex's memories hold notes from the person's other chats. A search works from the project's own record,
            // and a blind test must not learn the site's name from a note, so Dighouse's engine runs without them.
            "-c", "features.memories=false",
            // Avoid running the person's login shell rc files under Dighouse's process tree on startup.
            "-c", "features.shell_snapshot=false",
            "-c", "mcp_servers.dighouse.command=\(toml(toolsBinary))",
            "-c", "mcp_servers.dighouse.args=[]",
            "-c", "mcp_servers.dighouse.startup_timeout_sec=60",
            // Downloading a survey's tiles for a few square km can take well over the default five minutes.
            "-c", "mcp_servers.dighouse.tool_timeout_sec=1200",
            // Newer engines ask before every tool call. Dighouse's own tools are part of the app, so they are approved here;
            // tools the person adds still ask.
            "-c", "mcp_servers.dighouse.default_tools_approval_mode=\"approve\"",
            // The engine starts tool servers with only a few of its own variables, so the folders and key file go in
            // the server's own settings.
            "-c", "mcp_servers.dighouse.env={DIGHOUSE_PROJECTS_HOME=\(toml(Paths.projectsHome.path)),DIGHOUSE_GITHUB_HOME=\(toml(Paths.githubHome.path)),DIGHOUSE_KEYS=\(toml(Keys.file.path))}",
        ]
        if withPermissionProfiles {
            let resolvedDir = URL(fileURLWithPath: codexBinary).resolvingSymlinksInPath().deletingLastPathComponent().path
            let homePrefix = home.hasSuffix("/") ? home : home + "/"
            var wsRules = ["\"~\"=\"deny\"", "\":workspace_roots\"=\"write\""]
            var roRules = ["\"~\"=\"deny\"", "\":workspace_roots\"=\"read\""]
            // Seatbelt runs codex itself as its fs sandbox helper; if the binary lives under ~ (such as Dighouse's
            // downloaded copy or ~/.local/bin), allow read-only access to that folder so execvp succeeds.
            if resolvedDir.hasPrefix(homePrefix) {
                wsRules.append("\(toml(resolvedDir))=\"read\"")
                roRules.append("\(toml(resolvedDir))=\"read\"")
            }
            arguments += [
                "-c", "default_permissions=\(toml(Self.workspaceProfile))",
                "-c", "permissions.\(Self.workspaceProfile).extends=\":workspace\"",
                "-c", "permissions.\(Self.workspaceProfile).filesystem={\(wsRules.joined(separator: ","))}",
                "-c", "permissions.\(Self.readOnlyProfile).extends=\":read-only\"",
                "-c", "permissions.\(Self.readOnlyProfile).filesystem={\(roRules.joined(separator: ","))}",
            ]
        }
        for server in extraServers {
            let parts = Self.words(server.command)
            guard let command = parts.first, !server.key.isEmpty else { continue }
            arguments += ["-c", "mcp_servers.\(server.key).command=\(toml(command))",
                          "-c", "mcp_servers.\(server.key).args=[\(parts.dropFirst().map(toml).joined(separator: ","))]"]
        }
        return arguments
    }

    var onNotification: ((String, JSON) -> Void)?
    var onServerRequest: ((Any, String, JSON) -> Void)?

    private var process: Process?
    private let toolsClient = ToolsClient()
    /// Whether the engine process is up, so it can be asked to sign in before its models are listed.
    var running: Bool { process?.isRunning == true }
    private var input: FileHandle?
    private var nextID = 0
    private var waiting: [Int: CheckedContinuation<JSON, Error>] = [:]
    private var serviceThread: String?
    private var connectionsLoaded = false
    /// True once the engine has said what else is connected, so a page can tell "none" from "not read yet".
    @Published private(set) var connectionsRead = false

    /// Start the direct local MCP tools server so Map, Decide, New project, Data and Records work without Codex.
    func startTools(toolsBinary: String, path: String) async {
        await toolsClient.start(toolsBinary: toolsBinary, path: path)
        directToolsReady = toolsClient.ready
        if toolsClient.toolCount > 0 { toolCount = toolsClient.toolCount }
    }

    func stopTools() {
        toolsClient.stop()
        directToolsReady = false
    }

    func start(codex: String, toolsBinary: String, path: String, extraServers: [ToolServer]) async {
        // Prefer named permission profiles that block reads outside the project folder; fall back cleanly on older Codex binaries.
        if await launchEngine(codex: codex, toolsBinary: toolsBinary, path: path, extraServers: extraServers, withPermissionProfiles: true) {
            return
        }
        _ = await launchEngine(codex: codex, toolsBinary: toolsBinary, path: path, extraServers: extraServers, withPermissionProfiles: false)
    }

    private func launchEngine(
        codex: String,
        toolsBinary: String,
        path: String,
        extraServers: [ToolServer],
        withPermissionProfiles: Bool
    ) async -> Bool {
        stop()
        problem = nil
        connectionsLoaded = false
        connectionsRead = false
        usesPermissionProfiles = false
        let resolvedCodex = URL(fileURLWithPath: codex).resolvingSymlinksInPath().path
        let p = Process()
        p.executableURL = URL(fileURLWithPath: resolvedCodex)
        p.arguments = Self.engineArguments(
            codexBinary: resolvedCodex,
            toolsBinary: toolsBinary,
            extraServers: extraServers,
            withPermissionProfiles: withPermissionProfiles
        )
        var env = ProcessInfo.processInfo.environment
        env["PATH"] = path
        env.removeValue(forKey: "OPENAI_BASE_URL")
        // The engine keeps its chats in Dighouse's own folder, so they do not appear in the Codex app.
        Paths.prepareCodexHome()
        env["CODEX_HOME"] = Paths.codexHome.path
        p.environment = env
        let stdin = Pipe(), stdout = Pipe()
        p.standardInput = stdin
        p.standardOutput = stdout
        p.standardError = FileHandle.nullDevice
        let parser = LineParser()
        stdout.fileHandleForReading.readabilityHandler = { [weak self] handle in
            let data = handle.availableData
            guard !data.isEmpty else { return }
            let messages = parser.feed(data)
            guard !messages.isEmpty else { return }
            DispatchQueue.main.async { MainActor.assumeIsolated { messages.forEach { self?.dispatch($0) } } }
        }
        p.terminationHandler = { [weak self] _ in
            DispatchQueue.main.async { MainActor.assumeIsolated { self?.ended() } }
        }
        do { try p.run() } catch {
            problem = "Could not start the Codex engine: \(error.localizedDescription)"
            return false
        }
        process = p
        input = stdin.fileHandleForWriting
        do {
            // The experimental API is needed to read chats the engine stores page by page.
            _ = try await request("initialize", ["clientInfo": ["name": "dighouse", "title": "Dighouse", "version": Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0.3.0"],
                                                 "capabilities": ["experimentalApi": true]])
            send(["method": "initialized"])
            if withPermissionProfiles, let listed = try? await request("permissionProfile/list"),
               let rows = listed["data"] as? [JSON] {
                let allowed = Set(rows.compactMap { ($0["allowed"] as? Bool ?? true) ? ($0["id"] as? String) : nil })
                usesPermissionProfiles = allowed.contains(Self.workspaceProfile) && allowed.contains(Self.readOnlyProfile)
            }
            let who = try await request("account/read")
            if let acct = who["account"] as? JSON {
                account = Self.who(acct)
                accountType = acct["type"] as? String
                plan = acct["planType"] as? String
            } else {
                account = nil
                accountType = nil
                plan = nil
            }
            try await loadModels()
            var serviceParams: JSON = ["cwd": Paths.general.path, "ephemeral": true, "approvalPolicy": "never"]
            serviceParams.merge(sandboxParams(readOnly: true)) { _, new in new }
            let service = try await request("thread/start", serviceParams)
            serviceThread = (service["thread"] as? JSON)?["id"] as? String
            defaultModel = service["model"] as? String
            ready = true
            return true
        } catch {
            problem = "The Codex engine did not answer: \(error.localizedDescription)"
            stop()
            return false
        }
    }

    func stop() {
        process?.terminationHandler = nil
        process?.terminate()
        process = nil
        input = nil
        ready = false
        serviceThread = nil
    }

    private func ended() {
        ready = false
        problem = "The Codex engine stopped."
        let all = waiting
        waiting = [:]
        all.values.forEach { $0.resume(throwing: EngineError(message: "The Codex engine stopped.")) }
    }

    private func loadModels() async throws {
        var found: [ModelInfo] = []
        var cursor: String?
        repeat {
            var params: JSON = ["limit": 100]
            if let cursor { params["cursor"] = cursor }
            let page = try await request("model/list", params)
            for m in page["data"] as? [JSON] ?? [] where (m["hidden"] as? Bool) != true && !ModelInfo.unsupported(m["id"] as? String ?? "") {
                let inputs = m["inputModalities"] as? [String] ?? []
                found.append(ModelInfo(
                    id: m["id"] as? String ?? "",
                    name: m["displayName"] as? String ?? (m["id"] as? String ?? ""),
                    readsImages: inputs.contains("image"), hearsAudio: inputs.contains("audio"),
                    isDefault: m["isDefault"] as? Bool ?? false,
                    efforts: (m["supportedReasoningEfforts"] as? [JSON] ?? []).compactMap { $0["reasoningEffort"] as? String },
                    defaultEffort: m["defaultReasoningEffort"] as? String,
                    effortNotes: Dictionary((m["supportedReasoningEfforts"] as? [JSON] ?? []).compactMap { step in
                        guard let id = step["reasoningEffort"] as? String, let note = step["description"] as? String else { return nil }
                        return (id, note)
                    }, uniquingKeysWith: { first, _ in first })))
            }
            cursor = page["nextCursor"] as? String
        } while cursor != nil
        models = found
    }

    /// What the person's Codex setup adds: other tool servers and enabled plugins.
    /// Asked once per engine start, since listing every server's tools takes the engine a few seconds.
    func loadConnections() async {
        guard ready, !connectionsLoaded else { return }
        connectionsLoaded = true
        if let listed = try? await request("mcpServerStatus/list") {
            let servers = listed["data"] as? [JSON] ?? []
            toolCount = (servers.first { $0["name"] as? String == "dighouse" }?["tools"] as? JSON)?.count ?? 0
            connections = servers.compactMap { server in
                guard let name = server["name"] as? String, name != "dighouse" else { return nil }
                return Connection(name: name, tools: (server["tools"] as? JSON)?.count ?? 0)
            }.sorted { $0.tools > $1.tools }
        }
        if let installed = try? await request("plugin/installed") {
            plugins = (installed["marketplaces"] as? [JSON] ?? []).flatMap { $0["plugins"] as? [JSON] ?? [] }
                .filter { $0["installed"] as? Bool == true && $0["enabled"] as? Bool == true }
                .compactMap { $0["name"] as? String }.sorted()
        }
        connectionsRead = true
    }

    // MARK: talking to the engine

    /// Sign the engine in with ChatGPT from the app: it hands out a sign-in page, the person signs in in their browser,
    /// and the account shows here once the engine has it. Dighouse never sees the password.
    func signIn() async throws {
        let reply = try await request("account/login/start", ["type": "chatgpt"])
        guard let link = reply["authUrl"] as? String, let url = URL(string: link) else { throw EngineError(message: "The engine gave no sign-in page.") }
        NSWorkspace.shared.open(url)
        for _ in 0..<300 {
            try await Task.sleep(for: .seconds(1))
            if let who = try? await request("account/read"), let acct = who["account"] as? JSON {
                account = Self.who(acct)
                accountType = acct["type"] as? String
                plan = acct["planType"] as? String
                return
            }
        }
        throw EngineError(message: "Sign-in did not finish within five minutes. Press Sign in to try again.")
    }

    /// Sign the engine in with an OpenAI API key, for a person without a ChatGPT plan. Each request is billed to the key.
    func signIn(apiKey: String) async throws {
        let key = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        // The engine takes any text as a key, so ask OpenAI first: a mistyped key should fail here, not at the first search.
        var check = URLRequest(url: URL(string: "https://api.openai.com/v1/models")!)
        check.setValue("Bearer " + key, forHTTPHeaderField: "Authorization")
        check.timeoutInterval = 15
        let status: Int
        do { status = ((try await URLSession.shared.data(for: check)).1 as? HTTPURLResponse)?.statusCode ?? 0 }
        catch { throw EngineError(message: "Could not reach OpenAI to check the key: \(error.localizedDescription)") }
        guard status == 200 else {
            throw EngineError(message: status == 401 ? "OpenAI did not accept the key. Check it and paste it again." : "OpenAI answered \(status) when the key was checked.")
        }
        _ = try await request("account/login/start", ["type": "apiKey", "apiKey": key])
        guard let acct = (try await request("account/read"))["account"] as? JSON else { throw EngineError(message: "The engine did not take the key.") }
        // Save the key in Dighouse's mode-600 keys.json so bulk tile screening and direct second opinions work too.
        Keys.write("openai_api_key", key)
        account = Self.who(acct)
        accountType = acct["type"] as? String ?? "apiKey"
        plan = nil
    }

    /// Sign out of Dighouse's isolated Codex folder without touching ~/.codex/auth.json.
    func signOut() {
        stop()
        let auth = Paths.codexHome.appendingPathComponent("auth.json")
        try? FileManager.default.removeItem(at: auth)
        account = nil
        accountType = nil
        plan = nil
        models = []
    }

    /// The account in words: an email for a ChatGPT sign-in, or what kind of key it is.
    static func who(_ acct: JSON) -> String {
        if let email = acct["email"] as? String, !email.isEmpty { return email }
        switch acct["type"] as? String {
        case "apiKey": return "an OpenAI API key"
        case "amazonBedrock": return "Amazon Bedrock"
        default: return acct["type"] as? String ?? "an account"
        }
    }

    func request(_ method: String, _ params: JSON = [:]) async throws -> JSON {
        guard input != nil else { throw EngineError(message: "The Codex engine is not running.") }
        nextID += 1
        let id = nextID
        return try await withCheckedThrowingContinuation { waiter in
            waiting[id] = waiter
            send(["id": id, "method": method, "params": params])
        }
    }

    func respond(to id: Any, result: JSON) { send(["id": id, "result": result]) }

    func refuse(_ id: Any, _ why: String) { send(["id": id, "error": ["code": -32601, "message": why]]) }

    /// Call one Dighouse tool directly, without an agent, and return its text.
    /// Prefers the direct local `dighouse-tools` MCP process (so Claude-only users need zero Codex),
    /// falling back to Codex's MCP bridge only when the direct tools server is unavailable.
    func callTool(_ tool: String, _ arguments: JSON) async throws -> String {
        if toolsClient.ready || !ready {
            let reply = try await toolsClient.callTool(tool, arguments)
            directToolsReady = toolsClient.ready
            return reply
        }
        let out = try await request("mcpServer/tool/call", [
            "threadId": serviceThread ?? "", "server": "dighouse", "tool": tool, "arguments": arguments,
        ])
        let texts = (out["content"] as? [JSON] ?? []).compactMap { $0["text"] as? String }
        if out["isError"] as? Bool == true { throw EngineError(message: texts.joined(separator: "\n")) }
        // A tool that returns a list sends one block per entry; put them back together as one JSON list.
        return texts.count > 1 ? "[" + texts.joined(separator: ",") + "]" : texts.first ?? ""
    }

    /// The entries of a tool reply that is a list, or a single entry.
    static func rows(_ text: String) -> [JSON] {
        let parsed = try? JSONSerialization.jsonObject(with: Data(text.utf8))
        if let list = parsed as? [JSON] { return list }
        if let one = parsed as? JSON { return [one] }
        return []
    }

    private func send(_ message: JSON) {
        guard let input, var data = try? JSONSerialization.data(withJSONObject: message) else { return }
        data.append(0x0A)
        try? input.write(contentsOf: data)
    }

    private func dispatch(_ message: JSON) {
        let method = message["method"] as? String
        if let method, let id = message["id"] {
            onServerRequest?(id, method, message["params"] as? JSON ?? [:])
        } else if let method {
            onNotification?(method, message["params"] as? JSON ?? [:])
        } else if let id = message["id"] as? Int, let waiter = waiting.removeValue(forKey: id) {
            if let error = message["error"] as? JSON {
                waiter.resume(throwing: EngineError(message: error["message"] as? String ?? "The engine reported an error."))
            } else {
                waiter.resume(returning: message["result"] as? JSON ?? [:])
            }
        }
    }

    nonisolated private static func toml(_ s: String) -> String {
        "\"" + s.replacingOccurrences(of: "\\", with: "\\\\").replacingOccurrences(of: "\"", with: "\\\"") + "\""
    }

    /// Split a command into words, keeping anything inside double quotes together so paths may hold spaces.
    nonisolated static func words(_ command: String) -> [String] {
        var out: [String] = []
        var word = ""
        var quoted = false
        for c in command {
            if c == "\"" { quoted.toggle() } else if c == " ", !quoted {
                if !word.isEmpty { out.append(word); word = "" }
            } else { word.append(c) }
        }
        if !word.isEmpty { out.append(word) }
        return out
    }
}
