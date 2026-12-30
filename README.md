<p align="center">
  <h1 align="center">Funplay MCP for Unity</h1>
  <p align="center">
    <strong>The Most Advanced MCP Server for Unity Editor</strong>
  </p>
  <p align="center">
    <a href="#"><img src="https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity" alt="Unity 2022.3+"></a>
    <a href="#"><img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="License: MIT"></a>
    <a href="#"><img src="https://img.shields.io/badge/MCP-Compatible-green" alt="MCP Compatible"></a>
    <a href="#"><img src="https://img.shields.io/badge/Platform-Editor%20Only-orange" alt="Editor Only"></a>
  </p>
  <p align="center">
    <a href="./README_CN.md">中文</a> | English
  </p>
  <p align="center">
    <img src="./Documentation~/Text%2BLogo.png" alt="The Most Advanced MCP Server for Unity" width="100%">
  </p>
</p>

> 💖 If you find this project useful, please consider giving it a Star. It helps more Unity developers discover it and supports ongoing development.

---

Funplay MCP for Unity is an MIT-licensed Unity Editor MCP server that lets AI assistants like Claude Code, Cursor, Kimi Code, LM Studio, Windsurf, Codex, and VS Code Copilot operate directly inside your running Unity project.

Describe your game in one sentence — your AI assistant builds it in Unity through Funplay MCP for Unity's built-in tools for scene creation, script generation, runtime validation, input simulation, performance analysis, and editor automation.

> *"Build a snake game with a 10x10 grid, food spawning, score UI, and game-over screen"*
>
> Your AI assistant handles it through Funplay MCP for Unity: creates the scene, generates all scripts, sets up the UI, and configures the game logic — all from a single prompt.

<p align="center">
  <img src="./Documentation~/demo.gif" alt="Funplay MCP for Unity — 16s demo" width="100%">
</p>
<p align="center"><em>16-second demo — AI generates a 3D model and integrates it into the scene end-to-end. <a href="https://github.com/FunplayAI/funplay-unity-mcp/raw/main/Documentation~/demo.mp4">Watch HD MP4</a>.</em></p>

## Quick Start

If you just want to get connected fast, do these three things:

- Install the Unity package from the Git URL
- Start `Funplay > MCP Server`
- Use the built-in one-click client configuration

### 1. Install via UPM (Git URL)

In Unity, go to **Window → Package Manager → + → Add package from git URL**:

```
https://github.com/FunplayAI/funplay-unity-mcp.git
```

> 💡 Before you clone or install, a quick ⭐ on GitHub would be greatly appreciated.

### Optional: Install via OpenUPM

If you want Unity Package Manager to show registry-backed package version history and allow version selection, install from OpenUPM instead of Git.

Using the OpenUPM CLI:

```bash
openupm add com.gamebooom.unity.mcp
```

Or add the scoped registry manually in `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "com.gamebooom"
      ]
    }
  ],
  "dependencies": {
    "com.gamebooom.unity.mcp": "0.8.3"
  }
}
```

If you installed from a Git URL before, remove the Git dependency first, then install from OpenUPM. Git-installed packages only show the resolved Git version in Unity and do not get the registry-backed Version History list.

### 2. Start the MCP Server

**Menu: Funplay → MCP Server** to start the server.

A new project gets its own port, derived from the project path, so two editors opened on different projects never fight over one port. The MCP Server window shows the exact URL (`http://127.0.0.1:<port>/mcp/project/<project-id>/`); the one-click configuration writes that URL for you. Type a port in **Server Port** to pin a fixed one (CI, a firewall rule) and **Use Per-Project Port** to derive one instead.

Upgrading preserves the existing pinned port, but v0.7.1 binds generated URLs to the project. Old root URLs remain readable; writes require a verified `expected_context`. Re-run **Reconfigure MCP + Skills** in the existing blue Skills notice card and reconnect your client, or explicitly pass the guard from an independently verified intended Editor. Click **Use Per-Project Port** when you want that project to run beside another editor. See [Running Several Unity Projects at Once](Documentation~/multi-project-setup.md) for the full setup guide.

If the window reports a fallback port, do not use a client entry that still targets the occupied stable port; it could reach the process that owns that port. One-click configuration stays blocked until you click **Use Per-Project Port** or **Pin Current Port** and the server finishes restarting.

Direct in-process HTTP is the default transport. If you need stronger connection continuity across Unity script recompiles or Play Mode domain reloads, enable **Experimental Broker Mode** in the MCP Server window. It runs a tiny local broker with Unity's bundled Mono, keeps the same `127.0.0.1` port for MCP clients, and requires no client config change.

Choose **Core** (default), **Lite** or **Full** inline in **MCP Server → Tool Exposure** (Space opens, Escape cancels), then reconnect the client. **Funplay → Tool Exposure** edits the shared Core/Lite list and a separate Full list. Both windows estimate the cost of the visible definitions (serialized UTF-8 bytes ÷ 4, rounded up). This excludes responses and is not a billing estimate.

