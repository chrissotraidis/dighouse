# Your first hour with Dighouse

Dighouse helps you look for earthworks and other remains that may not be on record yet, in open lidar: laser scans that see the ground through the trees. An AI agent does the slow work and writes down every step. You decide what each find is, and you decide whether to tell anyone. Nothing is ever called new: a find that matches nothing in the sources read is "no match in the sources read", and the people who keep the official record are the ones who can say more.

## What you need

- A Mac with Apple silicon (M1 or later) and macOS 14 or later, or a 64-bit PC with Windows 10 or 11.
- For interactive searches in 0.3.0, a ChatGPT plan with Codex, an OpenAI API key, or a Claude plan with Claude Code installed.
- An internet connection. A search downloads a few megabytes of ground for each square km.

## Which account

| You have | Searches in the app | Second opinions and bulk screening | What it costs |
|---|---|---|---|
| A ChatGPT plan that includes Codex | Interactive searches while you watch (unattended multi-hour sessions need an API key, to protect your plan) | Interactive GPT-6 Luna in Codex when you ask; add an API key for fast bulk screening | Uses your ChatGPT plan's usage. |
| An OpenAI API key | Interactive searches and unattended **Find something** sessions | Fast direct OpenAI API second opinions and bulk tile screening | Billed per use by OpenAI. Not measured yet. |
| A Claude plan (with Claude Code) | Interactive searches right inside Dighouse on Anthropic's official Claude Code harness (or from Terminal Claude Code) | Add an Anthropic API key (or local model) for fast bulk screening and batch second opinions | Uses your Claude plan's usage. |
| An Anthropic API key | Pair with ChatGPT, OpenAI or Claude Code | Fast direct Claude Sonnet 5.5 / Haiku 5.5 second opinions and bulk tile screening over Anthropic's official API (with prompt caching) | Billed per use by Anthropic (or bundled Max/Team API credits). |
| A local vision model (Ollama, LM Studio, MLX) | Pair with ChatGPT, OpenAI or Claude Code | Free offline bulk tile screening and second opinions on your computer (Settings, Account and models, Local vision model) | $0 API spend. |
| Claude Code or Codex, without the app | The tools run in either, on any computer with Python ([SETUP.md](SETUP.md#if-you-use-claude)) | Ask the agent, or set `OPENAI_API_KEY` / `ANTHROPIC_API_KEY` | Your plan or API key. |

To protect your accounts from provider restrictions, each subscription stays on its own official harness: ChatGPT runs only interactively in Codex, Claude plans run only in Claude Code, and Dighouse never routes through third-party proxies such as OpenCodex or spawns `claude -p` batches. For direct API keys, Settings lets you set a per-project **API spend limit** (default $5) so bulk screening and second opinions stop before spending past it. Dighouse also watches a ChatGPT plan's usage: interactive second opinions wait while less than 20% is left, and a running session closes below 10%.

## Install it

**On a Mac.** Download `Dighouse-<version>.dmg` from the [latest release](https://github.com/chrissotraidis/dighouse/releases/latest), open it and drag Dighouse to Applications. It is signed and notarized by Apple, so it opens like any app you download.

**On Windows.** Download `DighouseApp-win-Setup.exe` from the [latest release](https://github.com/chrissotraidis/dighouse/releases/latest) and open it.

1. The file is not signed yet, so Windows may say "Windows protected your PC". Click **More info**, then **Run anyway**.
2. Dighouse installs for you alone and opens. It is in the Start menu as **Dighouse** from then on.
3. To remove it, open Settings, Apps, Installed apps, and uninstall **Dighouse**. Your projects and settings stay.

To build it yourself instead, see [SETUP.md](SETUP.md).

## The first launch

Dighouse opens on a guide of three steps:

1. **Welcome.** What Dighouse does. While you read, it fetches what it runs on: OpenAI's Codex engine from its GitHub releases, into Dighouse's own folder, if your computer has none, and its archaeology tools. The first time takes a few minutes: on a Windows PC with nothing installed it downloaded about 330 MB and took about five minutes. Get started can be pressed while it works. A downloaded Dighouse carries everything the tools need.
2. **Set up.** Give it a model to think with. Press **Sign in with ChatGPT** and sign in in your browser (Dighouse never sees your password), or paste an OpenAI API key. Then pick the model that runs the search. It must be able to read images. With a Claude plan and Claude Code installed, press **Sign in with Claude** to search inside Dighouse.
3. **First search.** **Start the guided search** takes you through one real search at Serpent Mound, a step at a time.

## Your first search

There are two good first steps.

- **The first project at Serpent Mound**, about ten minutes, one step at a time: get the ground, look at it, open a find, read its record and decide what it is.
- **Find something.** Sign in to Codex with an OpenAI API key, then press **Find something** on Home and choose how long to run. The agent picks a region with open lidar and little on record, preferring one where a site register is open, names a project after it, and searches it area by area. Every tile is looked at in bulk by a low-cost model, then the agent looks closely where something showed, measures each find, checks open maps and the records, and searches what is published. You can watch, steer or stop it at any point.

At the top of every project, a line says what a search there can do:

- **Can find and check**: open lidar, and an official site register Dighouse reads in full (Norway; Denmark once its free token is set). Each find is checked against it.
- **Can find, not fully check**: open lidar, but the official record is closed or partial (the United States; England and Navarre, whose open lists hold protected sites only; most other places). A find there can only be checked against open lists, so the office that keeps the record is the one to ask.
- **No open lidar yet**: Dighouse cannot search there.

## Deciding

What needs you waits on Home under **Waiting for you**, across every project. Press **Decide**:

- **Needs you** shows one find at a time: where it is, a close view, the whole tile, a slice through the ground, and what the agent and a second model think. Return (Enter on Windows) agrees; a letter picks another decision and asks for your reason. **Ask the agent about it** puts a question about the find in a new chat for you to send.
- **Agree in bulk** shows routine finds as a grid; untick any that look wrong.
- **Done** lists what you decided, with Undo.

Measured rises and shapes the bulk look pointed at that nothing else supports stay on the map instead of being put to you. You can raise any of them.

On the Map, the pin-and-circle button marks what you see yourself: click a spot and it becomes a find with the usual checks, or drag a box and the agent looks closely at the tiles under it.

## If something looks real

- **Do not post the location anywhere public, and do not dig or remove anything.** In most countries that needs a permit, and a published location invites looting.
- Mark it **Worth reporting** in Decide.
- In the project's Data tab, **A question for the records office** drafts a short letter asking whether it is already recorded, where the official record is closed. It holds the location, so it is kept under `private/`. **A report for the heritage authority** drafts a report to the body Dighouse names for that country. You read both and send them yourself.

## What stays on your computer

- Every project is a folder of Markdown records with its own history, in the `Dighouse` folder in your home folder (`~/Dighouse` on a Mac, `%USERPROFILE%\Dighouse` on Windows). Locations live only under its `private/` folder, which never leaves your computer or goes into its history.
- **Agent file access.** Dighouse confines the AI agent's reads and writes to the open project folder (via Codex permission profiles and Claude Code `--restricted` mode). Dighouse never needs access to your Desktop, Documents, Music, Pictures or iCloud Drive: if macOS ever asks for one of those folders, click **Don't Allow** (unless you just picked a local lidar or CSV file stored there).
- The models see pictures of the ground and the project's records, sent directly to the official provider you chose (OpenAI or Anthropic, or a local vision server you set).
- Downloads are kept in `~/.cache/dighouse` on a Mac and `%LOCALAPPDATA%\Dighouse\cache` on Windows, so a second look at the same ground is quick. Laser points no project uses are kept up to 10 GB, oldest dropped first; a project's own points are never dropped.
- **Publish to GitHub** checks that no location would leave your computer before it makes a private repository.
- **New versions.** Once a day Dighouse asks GitHub for its latest release and shows an **Update now** button when a newer build is out. Updates download only when you press **Update now**, and on a Mac Dighouse checks the Apple code signature before installing. Turn daily checks off in Settings, About.
- **Space.** Settings, Data and keys, shows what takes the space, part by part and project by project, and clears the downloads that can be fetched again.

## When something goes wrong

- **Sleep.** While a search or second opinions run, Dighouse keeps the computer from going to sleep on its own; the screen can still turn off. On a Mac, closing the lid on battery still puts it to sleep. Dighouse sends a notification when a search reports back, a session ends or second opinions are in, if you let it.
- **A search is slow.** Looking at tiles in bulk needs a direct official API key (OpenAI or Anthropic, in Settings, Account and models) or a local OpenAI-compatible vision server (`DIGHOUSE_LOCAL_URL`). Without one the agent looks at every tile itself, which takes a few times longer.
- **Second opinions from the same maker.** By default on a ChatGPT plan, the second opinion is GPT-6 Luna in Codex, and the record says it comes from the same maker as the agent. Add an Anthropic API key in Settings, Account and models, Claude to use Claude Sonnet 5.5 over Anthropic's official API, which finds more of the known features.
- **Second opinions wait.** They pause while less than 20% of your account's usage is left and carry on when it resets; a search closes, saving its record, below 10%.
- **Denmark's ground needs a token.** Get a free one from Dataforsyningen and paste it in Settings, Data and keys.
- **A data service does not answer.** National services go down for a while now and then. The search says which, carries on with the rest, and the check can be run again later.
- **Something else.** [SETUP.md](SETUP.md) covers where projects and chats are kept and more fixes.
- **Report a problem.** Settings, About, **Report…** opens a new issue on GitHub with the versions filled in and locations taken out. Read it, say what happened, and send it.
- **Still stuck.** Ask in **science-help** on [Discord](https://discord.gg/xwHfUD2bxW): when you join, pick **Citizen Science**. Leave out anything that shows where a find is.
