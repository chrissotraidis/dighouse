# Building Dighouse from source

Most people should download the app instead: see [GETTING_STARTED.md](GETTING_STARTED.md). This page is for building it yourself. Dighouse runs on a Mac with Apple silicon (M1 or later) and macOS 14 or later. Setup takes about fifteen minutes plus the Xcode download, most of it waiting.

## What you need

- **Codex**, installed and signed in for the Mac setup script. The script checks the CLI from the Codex app or a standalone installation. In the built app you can choose Codex or Claude Code for interactive searches.
- **uv**, a small program that runs Dighouse's archaeology tools in their own Python.
- **Xcode**, Apple's developer app, to build Dighouse. It is free from the App Store; open it once after installing.

The setup script checks these tools, helps you install them, then builds and opens the app.

## Set it up

Open Terminal and run:

~~~sh
git clone https://github.com/chrissotraidis/dighouse.git
cd dighouse
./scripts/setup.sh
~~~

If the script stops, it says what to install and how. Do that, then run it again.

## The first launch

1. **Welcome.** A guide of three steps. It fetches the Codex engine if none is found and prepares the tools, which takes a few minutes the first time. On its Set up step, **Sign in with ChatGPT** opens the sign-in page in your browser, or, without a ChatGPT plan, paste an OpenAI API key, billed to the key. With Claude Code installed, press **Sign in with Claude** to search in Dighouse using your Claude plan.
2. **Choose a model** in Settings, Account and models. The agent model must read images, because the agent looks at pictures of the ground. A cheaper model is fine to start.
3. **Optional: a second-opinion model.** Each find can get a second opinion from a model made by a different company by adding an Anthropic API key under Settings, Account and models, Claude (Claude Sonnet 5.5 or Haiku 5.5 over Anthropic's official API). Without one, the second opinion comes from a different OpenAI model (GPT-6 Luna by default), and the record says so.
4. **Try it.** On Home, press **Pick a place on the map** or start the ten-minute project at Serpent Mound. If you signed in to Codex with an OpenAI API key, you can also press **Find something** and choose how long to search. [GETTING_STARTED.md](GETTING_STARTED.md) explains what you will see.

## If you use Claude

In Dighouse 0.3.0, install Claude Code and choose **Sign in with Claude** in Settings under **Account and models**. Select a Claude model to chat and use the archaeology tools with Codex signed out. The same card also offers these options.

- **Second opinions and bulk screening from Claude (Anthropic API key).** Paste an Anthropic API key from the Claude Console (billed per use, or drawn from bundled Max/Team API credits) and choose *Claude Sonnet 5.5 (Anthropic API)* or *Claude Haiku 5.5 (Anthropic API)*. Requests go directly to `https://api.anthropic.com/v1/messages`, never through a proxy or `claude -p` subprocess.
- **Searching from Claude Code (Claude plan).** With [Claude Code](https://docs.claude.com/en/docs/claude-code/setup) on the Mac, **Add to Claude Code** gives Claude Code Dighouse's MCP tools and search guide so your Claude subscription stays strictly in Claude's own official harness. Ask Claude Code to search a place; the project it makes appears in Dighouse, to look at and decide. **Remove** takes both out again.

## Where things go

- **Projects** are folders in `~/Dighouse`, each with its own documents and git history. Choose *Work out of my GitHub folder* on New project to put one in `~/GitHub` instead.
- **Chats** are kept by Dighouse itself, in `~/Library/Application Support/Dighouse`. They do not appear in the Codex app.
- **Locations** of finds stay in each project's `private/` folder, on this Mac. Publishing a project to GitHub leaves them out, so keep your own backup of `private/` if the locations matter to you.

## If something goes wrong

| What you see | What to do |
|---|---|
| "Codex is not signed in" | Press **Sign in with ChatGPT** on the welcome checklist and finish signing in in your browser. |
| "Agent engine not found" | Press **Install it** on the welcome checklist, or install Codex yourself, then press Check again. |
| The tools never finish preparing | Check the Mac is online; quit and reopen Dighouse. |
| "The second model is refused" | Its provider turned the request down. Choose another model in Settings, Account and models. |
| A place "has no open data" | Dighouse only reaches places with open lidar or sonar. The map on Home, under Places to start, shades them. |

## Updating

~~~sh
cd dighouse
git pull
./scripts/setup.sh
~~~

Your projects, chats and settings stay as they are.