Lite normally advertises just `get_editor_state`, `search_tools` and `call_tool`. If you disable the state reader in Core it disappears here too. The two adapters are not extra built-in actions. Lite never enables a hidden tool or silently switches profiles.

1. Call `search_tools` with `{"query":"场景截图"}` or an exact name such as `get_task`. It returns the enabled targets' schemas and read-only hints. The default is 3 results; use `limit` from 1 to 5.
2. Check the target and inputs before approving: **do not auto-approve `call_tool`**. It can edit the project or run code. For example, call it with `{"name":"get_scene_info","arguments":{}}`. For clients without nested objects use `argumentsJson` (a JSON object string) instead of `arguments`.
3. Verify project identity first. Pass `expected_context` on the wrapper, not inside target inputs. The target's normal task IDs, request keys, images and recovery rules still apply. Use Core if your client requires individual tool approval controls.

Tool counts depend on the project. With the Input System enabled, the standard Core/Full lists have 40/185 tools. Legacy-only projects omit the two keyboard tools.

**Funplay → MCP Settings → Execution Keys** shows the rolling window (4,096 recent keys, or 16,384 for previously expanded projects). A full window accepts new tasks automatically. For new operations use `get_editor_state`'s `data.request_key_prefix` plus a unique suffix. Recover with the **original** key. Plain keys still work and require a persistent historical index. See [rolling keys and upgrades](Documentation~/execution-trust.md#rolling-execution-keys).

### 3. Configure Your AI Client

Use the built-in **One-Click MCP Configuration** in the `Funplay > MCP Server` window first.

Select your target client, click **Configure**, and the package writes the recommended MCP config entry for you.

For supported clients, **Configure + Skills** also installs both built-in project skills. Pi and Antigravity share the workspace's `.agents/skills`; disabling one leaves the other's managed copies intact.

Select the exact edition. VS Code, VS Code Insiders and native GitHub Copilot use separate configurations; refreshing Copilot preserves existing tool restrictions. Qoder IDE, Qoder CLI / App, Qoder CN IDE and Qoder CN CLI write only the selected configuration and share project `.qoder/skills`. CodeBuddy IDE 4.x and WorkBuddy Code IDE 5+ share `.codebuddy/skills`. TRAE IDE uses project `.trae/mcp.json`; TRAE CLI 2 uses `.trae/traecli.toml` at the Git root (project root if none). Claude Code honors `CLAUDE_CONFIG_DIR`.

VS Code and OpenCode JSONC updates retain comments, trailing commas and unrelated source text. Strict JSON clients reject comments/trailing commas; both formats reject duplicate keys, malformed roots and non-object server containers. Remote-entry updates preserve custom options; disabled, command-based or manually repointed entries require review. JSON writes use a temporary file and best-effort unchanged-content checks before atomic replacement, not a cross-process transaction. Read-only and symlinked config files are left for manual review. Viewing the panel does not change real client configuration.

If you want project-specific AI guidance for the current Unity project, open **Funplay → Project Skills** to choose supported platforms and install the built-in `unity-mcp-workflow` and `unity-ui-composition` skills. The UI skill covers responsive portrait and landscape uGUI work. Additional client Skills locations are `.github/skills` (VS Code / Copilot), `.trae/skills`, `.kiro/skills` and `.kimi-code/skills`.

Version 0.7.0 keeps these two built-in skills and adds four task-specific references, informed by the [official Unity plugin 0.1.8-beta](https://github.com/Unity-Technologies/unity-agent-plugin/tree/cf6b2da24e424b0a60d560a57f39f676cb6f79f3): UI framework selection, safe Sprite importer edits, TMP/localization verification, and package readiness. Agents read only the references relevant to their task; no default tools or extra skills are added. MCP-first operation, project conventions, prefab preservation and design fidelity remain authoritative. Update existing installations through **Project Skills**; missing or outdated references also trigger the skills-update notice. User-owned reference files are protected from overwrite.

Version 0.7.1 adds execution-trust guidance to both built-ins, including project identity, actual frame progress, strict input routes, owned verification cleanup and conditional handling of blocking native Unity dialogs. The shared blue setup card reports MCP and Skills issues with one **Reconfigure MCP + Skills** action; resolving one issue preserves the other. See [execution trust and migration](Documentation~/execution-trust.md).

Built-in UI Skill v1.1.1 includes an on-demand design-image-to-prefab reference: map independent assets/controls/states, author reusable saved pages and compare actual Unity captures at a common scale region by region. Existing prefab structure, project baselines, TMP conventions and safe-area policy remain authoritative; image generation is optional, and unresolved design details require clarification. No MCP tool is added.

For overlapping UI, check `raycast_at_point` and pass the intended receiver's `object_id` to `simulate_mouse_click` as `target_id`. Stop on `UI_COORDINATE_MISMATCH`; never guess a new scale. Scoped recording extractions can finish cleanup beyond the eight most recent receipts. See [input checks and legacy frame recovery](Documentation~/execution-trust.md).

If you prefer to edit config files manually, use the examples below as fallback references. Replace `<project>` with this project's entry name, `<port>` with its port and `<project-id>` with the ID in its full bound URL -- copy these from the MCP Server window, not from a different Editor:

<details>
<summary>Claude Code / Claude Desktop</summary>

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "type": "http",
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Cursor</summary>

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>LM Studio</summary>

LM Studio's `mcp.json` location can vary by version and platform. Prefer **Program > Install > Edit mcp.json** in LM Studio. Funplay's one-click Configure button opens LM Studio's `lmstudio://add_mcp` link and only updates an existing config file if one is already present, instead of creating a guessed path.

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>VS Code</summary>

One-click setup uses the canonical user-profile `Code/User/mcp.json` path on each OS, honoring `VSCODE_PORTABLE`, `VSCODE_APPDATA` and Linux `XDG_CONFIG_HOME`. macOS does not fall back to a guessed `~/.vscode/mcp.json` when the profile directory is absent. Project Skills use the Unity project's `.github/skills`.

```json
{
  "servers": {
    "funplay-<project>": {
      "type": "http",
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Trae</summary>

One-click setup writes the Unity project's `.trae/mcp.json`, not a guessed global file. Enable **Project MCP** in Trae and reload its MCP servers. Configure + Skills also writes `.trae/skills`. Existing global entries are not migrated or removed automatically; review them separately to avoid duplicate connections.

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Kiro</summary>

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "type": "http",
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Kimi / Kimi Code</summary>

Current Kimi Code releases load project-level MCP servers from `.kimi-code/mcp.json` ([official MCP documentation](https://moonshotai.github.io/kimi-code/en/customization/mcp.html)). Funplay's one-click Configure target writes there so the current Unity server is only visible to Kimi sessions started in this project. If the machine only has the legacy Kimi CLI data directory, it writes the compatible user-level `~/.kimi/mcp.json` instead. Start a new Kimi session from the Unity project root after configuring; on first use, review the loopback URL and trust the workspace. The generated project file contains this machine's local port, so normally keep it uncommitted unless the team deliberately shares one pinned port.

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Codex</summary>

One-click setup honors `CODEX_HOME`; otherwise it uses `~/.codex/config.toml`. This does not migrate existing project Skills locations or introduce a full TOML parser.

```toml
[mcp_servers.funplay-<project>]
url = "http://127.0.0.1:<port>/mcp/project/<project-id>/"
```

</details>

<details>
<summary>OpenCode</summary>

Written to the repository's own `.opencode/opencode.json` (not the global config), so only OpenCode sessions started inside this repo see this editor's tools.

```json
{
  "mcp": {
    "funplay-<project>": {
      "type": "remote",
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/",
      "enabled": true
    }
  }
}
```

</details>

<details>
<summary>DeepSeek Harness</summary>

Written as a delimited managed block into every DeepSeek Harness profile's `~/.dsh/profiles/<profile>/cordis.patch.yml`, because DSH composes its plugins per launch through `--profile` and exposes no single active profile to target from outside. Anything outside the block is preserved on reconfigure, and deleting the block by hand uninstalls the entry.

```yaml
# >>> funplay-mcp:funplay-<project> begin (managed by Funplay MCP -- reconfigure from Unity > Funplay > MCP Server)
# Funplay Unity MCP endpoint served by this editor; tools appear as mcp__funplay-<project>__<tool>.
- insert:
    - id: mcp-funplay-<project>
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: funplay-<project>
        transport: streamable-http
        url: http://127.0.0.1:<port>/mcp/project/<project-id>/
# <<< funplay-mcp:funplay-<project> end
```

</details>

<details>
<summary>Antigravity</summary>

Written to the workspace-local `.agents/mcp_config.json` with `mcpServers` entries using `serverUrl` for Funplay's Streamable HTTP endpoint. This keeps the server out of unrelated workspaces. Use a current Antigravity version supporting [workspace MCP configuration](https://antigravity.google/docs/mcp/), then reload its MCP servers.

The workspace root is the nearest ancestor containing `.git` (including a worktree's `.git` file), or the Unity project directory when it is outside Git. Open that directory as the Antigravity workspace. **Configure + Skills** places `.agents/mcp_config.json`, `.agents/skills/`, and the managed `AGENTS.md` block at this same root, including when the Unity project is nested inside a repository. Other clients retain their existing instruction locations and share the block when paths coincide.

Existing Funplay entries in `~/.gemini/config/mcp_config.json` or the older `~/.gemini/antigravity/mcp_config.json` are reported in the panel and left unchanged. Review them after configuring each workspace; the one-click action does not fall back to global configuration. Multiple Unity projects in the same repository share a workspace: their MCP entries remain separately named, while Project Skills refuses to replace another project's managed workspace guidance.

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "serverUrl": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

<details>
<summary>Windsurf</summary>

Use the same JSON structure as Cursor unless your local Windsurf version requires a different MCP config format.

</details>

<details>
<summary>Pi</summary>

Requires Pi 1.0+ with built-in MCP support. One-click setup writes Streamable HTTP to `.pi/mcp.json` at the nearest Git/worktree root, or the Unity project outside Git. Start Pi from that displayed workspace, grant project trust, then `/reload` and inspect `/mcp`. Configure + Skills uses the same root's `.agents/skills` and managed `AGENTS.md` block, shared with Antigravity. Unrelated user-level Pi entries remain unchanged. Names differing only by hyphens/underscores share one Pi namespace: setup reuses a single existing spelling and refuses ambiguous duplicates. See [Pi MCP](https://docs.pi.dev/latest/mcp) and [Skills](https://docs.pi.dev/latest/skills).

```json
{
  "mcpServers": {
    "funplay-<project>": {
      "url": "http://127.0.0.1:<port>/mcp/project/<project-id>/"
    }
  }
}
```

</details>

### 4. Verify the Connection

Open your AI client and try a few safe requests first:

- "Call `get_scene_info` and tell me what scene is open."
- "Read `unity://project/context` and summarize the current editor state."
- "Use `execute_code` to return the active scene name."

If those work, the MCP server, resources, and primary execution tool are connected correctly.

### 5. Start Building

Open your AI client and try: *"Create a 3D platformer level with 5 floating platforms"*

## Before You Start

- This package is **Editor-only**. It does not add runtime components to your built game.
- The MCP server port is derived per project (range 20000-29999) for new projects, or pinned — projects upgraded from an earlier version keep their existing port as a pin, and any port you type is a pin. The MCP Server window shows where the port came from and the active URL. A project's client-config entry is named after the project directory (for example `funplay-love-town`), so configuring several projects no longer overwrites one shared `funplay` entry. Two projects that share a directory name would resolve to the same entry name; the second one configured appends a project hash automatically, so nothing is overwritten and no setting has to be turned on.
- Local MCP server settings are stored in `UserSettings/FunplayMcpSettings.json`.
- The package defaults to `core`: 40 focused tools for structured inspection/editing, UI audits and authoring, recoverable Editor preparation, shared task status, visual evidence, input and logs. Short MCP tasks can complete in one response; `get_task` supports bounded waits and state-change revisions. `execute_code` remains a project-specific fallback. `full` retains all 185 tools, including legacy status/compile/Play APIs, verification management, reference transactions and specialized diagnostics. Custom exposure lists are preserved; `get_tool_capabilities` distinguishes implementation, exposure and relevant runtime backend availability.
- Generated client URLs are project-scoped. Independently verify the initialize response's project identity before writes. Old root URLs remain readable but mutations require verified `expected_context`; mismatch performs no tool execution. See [execution trust and migration](Documentation~/execution-trust.md).
- `execute_code` safety checks and the stricter filesystem guard are enabled by default from **Funplay > MCP Settings**. The guard blocks obvious destructive snippets, broad `System.IO` writes, raw file streams, and absolute/user/system/traversal paths, but it is not a complete sandbox. Clients may still override the default per call with the optional `safety_checks` argument.
- Plugin debug logging is off by default and can also be enabled from **Funplay > MCP Settings**. Warnings and errors are always written to the Unity Console.
- All exposed MCP tools run directly. There is no extra approval toggle.
- **Menu: `Funplay > Check for Updates`** can refresh Git installs in place or download and import the latest `unitypackage` automatically.

## Why This Project

- **Structured Tools First** — Use specialized tools for common inspection/editing; retain in-memory `execute_code` for guarded project-specific gaps. See [`execute_code`: In-Memory C# Execution](#execute_code-in-memory-c-execution).
- **Default Safety Checks** — `execute_code` now has persistent default-on safety toggles, including a stricter filesystem guard for clients that do not expose per-call arguments clearly
- **Play Mode Automation** — Enter play mode, simulate keyboard/mouse input, capture screenshots, inspect logs, and validate behavior from the same MCP session
- **Project Context Built In** — Exposes live resources for project state, active scene, selection, compilation, console output, and MCP interaction history
- **Focused by Default, Full When Needed** — `core` exposes 40 focused tools; `full` exposes all 185 built-in tools
- **Single Unity Package** — No extra approval UI, no external daemon to click through, and no Python requirement for the Unity-side plugin itself
- **Extensible** — Add custom tools with attribute-based discovery, or connect Unity to external MCP services when needed

## Highlights

- **185 Built-in Tools** — Scene editing, assets, scripts, Play Mode control, visual evidence, structured inspection, guarded reference edits and bounded verification across 43 modules
- **Structured Returns + `instanceId` Chaining** — Tools return `{success, message, data}` JSON with stable `instanceId` fields so agents can chain `by_id` calls reliably instead of re-resolving by name
- **`IFunplayCommand` for `execute_code`** — New snippet template with auto-Undo (`ctx.RegisterObjectCreation/Modification/DestroyObject`), structured logs (`ctx.Log/LogWarning/LogError`), and a tracked changelog returned to the agent
- **Resources & Prompts** — Live project context, scene/selection/error resources, resource templates, and reusable workflow prompts
- **Input Simulation + Screenshots** — Drive play mode with keyboard/mouse simulation and verify results with game/scene captures. v0.7.2 adds real-frame continuous mouse/single-touch dragging, bounded waiting and owned cleanup; see [timing and backend limits](Documentation~/execution-trust.md#continuous-dragging-and-single-touch-gestures).
- **Built-in Updating** — Check for updates from the Unity menu and either re-pull the Git package or auto-import the latest `unitypackage`
- **One-Click Client Configuration** — Generate MCP config entries for Claude Code, Cursor, Kimi, LM Studio, VS Code / Insiders, GitHub Copilot, Qoder, CodeBuddy, WorkBuddy, Kiro, TRAE IDE / CLI, Codex, OpenCode, DeepSeek Harness, Antigravity and Pi directly from the Unity window
- **Tool Exposure Control** — Edit the exact tools exposed by `core` and `full`
- **Project Skills Manager** — Configure project-level skills for supported AI clients, with built-in `unity-mcp-workflow` and `unity-ui-composition` guidance
- **MCP Settings** — Adjust `execute_code` safety defaults and enable verbose plugin debug logging when troubleshooting MCP connections or tool execution
- **Vendor Agnostic** — Works with any AI client that supports MCP: Claude Code, Cursor, Kimi Code, LM Studio, Windsurf, Codex, VS Code Copilot, etc.

## `execute_code`: In-Memory C# Execution

`execute_code` is the heart of Funplay MCP for Unity. It lets an AI write a C# snippet, compile it through a Roslyn-first in-memory flow, and run it on the editor thread — the agent gets the full Unity Editor and runtime API surface without writing any project files to disk.

- **Zero project footprint compilation** — Snippets are compiled with Unity's bundled Roslyn csc first while preserving the in-memory compilation/execution flow. No `.cs` files are written under `Assets/`, no domain reload is triggered, no project state is touched beyond what the snippet itself does.
- **Editor-ready before it runs** — Each call refreshes the AssetDatabase and waits for any pending compilation to settle before compiling the snippet, so external file edits are picked up automatically without a separate `request_recompile`.
- **Auto-Undo + structured logs (recommended template)** — Implement `IFunplayCommand` and use the injected `ExecutionContext` so every created / modified / destroyed object participates in editor Undo, and the changelog is returned to the agent.

```csharp
using UnityEngine;
using UnityEditor;
using Funplay.Editor.Tools.Helpers;
using Funplay.Editor.Tools.Scripting;

public class CommandScript : IFunplayCommand
{
    public void Execute(ExecutionContext ctx)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ctx.RegisterObjectCreation(go);          // auto-Undo + tracked
        ctx.Log("Created {0}", go.name);
        ctx.ReturnValue = GameObjectSerializer.Describe(go, includeComponents: false);
    }
}
```

The response carries `{ logs, created, modified, destroyed, returnValue }`, so the agent can verify exactly what changed without re-querying the scene.

The legacy template (`public static string Run()`) is still supported — useful for one-off inspection snippets where structured tracking is overkill.

**When to reach for `execute_code` vs a specialized tool** — `execute_code` shines for multi-step orchestration, novel reads, and situations where chaining 5–10 narrow tool calls would be noisier than one snippet. For single-field component edits, simple selection changes, or anything covered by an existing tool, prefer the dedicated tool — it is cheaper for the LLM to call and easier to verify.

## Comparison With Coplay

The table below compares this repository with the publicly documented behavior of Coplay's open-source `unity-mcp` repository on GitHub.

| Area | Funplay MCP for Unity | Coplay `unity-mcp` |
|------|--------------------------|--------------------|
| Unity-side architecture | Embedded Unity Editor package with built-in HTTP MCP server | Unity bridge plus local Python MCP server |
| Extra local prerequisites | Unity package only for core workflows | Unity + Python 3.10+ + `uv` according to the public quick start |
| Primary workflow style | `execute_code` first, then focused helper tools | Broad `manage_*` tool families exposed through the bridge |
| Default tool exposure | Compact `core` profile with optional `full` expansion | Public docs emphasize a broad always-available tool surface |
| Built-in context model | Project resources, resource templates, workflow prompts, interaction history | Public README emphasizes tool families and bridge/server workflow |
| Play mode validation | Built-in play mode control, screenshots, logs, and input simulation in the package | Public README emphasizes broad Unity management and automation tools |
| Positioning | Lightweight, direct, MIT-licensed Unity MCP server for AI-driven editor control | Full-featured Unity bridge maintained by Coplay with Python-backed server setup |

Source for Coplay column: [CoplayDev/unity-mcp](https://github.com/CoplayDev/unity-mcp)

## Comparison With Unity AI Assistant

The table below compares this repository with Unity Technologies' official `com.unity.ai.assistant` package (v2.7.0-pre.2 as of 2026-05).

| Area | Funplay MCP for Unity | Unity AI Assistant |
|------|--------------------------|--------------------|
| Minimum Unity version | 2022.3 | 6000.3 (Unity 6 only) |
| License | MIT, open source | Unity Terms of Service, proprietary |
| Deployment | Local HTTP MCP server in Editor, no cloud | Editor + native Relay subprocess + Unity Cloud backend |
| Billing | Free, user brings their own AI client | Credits-based (Unity Dashboard) |
| Tool exposure | 185 tools across 43 modules, `lite` (3) / `core` (40) / `full` profiles | ~15 MCP tools (mostly `Manage*` families) |
| Generic escape hatch | `execute_code` — Roslyn-first in-memory compile, `IFunplayCommand` + Undo, no sandbox (client-side approval) | `RunCommand` — namespace blacklist sandbox |
| Play mode validation | Full loop: enter / simulate input / capture / read logs / exit | Enter/Exit only; no input simulation |
| Asset generators | Not built-in (compose external APIs via `execute_code`) | Native Image / Mesh / PBR / Sound / Animation generators |
| Primary client model | BYO any MCP client (Claude Code / Cursor / Kimi / LM Studio / Codex / VS Code) | Built-in chat window + ACP for Claude/Gemini via Gateway |
| Offline-capable | Yes for tool calls (inference depends on chosen client) | No (inference requires Unity Cloud) |

For a long-form comparison of the two approaches see [Funplay Unity MCP vs Unity AI Assistant detailed comparison](https://blog.csdn.net/m0_62670368/article/details/161039766) (Chinese).

## MCP Capabilities

The current open-source package exposes four high-value capability layers:

- **Tools** — 185 total tools in `full`, 40 focused tools in `core`
- **Primary execution** — `execute_code` for rich editor/runtime orchestration
- **Prompts** — parameterized workflow prompts: `edit_prefab_safely`, `verify_compilation`, `enter_play_and_recover`, `wire_serialized_references`, `create_playable_prototype`. Projects can add their own through `mcp-prompts/*.md` files in the project root.
- **Resources** — project context, scene summaries, selection state, compile errors, console errors, MCP interaction history, plus resource templates for scene objects, components, and asset paths

### Project Prompts

Project prompt files use a small, dependency-free front-matter format followed by the workflow body:

```markdown
---
name: validate_activity
description: Open and validate a project activity.
arguments: activity_key(required), theme_id
---
Open activity {activity_key} with theme {theme_id}, then validate its runtime state.
```

Names and argument names must match `[a-z][a-z0-9_-]{0,63}`. Required, unknown, and non-string arguments are rejected by `prompts/get`; omitted optional placeholders become empty strings. Definitions are cached when the MCP server starts, so restart the server or trigger a Unity domain reload after changing a prompt file.

## Built-in Tools

Version 0.8.3 includes **185 tool functions** across 43 modules, with 40 high-frequency tools exposed by default. See [execution trust and verification](Documentation~/execution-trust.md) for journal compatibility/recovery, recoverable execution tasks, bounded JSON snapshots, identity migration, strict input, owned cleanup, reference preservation and evidence reuse.

Project-specific `execute_code` calls now journal a task before running. Use a unique `request_key` and recover lost responses through `get_task(kind=execution)`; serialization failures and transport timeouts do not mean a write was rolled back. Large JSON results use hashed item/text pages instead of truncation or re-execution. Update the built-in Project Skills after upgrading.

Version 0.7.6 fixes execution journals affected by project-wide Json.NET settings (issue #63). Existing valid wrapped lists are read safely, with an exact backup before the first canonical save; task history and idempotency keys are preserved. Inspect storage diagnostics and use authorized Full-only `execute_code(action=recover_journal)` after resolving an I/O problem. Never delete the journal or replay a write to unblock it.

Version 0.7.8 handles transient Windows replacement error 1175 ([#64](https://github.com/FunplayAI/funplay-unity-mcp/issues/64)) with bounded file-only retries in the `execute_code` and `prepare_editor` journals. It verifies the original and staged bytes, never replays a command or Editor action, and stops on unconfirmed storage state.

Version 0.7.9 lets authorized Full operators recover a valid rewritten execution journal ([#65](https://github.com/FunplayAI/funplay-unity-mcp/issues/65)) without reloading the Editor. Compatible receipts and keys are reconciled without replay; missing files, conflicting evidence and storage limits remain blockers.

Version 0.7.10 restricts `prepare_editor` journal ownership to the main Editor process ([#66](https://github.com/FunplayAI/funplay-unity-mcp/issues/66)). Poll the original ID or key across a domain reload; the verified receipt indicates whether its latest transition was persisted. A real Editor restart interrupts unfinished tasks without replay.

Version 0.8.0 applies the import-worker exclusion to the separate `execute_code` journal as well. This prevents a worker from treating the main Editor's running command as abandoned. Confirmed journal writes now carry the Editor's PID, OS start time when available, session and domain epoch. Existing journals and protected keys remain readable. `FILE_CHANGED` still prevents overwriting a changed journal; upgrading cannot reconstruct missing results or replay interrupted commands.

| Category | Tools |
|----------|-------|
| **GameObject** | `create_primitive`, `create_game_object`, `delete_game_object`, `find_game_objects`, `get_game_object_info`, `set_transform`, `duplicate_game_object`, `rename_game_object`, `set_parent`, `add_component`, `set_tag_and_layer`, `set_active` |
| **Hierarchy** | `get_hierarchy` |
| **Components** | `get_component_properties`, `list_components`, `set_component_property`, `set_component_properties` |
| **Component Batch** | `copy_component`, `paste_component_values`, `add_component_to_many` |
| **Scripts** | `create_script`, `edit_script`, `patch_script` |
| **Assets** | `create_material`, `assign_material`, `find_assets`, `delete_asset`, `rename_asset`, `copy_asset` |
| **Asset Import** | `get_asset_import_settings`, `set_asset_import_settings` |
| **References** | `find_references`, `find_broken_references`, `patch_serialized_reference` |
| **Mesh** | `get_mesh_info` |
| **Materials** | `get_material_properties`, `set_material_property` |
| **Files** | `read_file`, `write_file`, `search_files`, `list_directory`, `exists` |
| **Scene** | `get_scene_info`, `list_scenes`, `load_scene_additive`, `unload_scene`, `list_dirty_scenes`, `save_all_scenes`, `save_scene`, `open_scene`, `create_new_scene`, `enter_play_mode`, `exit_play_mode`, `set_time_scale`, `get_time_scale` |
| **Physics** | `physics_raycast`, `physics_overlap`, `physics2d_overlap_point` |
| **Particles** | `particle_control` |
| **Lighting** | `get_lighting_settings`, `set_lighting_settings`, `bake_lightmaps` |
| **Timeline** | `director_evaluate` |
| **Prefabs** | `create_prefab`, `instantiate_prefab`, `unpack_prefab`, `open_prefab_stage`, `save_prefab_stage`, `close_prefab_stage`, `set_prefab_property`, `set_prefab_properties` |
| **ScriptableObject** | `create_scriptable_object`, `get_scriptable_object`, `set_scriptable_object_properties` |
| **UI** | `create_canvas`, `create_button`, `create_text`, `create_image`, `raycast_at_point`, `get_ui_defaults`, `configure_ui_defaults`, `create_project_ui` |
| **UI Audit** | `audit_ui`, `get_ui_audit`, `cancel_ui_audit` |
| **UI Preview** | `start_ui_preview_session`, `get_ui_preview_session`, `end_ui_preview_session` |
| **Inspection** | `find_project_types`, `inspect_ui_sprites`, `get_tool_capabilities`, `inspect_render_bindings` |
| **Verification** | `verification_scope`, `save_verification_evidence`, `read_verification_evidence` (Full; status through `get_task`) |
| **Visual Inspection** | `get_visual_coordinates`, `get_object_screen_bounds` |
| **Animation** | `create_animation_clip`, `create_animator_controller`, `assign_animator`, `get_animator_state`, `set_animator_parameter`, `play_animator_state` |
| **Camera** | `get_camera_properties`, `set_camera_projection`, `set_camera_settings`, `set_camera_culling_mask` |
| **Screenshot** | `capture_game_view`, `capture_simulator_view`, `capture_scene_view`, `capture_multiview`, `capture_editor_window` |
| **Video** | `record_game_view`, `mark_recording`, `extract_recording_frames`, `get_recording_frame` |
| **Script Execution** | `execute_code`, `get_execute_code_history`, `replay_execute_code`, `clear_execute_code_history` |
| **Input Simulation** | `simulate_key_press`, `simulate_key_combo`, `simulate_mouse_click`, `simulate_mouse_drag`, `simulate_ui_scroll` |
| **Performance** | `get_performance_snapshot`, `analyze_scene_complexity` |
| **Profiler** | `profiler_start`, `profiler_stop`, `profiler_status`, `get_frame_timing`, `get_counters`, `get_object_memory`, `get_top_memory_objects`, `memory_take_snapshot`, `memory_list_snapshots`, `memory_compare_snapshots`, `frame_debugger_enable`, `frame_debugger_disable`, `frame_debugger_get_events` |
| **Memory Snapshot** | `memory_take_full_snapshot`, `memory_list_full_snapshots`, `memory_open_snapshot_in_profiler`, `memory_query_top_objects`, `memory_query_references` |
| **Packages** | `install_package`, `remove_package`, `list_packages` |
| **Compilation** | `wait_for_compilation`, `request_recompile`, `get_compilation_errors`, `get_reload_recovery_status` |
| **Editor Operations** | `prepare_editor`, `get_editor_operation`, `list_editor_operations`, `cancel_editor_operation` |
| **Tasks** | `get_task` (shared read-only status and bounded waits) |
| **Testing** | `run_tests`, `get_test_job`, `cancel_test_run` |
| **Editor State** | `get_editor_state`, `get_selection`, `set_selection`, `get_prefab_stage`, `get_active_tool`, `set_active_tool`, `get_windows`, `get_tags`, `add_tag`, `remove_tag`, `get_layers`, `add_layer`, `get_build_settings` |
| **Project Settings** | `get_project_settings` |
| **Undo** | `undo`, `redo`, `get_undo_state` |
| **Menu Items** | `execute_menu_item`, `validate_menu_item` |
| **Visual Feedback** | `select_object`, `focus_on_object`, `ping_asset`, `log_message`, `show_dialog`, `get_console_logs` |

> 📊 See [PROFILER_TOOLS.md](PROFILER_TOOLS.md) for the full Profiler tool reference, implementation notes, known limitations, and test report.

See [Reliable UI workflows](Documentation~/ui-workflows.md) for end-to-end preparation, read-only audits, structured queries, project TMP/prefab/input defaults, capture-coordinate mapping, recording markers/keyframes, and recoverable preview sessions. Both built-in Project Skills include these workflows; use **Project Skills** to update existing installations. These tools and skill updates are included starting with v0.6.9.

### Recording Game View video

Use `record_game_view` (included in `core`) to review UI animations, transitions, and multi-step interactions in a short **silent MP4**. It uses Unity's built-in [MediaEncoder](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Media.MediaEncoder.html); no Recorder package or external encoder is required.

1. Enter Play Mode, wait for reload recovery, and open the Game tab so it renders.
2. Call `record_game_view` with `{"action":"start","duration_seconds":10,"fps":15,"max_dimension":1280}`. Keep its `recording_id`.
3. Perform the interactions while recording. Start returns immediately, and the duration limit stops recording automatically.
4. Poll with `{"action":"status","recording_id":"<id>"}`. To end early, use `action:"stop"`, then poll until finalization finishes.
5. When `ready:true`, read the returned `path` as a local video file. Video bytes are not embedded in the MCP response; remote clients need separate access to the Unity machine's files.

Clips receive unique filenames under `<UnityProject>/Library/FunplayMcp/Recordings/` and are retained until you remove them. Start accepts 1–120 seconds, 1–60 target FPS, and a maximum dimension of 128–1920 pixels; it preserves the aspect ratio without upscaling and uses even encoding dimensions. State includes actual frame count, elapsed time, stop reason, file size, and errors. Pass the recording ID when polling/stopping to avoid accidentally controlling a newer clip.

Currently supports graphics-enabled **macOS and Windows Editors in Play Mode**, with no audio track. It captures the rendered Game View, including overlay UI, without re-rendering scene cameras. Keep the Game tab rendering and do not resize it during capture: hiding/closing the tab or changing its render resolution stops recording with an error instead of silently capturing stale or stretched frames. Exiting Play Mode finalizes the clip; a script/domain reload finalizes it early and preserves an `interrupted` receipt in the editor session. Only consume a file with `ready:true`. Slow frames keep their real timestamps, but recording adds overhead: this is visual evidence, not frame-accurate performance profiling.

## Adding Custom Tools

Create your own tools with simple attribute annotations:

```csharp
using System.ComponentModel;

[ToolProvider("MyTools")]
public static class MyCustomTools
{
    [Description("Spawns enemies at random positions in the scene")]
    public static string SpawnEnemies(
        [ToolParam("Number of enemies to spawn", Required = true)] int count,
        [ToolParam("Prefab path in Assets")] string prefabPath)
    {
        // Your implementation here
        return $"Spawned {count} enemies";
    }
}
```

Methods are automatically discovered, converted to snake_case (`spawn_enemies`), and exposed via MCP with JSON Schema definitions.

## Architecture

```
MCP Server (HTTP JSON-RPC 2.0)
    └─ MCPRequestHandler (protocol handling)
        └─ MCPExecutionBridge
            └─ FunctionInvokerController (reflection-based invocation)
                └─ Tool Functions (185 built-in tools across 43 modules)
```

```
External AI Client → HTTP Request → MCPRequestHandler → MCPExecutionBridge → FunctionInvokerController → tool method
```

## Requirements

- Unity 2022.3 or later
- .NET / Mono with `Newtonsoft.Json`

## Contributing

Contributions are welcome! Please read the [Contributing Guide](CONTRIBUTING.md) before submitting a PR.

## License

[MIT](LICENSE) — Free to use, modify, distribute, and integrate into commercial or open-source projects.
