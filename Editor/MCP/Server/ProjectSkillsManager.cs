// Copyright (C) Funplay. Licensed under MIT.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Funplay.Editor.DI;
using Funplay.Editor.Services;
using Funplay.Editor.Settings;
using Funplay.Editor.Tools;

namespace Funplay.Editor.MCP.Server
{
    internal static class ProjectSkillsManager
    {
        internal const string ManagedMarker = "<!-- Funplay Unity MCP managed project skills -->";

        // For shared root instructions files (CLAUDE.md / AGENTS.md) Funplay manages ONLY the
        // region between ManagedMarker (begin) and ManagedEndMarker (end); everything outside the
        // block is the user's and is never modified. ManagedMarker doubles as the begin marker so
        // IsManagedFile / version-status detection keep working unchanged.
        internal const string ManagedEndMarker = "<!-- /Funplay Unity MCP managed project skills -->";

        private const string ManifestDirectory = ".funplay/skills";
        private const string ManifestFileName = "manifest.json";
        private const string ProjectSkillVersionsMarkerPrefix = "<!-- Funplay Unity MCP project skill versions: ";
        private const string SkillVersionMarkerPrefix = "<!-- Funplay Unity MCP skill version: ";
        private const string CodexManagedNotice = "This section is managed by Funplay MCP for Unity. Everything between the begin and end markers is regenerated on each sync; edit outside this block.";
        private const string ClaudeManagedNotice = "This section is managed by Funplay MCP for Unity for Claude Code. Everything between the begin and end markers is regenerated on each sync; edit outside this block.";

        private static readonly string[] AdditionalSkillPlatforms =
            { "vscode", "trae", "kiro", "kimi", "qoder", "codebuddy", "trae_cli" };
        private static readonly string[] SupportedPlatforms =
            new[] { "codex", "claude", "cursor", "opencode", "dsh", "antigravity", "pi" }
                .Concat(AdditionalSkillPlatforms).ToArray();

        private static readonly SkillDefinition[] SkillCatalog =
        {
            new SkillDefinition(
                "unity-mcp-workflow",
                "1.1.2",
                "Unity MCP Workflow",
                "Efficient workflow for using Unity MCP to edit, import, compile, inspect, and test Unity projects, including screenshot and Game View recording verification.",
                true,
                "Use this skill when Codex or another AI agent is working in a Unity project and needs to verify code, prefabs, UI, Play Mode behavior, screenshots, Game View recordings, scene hierarchy, console logs, domain reloads, or MCP connection issues.",
                new[]
                {
                    "Use Unity MCP as the source of truth for Editor state, scene hierarchy, prefab references, runtime objects, compilation status, and Play Mode behavior.",
                    "Locate the real Unity project root and active scene before editing.",
                    "Independently match the connected initialize context's project_path/project_id to the intended project before writes. Prefer project-scoped endpoints; use verified expected_context on legacy URLs. Preserve project/session/reload identity on evidence, and treat a mismatch as a stop condition, not a reason to fall back to another interaction method.",
                    "Inspect hierarchy, prefab paths, selected objects, and relevant component references through MCP before changing user-named objects. Treat user-provided object names as hints, not paths.",
                    "Tool returns are structured JSON: `{success, message, data}` for success and `{success: false, code, error, data}` for errors. Parse `data` and check `code` (UPPERCASE_SNAKE_CASE) for branching — do not pattern-match free-form text.",
                    "Prefer `instanceId` returned by tools for follow-up calls and pass it back with explicit `find_method=by_id`. This is more reliable than re-resolving by `name` when scenes contain duplicates.",
                    "Use the `find_method` parameter on GameObject/Component tools to choose how a target is resolved: `by_id`, `by_name`, `by_path`, `by_tag`, `by_layer`, `by_component`, or `by_id_or_name_or_path`. Default auto-detect routes integers through `by_id_or_name_or_path` (ID first, then exact name), slashed strings through `by_path`, and other strings through `by_name`. Pass explicit `by_id` when a stale or invalid ID must fail instead of falling back.",
                    "When a GameObject has multiple components of the same type, target a specific one with `component_instance_id` instead of the type name to avoid hitting the wrong component.",
                    "Set component fields with `set_component_property(ies)`: it now writes through SerializedObject, so `[SerializeField] private` fields are reachable. Pass Object references as JSON `{\"fileID\": <instanceId>}` (preferred) or `{\"assetPath\": \"Assets/...\"}`. The response reports per-field success/failure.",
                    "For field-only prefab asset changes, prefer `set_prefab_property(ies)`. Use a verified `Assets/**/*.prefab` path; when duplicate hierarchy paths or components are reported, select only an index returned by that ambiguity response. Use Prefab Mode or `LoadPrefabContents` for structural edits.",
                    "Unless the user explicitly requests a full rebuild, preserve the existing hierarchy when editing UI or GameObject prefabs and modify only the required objects, components, and serialized fields; do not recreate the entire prefab.",
                    "Inspect editor-level state through dedicated tools: `get_selection`, `set_selection`, `get_prefab_stage`, `get_active_tool`, `get_windows`, `get_tags`, `get_layers`, `get_build_settings`. Do not write `execute_code` snippets just to read this.",
                    "When no specialized MCP tool covers an editor action, try `execute_menu_item` (e.g. 'GameObject/2D Object/Sprite', 'Window/Layouts/Default', 'Edit/Project Settings...') before falling back to `execute_code`.",
                    "Use `get_tool_capabilities` to distinguish implemented tools from current exposure. Prefer structured queries, Sprite inspection, audits, editor preparation, UI defaults, preview sessions and visual evidence tools; `execute_code` is the fallback for project-specific gaps.",
                    "Tool Exposure defaults to a focused `core`; `full` retains all registered tools unless customized. Prefer specific tools for scene, asset, GameObject, component, prefab, camera, UI, package, animation, file, or visual-feedback operations that are actually exposed.",
                    "If Tool Exposure has been customized and a named tool is unavailable, adapt to the exposed tool list and report which expected tool is missing.",
                    "Never edit Unity serialized files (`.unity`, `.prefab`, `.asset`) with shell text tools or patches. Use Unity MCP or Editor APIs for scenes, prefabs, and ScriptableObject assets; shell tools may only inspect or locate these files.",
                    "Choose the correct edit surface: source files with normal repo tools, scene objects through Unity APIs and saved scenes, prefab assets through `PrefabUtility.LoadPrefabContents` and `SaveAsPrefabAsset`.",
                    "For `execute_code`, prefer the IFunplayCommand template over the legacy `static string Run()`: include `using Funplay.Editor.Tools.Scripting;`, implement `IFunplayCommand`, and use `ctx.RegisterObjectCreation`, `ctx.RegisterObjectModification`, `ctx.DestroyObject` so created/modified objects participate in editor Undo automatically. Use `ctx.Log` / `ctx.LogWarning` / `ctx.LogError` for traceable output that comes back in the response (without polluting the Unity console).",
                    "Batch related Unity-side changes in one guarded `execute_code` snippet. Null-guard every lookup, return explicit missing path/object/component messages, and include concise before/after values.",
                    "`execute_code` refreshes by default. Use skip_refresh only after independently verifying that the intended assemblies are ready, for example when initiating a test that must not be interrupted by another refresh.",
                    "For project-specific execute_code work, use a unique request_key, retain execution task identity, and recover through get_task(kind=execution). Serialization failure or a response timeout is not rollback; inspect executed/execution_status and exact saved state before any new write. Read large stored results in bounded pages rather than repeating the snippet.",
                    "After source/resource edits use `prepare_editor` with the intended edit/play target and a unique request_key; retain data.task.task_id and use `get_task` with bounded waiting and the last revision. Require operation.status=ready, current_editor.ready=true and the expected current mode before validation.",
                    "Check compiler errors, console exceptions and project initialization separately from Editor preparation.",
                    "Separate Editor readiness, actual PlayerLoop frame/clock progression, input fidelity, rendered correctness and application acceptance. Encoded video frames and dispatched UI/physics events do not prove gameplay advanced or legacy Input Down/Held/Up occurred. For scoped verification, risky references or continuation evidence, read the execution-trust reference.",
                    ProjectSkillReferences.InputBackendCompatibilityGuidance,
                    ProjectSkillReferences.BackgroundExecutionGuidance,
                    "After a dropped connection, retry the operation status read using the same ID/key. Historical reload recovery and HTTP reachability alone do not establish current readiness.",
                    "`request_recompile` is rejected while Unity is in Play Mode — Unity does not process script compilation or domain reloads while playing. Call `exit_play_mode` first, then retry `request_recompile`.",
                    "If an arbitrary edit is interrupted, its result remains unknown until exact object/asset readback establishes what executed; preparation IDs do not make arbitrary scripts replay-safe.",
                    "Read back exact values from Unity after changes, not only success messages.",
                    "Test actual behavior in Unity through hierarchy, console logs, Play Mode, UI interactions, screenshots, or targeted `execute_code` checks.",
                    "Use `capture_game_view` for static visual checks and short `record_game_view` clips for animation or interaction sequences; retain the returned `recording_id`, poll status or stop that recording, and inspect the local MP4 only after `data.ready=true`. A successful tool response alone does not prove a completed recording or correct behavior.",
                    "When Unity readback and text files disagree for serialized scene or prefab state, trust Unity readback and investigate the asset path.",
                    "Do not run self-healing fallback loops. If a reference, path, tool, or package is missing, report one clear error and stop or skip that item instead of guessing new paths or silently creating replacements.",
                    "For `UnityEngine.Object` references, never use `??=` for lazy rebinding. Use explicit `if (field == null) field = Resolve();` checks so Unity fake-null references are handled correctly.",
                    "If Play Mode is entered, exit Play Mode before finishing unless the user explicitly wants it left running."
                }),
            new SkillDefinition(
                "unity-ui-composition",
                "1.1.1",
                "Unity UI Composition",
                "Build and revise Unity UI, primarily uGUI mobile page prefabs, with framework-aware routing, Sprite import safety, text effects, localization and visual verification.",
                true,
                "Use this built-in skill when creating, assembling, adapting, reviewing, or fixing Unity UI, especially Canvas-based mobile screen or popup prefabs. Identify the target framework before applying component guidance.",
                new[]
                {
                    "Inspect the existing Canvas, hierarchy, prefab ownership, anchors, serialized references, layout controllers, and target orientation before editing.",
                    "Unless the user explicitly requests a full rebuild, preserve the existing UI prefab hierarchy and modify only the required objects, components, and serialized fields.",
                    "When design images are supplied, inspect every requested screen and state, reproduce visible details rather than only the rough layout, and compare actual Unity captures against each reference. Preserve prefab structure and bindings without preserving known visual mismatches; ask focused questions when material ambiguity remains after inspecting the references and project assets, and report unresolved differences instead of silently simplifying the design.",
                    "Use Canvas Scaler with Scale With Screen Size as the usual mobile baseline. Explicit user or design-specification resolutions take priority; otherwise preserve an existing project's reference resolution. For a new portrait project with no specified resolution, use the supplied full-page design image's dimensions, and default to 1080 x 2340 only when no design image is supplied. Resolve ambiguous reference sizes before choosing, and verify Match and responsive layout across target aspect ratios.",
                    "Use RectTransform anchors for parent-relative placement, keep UI local scale at one, and resize through width, height, offsets, or layout properties instead of Transform scale.",
                    "Respect the design's existing edge spacing and preserve or reuse the project's existing safe-area handling. Do not proactively add safe-area adaptation scripts, SafeAreaRoot containers, or extra insets. If validation reveals an actual cutout or system-bar overlap, report it and confirm the intended fix before adding adaptation unless the user already requested it.",
                    "For portrait UI, anchor persistent controls to top and bottom regions and stretch the main viewport between them; for landscape UI, organize controls into left, center, right, and corner regions and verify 16:9, ultrawide, 16:10, and 4:3 layouts.",
                    "Use Image for Sprite-based UI and nine-sliced frames, RawImage for arbitrary Texture or RenderTexture content, and AspectRatioFitter only for isolated media whose aspect must be preserved.",
                    "Before using Image.Type.Sliced, verify the displayed Sprite has suitable Sprite.border insets derived from its artwork; all-zero borders do not produce nine-slicing. Apply source Sprite import changes, read back the imported border, and verify resized corners and edges rather than merely setting Sliced or arbitrary border values.",
                    "Use Horizontal, Vertical, or Grid Layout Group for dynamic repeated content, LayoutElement to declare size intent, and ContentSizeFitter only on axes whose size must follow content; do not create competing layout controllers.",
                    "Build ScrollRect as ScrollRect root to Viewport with RectMask2D to Content, enable only the required axis, align growing content through anchors and pivot, and virtualize large lists.",
                    "Before creating text, inspect the relevant screens and project assets to determine whether UnityEngine.UI.Text or TextMeshProUGUI is the established convention; preserve the existing component type, follow the prevailing project choice, and default to TextMeshProUGUI only when a new project has no convention.",
                    "Do not add Outline, Shadow, or similar BaseMeshEffect components as default decoration; use them only when the design explicitly requires the effect or the project already has a verified style that uses it, and account for the added geometry and overdraw.",
                    "When the design reference explicitly shows an outline, shadow, glow, face dilation, or another text effect and the project uses TextMeshProUGUI, reproduce it with the TextMeshProUGUI component and TMP shader material properties or a dedicated project material preset; use outlineColor and outlineWidth for a simple outline, and never mutate a shared fontSharedMaterial unless the style is intentionally global.",
                    "Prefer a complete, saved, Editor-authored page prefab as the UI deliverable, with nested control prefabs and serialized references as needed. Runtime code should instantiate or pool these prefabs, bind data and listeners, and handle state or animation; do not procedurally reconstruct stable pages or controls at runtime merely for implementation convenience.",
                    "Only when runtime construction is explicitly justified, keep a dynamic TMP_InputField inactive or disabled until its textComponent and textViewport (plus placeholder when used) are assigned; its caret renderer is initialized during OnEnable only when the text component is already bound, so bind first and enable last.",
                    "Use one EventSystem and the matching input module, keep Raycast Target enabled only on graphics that receive pointer input, and synchronize CanvasGroup alpha, interactable, and blocksRaycasts during transitions.",
                    ProjectSkillReferences.InputBackendCompatibilityGuidance,
                    ProjectSkillReferences.BackgroundExecutionGuidance,
                    "Animate a visual child rather than a RectTransform driven by a Layout Group, kill or cancel prior animations before replay, restore deterministic state on disable, and use unscaled time for UI that must work while gameplay is paused.",
                    "Clamp edge controls after layout and visual children are finalized by measuring their complete RectTransform bounds, not only the root sizeDelta.",
                    "Prefer serialized component references and stable semantic names over Transform.Find paths or default duplicate names.",
                    "Validate hierarchy and exact RectTransform values through Unity, then test screenshots, interaction, safe areas, localization, and reopen behavior in Device Simulator and representative real-device builds.",
                    "Use screenshots for static layout and short `record_game_view` clips for transitions, scrolling, caret blinking, animation interruption, or close and reopen behavior; start before the relevant interaction, wait for `data.ready=true`, and review the actual clip before reporting temporal behavior as verified.",
                    "Verify the actual authored scene and camera with advancing PlayerLoop frames. UI handler dispatch, synthetic input edges, encoded frames and correct-looking fixture overlays are separate evidence layers; none alone proves the requested in-game behavior. For material defects trace actual shared render slots, prefab overrides, particle trails, textures, masks and camera context without instantiating materials during inspection.",
                    "Profile before optimizing; split static and frequently changing UI into a small number of purposeful canvases, atlas compatible sprites, reduce overdraw, and avoid unnecessary layout rebuilds."
                }),
        };

        internal static IReadOnlyList<SkillDefinition> GetBuiltInSkills()
        {
            return SkillCatalog.Where(skill => skill.IsBuiltIn).ToArray();
        }

        internal static IReadOnlyList<SkillDefinition> GetOptionalSkills()
        {
            return SkillCatalog.Where(skill => !skill.IsBuiltIn).ToArray();
        }

        internal static IReadOnlyList<string> GetSupportedPlatforms()
        {
            return SupportedPlatforms;
        }

        internal static string GetPlatformIdForConfigTarget(string targetName)
        {
            switch (targetName?.Trim().ToLowerInvariant())
            {
                case "codex":
                    return "codex";
                case "opencode":
                    return "opencode";
                case "claude code":
                    return "claude";
                case "cursor":
                    return "cursor";
                case "deepseek harness":
                    return "dsh";
                case "antigravity":
                    return "antigravity";
                case "pi":
                    return "pi";
                case "vs code":
                case "vs code / copilot":
                case "vs code insiders":
                case "github copilot":
                    return "vscode";
                case "qoder cli / app":
                case "qoder ide":
                case "qoder cn ide":
                case "qoder cn cli":
                    return "qoder";
                case "codebuddy ide 4.x":
                case "workbuddy code ide 5+":
                    return "codebuddy";
                case "trae":
                case "trae ide":
                    return "trae";
                case "trae cli 2":
                    return "trae_cli";
                case "kiro":
                    return "kiro";
                case "kimi":
                case "kimi code":
                    return "kimi";
                default:
                    return null;
            }
        }

        internal static ProjectSkillsManifest LoadManifest(string projectRoot)
        {
            var manifestPath = GetManifestPath(projectRoot);
            try
            {
                if (File.Exists(manifestPath))
                {
                    var json = File.ReadAllText(manifestPath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var loaded = JsonUtility.FromJson<ProjectSkillsManifest>(json);
                        if (loaded != null)
                            return NormalizeManifest(loaded);
                    }
                }
            }
            catch
            {
            }

            return CreateDefaultManifest();
        }

        internal static void SaveManifest(string projectRoot, ProjectSkillsManifest manifest)
        {
            var normalized = NormalizeManifest(manifest);
            normalized.skillVersions = BuildCurrentSkillVersionEntries(normalized);
            var manifestPath = GetManifestPath(projectRoot);
            var directory = Path.GetDirectoryName(manifestPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(manifestPath, JsonUtility.ToJson(normalized, true));
        }

        internal static string GetManifestPath(string projectRoot)
        {
            return Path.Combine(projectRoot, ManifestDirectory, ManifestFileName);
        }

        internal static string GetCodexAgentsPath(string projectRoot)
        {
            return Path.Combine(projectRoot, "AGENTS.md");
        }

        internal static string GetClaudeInstructionsPath(string projectRoot)
        {
            return Path.Combine(projectRoot, "CLAUDE.md");
        }

        internal static string GetCursorRulesPath(string projectRoot)
        {
            return Path.Combine(projectRoot, ".cursor", "rules");
        }

        internal static string GetCodexSkillsRoot(string projectRoot)
        {
            return Path.Combine(projectRoot, ".codex", "skills");
        }

        /// <summary>
        /// OpenCode discovers project skills under <c>.opencode/</c>. Its documentation gives this
        /// directory an optional plural -- <c>.opencode/skill(s)/&lt;name&gt;/SKILL.md</c>, the same
        /// way it spells the sibling <c>agent(s)</c>, <c>command(s)</c> and <c>plugin(s)</c> ones --
        /// and the plural is the form its own config example and documented skills paths use, so
        /// that is what gets written here. Worth knowing when checking that a write landed:
        /// OpenCode also auto-loads <c>~/.claude/skills/</c> and <c>~/.agents/skills/</c>, so a
        /// session can list skills that did not come from this project at all.
        /// </summary>
        internal static string GetOpenCodeSkillsRoot(string projectRoot)
        {
            return Path.Combine(projectRoot, ".opencode", "skills");
        }

        internal static string GetClaudeSkillsRoot(string projectRoot)
        {
            return Path.Combine(projectRoot, ".claude", "skills");
        }

        /// <summary>
        /// DeepSeek Harness discovers project skills at <c>&lt;projectRoot&gt;/.dsh/skills</c> (its
        /// rank-100 "project-dsh" root), where ITS project root is the nearest ancestor containing a
        /// <c>.git</c> entry -- not the directory the session was started in. In the monorepo layout
        /// (git root above the Unity project folder) writing under this Unity project's own directory
        /// would land at a path DSH never scans, silently. The skills are therefore written at the
        /// discovered repository root, the same walk <see cref="FunplayMCPClientConfigPanel"/>
        /// uses for Claude Code's projects["&lt;path&gt;"] key.
        /// </summary>
        internal static string GetDshSkillsRoot(string projectRoot)
        {
            return Path.Combine(FunplayMCPClientConfigPanel.FindGitRootOrSelf(projectRoot), ".dsh", "skills");
        }

        /// <summary>
        /// Antigravity's workspace skills, MCP config and instructions share one resolved root.
        /// Open that root as the Antigravity workspace, including for a nested Unity project.
        /// </summary>
        internal static string GetAntigravitySkillsRoot(string projectRoot)
        {
            return Path.Combine(FunplayMCPClientConfigPanel.GetAntigravityWorkspaceRoot(projectRoot), ".agents", "skills");
        }

        internal static string GetAntigravityAgentsPath(string projectRoot)
        {
            return Path.Combine(FunplayMCPClientConfigPanel.GetAntigravityWorkspaceRoot(projectRoot), "AGENTS.md");
        }

        internal static string GetAdditionalSkillsRoot(string projectRoot, string platform)
        {
            switch (platform)
            {
                case "pi": return GetAntigravitySkillsRoot(projectRoot);
                case "vscode": return Path.Combine(projectRoot, ".github", "skills");
                case "qoder": return Path.Combine(projectRoot, ".qoder", "skills");
                case "codebuddy": return Path.Combine(projectRoot, ".codebuddy", "skills");
                case "trae": return Path.Combine(projectRoot, ".trae", "skills");
                case "trae_cli": return Path.Combine(FunplayMCPClientConfigPanel.FindGitRootOrSelf(projectRoot), ".trae", "skills");
                case "kiro": return Path.Combine(projectRoot, ".kiro", "skills");
                case "kimi": return Path.Combine(projectRoot, ".kimi-code", "skills");
                default: throw new ArgumentException("Unsupported additional skills platform.", nameof(platform));
            }
        }

        private static bool UsesSharedAgentSkills(ProjectSkillsManifest manifest) =>
            manifest.platforms.Contains("antigravity", StringComparer.OrdinalIgnoreCase) ||
            manifest.platforms.Contains("pi", StringComparer.OrdinalIgnoreCase);

        internal static void ApplyConfiguration(string projectRoot, IEnumerable<string> selectedPlatforms, IEnumerable<string> selectedOptionalSkills)
        {
            var previousManifest = LoadManifest(projectRoot);
            var manifest = new ProjectSkillsManifest
            {
                platforms = selectedPlatforms?.Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>(),
                optionalSkills = selectedOptionalSkills?.Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>()
            };

            var normalized = NormalizeManifest(manifest);
            ValidateReferenceDestinations(projectRoot, normalized.platforms);
            var syncAntigravity = UsesSharedAgentSkills(normalized) || UsesSharedAgentSkills(previousManifest);
            if (syncAntigravity)
            {
                var workspaceAgents = GetAntigravityAgentsPath(projectRoot);
                if (!string.Equals(Path.GetFullPath(GetCodexAgentsPath(projectRoot)), workspaceAgents, StringComparison.Ordinal) &&
                    IsManagedFile(workspaceAgents) && !AgentsBlockBelongsToProject(workspaceAgents, projectRoot))
                    throw new InvalidOperationException(
                        $"'{workspaceAgents}' already contains Funplay guidance for another Unity project. " +
                        "Resolve the workspace's shared guidance before applying Antigravity/Pi skills.");
            }

            SaveManifest(projectRoot, normalized);
            SyncAgentsInstructions(projectRoot, normalized, syncAntigravity);
            SyncCodex(projectRoot, normalized);
            SyncClaude(projectRoot, normalized);
            SyncCursor(projectRoot, normalized);
            SyncOpenCode(projectRoot, normalized);
            SyncDsh(projectRoot, normalized);
            if (syncAntigravity)
                SyncAntigravity(projectRoot, normalized);
            // TRAE IDE uses the Unity project, while CLI 2 uses the repository root.
            // If those coincide, write once and delete only when both are disabled.
            var destinations = AdditionalSkillPlatforms
                .Where(id => normalized.platforms.Contains(id) || previousManifest.platforms.Contains(id))
                .GroupBy(id => Path.GetFullPath(GetAdditionalSkillsRoot(projectRoot, id)), StringComparer.Ordinal);
            foreach (var destination in destinations)
            {
                var skillsRoot = destination.Key;
                var platform = destination.FirstOrDefault(id => normalized.platforms.Contains(id));
                if (platform != null)
                {
                    Directory.CreateDirectory(skillsRoot);
                    WriteManagedSkillDirectories(skillsRoot, normalized,
                        (SkillPlatform)Enum.Parse(typeof(SkillPlatform), platform, true));
                }
                else
                    DeleteManagedSkillDirectories(skillsRoot);
            }
        }

        internal static bool IsPlatformConfigured(string projectRoot, string platformId)
        {
            var manifest = LoadManifest(projectRoot);
            return manifest.platforms.Contains(platformId, StringComparer.OrdinalIgnoreCase);
        }

        internal static IReadOnlyList<SkillDefinition> GetInstalledSkills(ProjectSkillsManifest manifest)
        {
            var installedIds = new HashSet<string>(
                GetBuiltInSkills().Select(skill => skill.Id),
                StringComparer.OrdinalIgnoreCase);

            if (manifest?.optionalSkills != null)
            {
                foreach (var id in manifest.optionalSkills)
                    installedIds.Add(id);
            }

            return SkillCatalog.Where(skill => installedIds.Contains(skill.Id)).ToArray();
        }

        internal static ProjectSkillsUpgradeStatus GetUpgradeStatus(
            string projectRoot,
            ProjectSkillsManifest manifest,
            string platformId)
        {
            var normalized = NormalizeManifest(manifest);
            if (string.IsNullOrEmpty(projectRoot) ||
                string.IsNullOrEmpty(platformId) ||
                !normalized.platforms.Contains(platformId, StringComparer.OrdinalIgnoreCase))
            {
                return new ProjectSkillsUpgradeStatus(Array.Empty<SkillFileVersionStatus>());
            }

            var expectedFiles = GetExpectedVersionedFilesForPlatform(projectRoot, normalized, platformId);
            var entries = new List<SkillFileVersionStatus>(expectedFiles.Count);
            foreach (var expected in expectedFiles)
            {
                entries.Add(InspectVersionedFile(expected));
            }

            return new ProjectSkillsUpgradeStatus(entries);
        }

        internal static bool IsManagedFile(string path)
        {
            try
            {
                return File.Exists(path) && File.ReadAllText(path).Contains(ManagedMarker, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        internal static string[] GetPlatformConflictPaths(string projectRoot, IEnumerable<string> selectedPlatforms)
        {
            var conflicts = new List<string>();
            var platforms = new HashSet<string>(selectedPlatforms ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            // AGENTS.md and CLAUDE.md are shared files. Their Funplay block is appended when no
            // managed marker exists, so user-owned content there is no longer an overwrite conflict.
            // Cursor rules remain Funplay-namespaced whole files and still need conflict handling.
            if (platforms.Contains("cursor"))
            {
                var rulesRoot = GetCursorRulesPath(projectRoot);
                foreach (var skill in SkillCatalog)
                {
                    var path = Path.Combine(rulesRoot, $"funplay-{skill.Id}.mdc");
                    if (File.Exists(path) && !IsManagedFile(path))
                        conflicts.Add(path);
                }
            }

            var manifest = NormalizeManifest(new ProjectSkillsManifest { platforms = platforms.ToList() });
            foreach (var platform in manifest.platforms)
            {
                foreach (var reference in GetProtectedSkillFiles(projectRoot, manifest, platform))
                {
                    var conflict = GetReferenceConflictPath(reference.Path);
                    if (conflict != null)
                        conflicts.Add(conflict);
                }
            }

            return conflicts.Distinct(StringComparer.Ordinal).ToArray();
        }

        internal static void ValidateReferenceDestinations(string projectRoot, IEnumerable<string> platforms)
        {
            // Also called before UI overwrite prompts: reference conflicts are protected, unlike
            // legacy Cursor entrypoints which support an explicit overwrite confirmation.
            var manifest = NormalizeManifest(new ProjectSkillsManifest { platforms = platforms?.ToList() });
            foreach (var platform in manifest.platforms)
            {
                foreach (var reference in GetProtectedSkillFiles(projectRoot, manifest, platform))
                {
                    var conflict = GetReferenceConflictPath(reference.Path);
                    if (conflict != null)
                        throw new InvalidOperationException(
                            $"'{conflict}' blocks a Funplay-managed skill file. " +
                            "Move or rename it before applying Project Skills; no skills files were changed.");
                }
            }
        }

        private static string GetReferenceConflictPath(string path)
        {
            if (Directory.Exists(path) || (File.Exists(path) && !IsManagedFile(path)))
                return path;
            var parent = Path.GetDirectoryName(path);
            while (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
            {
                if (File.Exists(parent))
                    return parent;
                parent = Path.GetDirectoryName(parent);
            }
            return null;
        }

        internal static IReadOnlyList<string> GetGeneratedPathsForPlatform(string projectRoot, ProjectSkillsManifest manifest, string platformId)
        {
            var enabled = manifest != null && manifest.platforms.Contains(platformId, StringComparer.OrdinalIgnoreCase);
            if (!enabled)
                return Array.Empty<string>();

            var paths = new List<string> { GetManifestPath(projectRoot) };

            switch (platformId?.Trim().ToLowerInvariant())
            {
                case "codex":
                    paths.Add(GetCodexAgentsPath(projectRoot));
                    paths.Add(GetCodexSkillsRoot(projectRoot));
                    break;
                case "claude":
                    paths.Add(GetClaudeInstructionsPath(projectRoot));
                    paths.Add(GetClaudeSkillsRoot(projectRoot));
                    break;
                case "cursor":
                    paths.Add(GetCursorRulesPath(projectRoot));
                    break;
                case "opencode":
                    paths.Add(GetCodexAgentsPath(projectRoot));
                    paths.Add(GetOpenCodeSkillsRoot(projectRoot));
                    break;
                case "dsh":
                    paths.Add(GetCodexAgentsPath(projectRoot));
                    paths.Add(GetDshSkillsRoot(projectRoot));
                    break;
                case "antigravity":
                case "pi":
                    paths.Add(GetAntigravityAgentsPath(projectRoot));
                    paths.Add(GetAntigravitySkillsRoot(projectRoot));
                    break;
                case "vscode":
                case "qoder":
                case "codebuddy":
                case "trae":
                case "trae_cli":
                case "kiro":
                case "kimi":
                    paths.Add(GetAdditionalSkillsRoot(projectRoot, platformId.Trim().ToLowerInvariant()));
                    break;
            }

            return paths;
        }

        // Platforms share one block when their instruction paths coincide. Antigravity additionally
        // needs the block at the workspace root when Unity lives inside a repository subdirectory.
        private static void SyncAgentsInstructions(
            string projectRoot, ProjectSkillsManifest manifest, bool syncAntigravity)
        {
            var antigravityEnabled = UsesSharedAgentSkills(manifest);
            var agentsPath = GetCodexAgentsPath(projectRoot);
            var antigravityPath = GetAntigravityAgentsPath(projectRoot);
            var sharedPath = string.Equals(Path.GetFullPath(agentsPath), antigravityPath, StringComparison.Ordinal);

            if (!sharedPath && syncAntigravity)
            {
                SyncAgentsBlock(antigravityPath, projectRoot, manifest, antigravityEnabled);
            }

            var enabled =
                manifest.platforms.Contains("codex", StringComparer.OrdinalIgnoreCase) ||
                manifest.platforms.Contains("opencode", StringComparer.OrdinalIgnoreCase) ||
                manifest.platforms.Contains("dsh", StringComparer.OrdinalIgnoreCase) ||
                (antigravityEnabled && sharedPath);

            SyncAgentsBlock(agentsPath, projectRoot, manifest, enabled);
        }

        private static bool AgentsBlockBelongsToProject(string path, string projectRoot)
        {
            var content = File.ReadAllText(path);
            var begin = content.IndexOf(ManagedMarker, StringComparison.Ordinal);
            if (begin < 0)
                return false;
            var end = content.IndexOf(ManagedEndMarker, begin, StringComparison.Ordinal);
            var block = end > begin ? content.Substring(begin, end - begin) : content.Substring(begin);
            return block.Contains($"- Project root: `{projectRoot}`");
        }

        private static void SyncAgentsBlock(
            string agentsPath, string projectRoot, ProjectSkillsManifest manifest, bool enabled)
        {
            if (!enabled)
            {
                RemoveManagedBlock(agentsPath, "# AGENTS.md", BuildLegacyCodexAgentsContentVariants(projectRoot, manifest));
                return;
            }

            WriteManagedBlock(
                agentsPath,
                "# AGENTS.md",
                BuildAgentsManagedBlock(projectRoot, manifest),
                BuildLegacyCodexAgentsContentVariants(projectRoot, manifest));
        }

        private static void SyncCodex(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = manifest.platforms.Contains("codex", StringComparer.OrdinalIgnoreCase);
            var skillsRoot = GetCodexSkillsRoot(projectRoot);

            if (!enabled)
            {
                DeleteManagedSkillDirectories(skillsRoot);
                return;
            }

            Directory.CreateDirectory(skillsRoot);
            WriteManagedSkillDirectories(skillsRoot, manifest, SkillPlatform.Codex);
        }

        private static void SyncClaude(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = manifest.platforms.Contains("claude", StringComparer.OrdinalIgnoreCase);
            var claudePath = GetClaudeInstructionsPath(projectRoot);
            var skillsRoot = GetClaudeSkillsRoot(projectRoot);

            if (!enabled)
            {
                RemoveManagedBlock(claudePath, "# CLAUDE.md", BuildLegacyClaudeInstructionsContent(projectRoot, manifest));
                DeleteManagedSkillDirectories(skillsRoot);
                return;
            }

            Directory.CreateDirectory(skillsRoot);

            // Manage only the delimited begin..end block; hand-authored content elsewhere in
            // CLAUDE.md is preserved (created/appended if the file has no block yet).
            WriteManagedBlock(
                claudePath,
                "# CLAUDE.md",
                BuildClaudeManagedBlock(projectRoot, manifest),
                BuildLegacyClaudeInstructionsContent(projectRoot, manifest));

            WriteManagedSkillDirectories(skillsRoot, manifest, SkillPlatform.Claude);
        }

        private static void SyncCursor(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = manifest.platforms.Contains("cursor", StringComparer.OrdinalIgnoreCase);
            var rulesRoot = GetCursorRulesPath(projectRoot);

            if (!enabled)
            {
                DeleteManagedCursorRules(rulesRoot);
                return;
            }

            Directory.CreateDirectory(rulesRoot);
            WriteManagedCursorRules(rulesRoot, manifest);
        }

        private static void SyncOpenCode(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = manifest.platforms.Contains("opencode", StringComparer.OrdinalIgnoreCase);
            var skillsRoot = GetOpenCodeSkillsRoot(projectRoot);

            if (!enabled)
            {
                DeleteManagedSkillDirectories(skillsRoot);
                return;
            }

            Directory.CreateDirectory(skillsRoot);
            WriteManagedSkillDirectories(skillsRoot, manifest, SkillPlatform.OpenCode);
        }

        private static void SyncDsh(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = manifest.platforms.Contains("dsh", StringComparer.OrdinalIgnoreCase);
            var skillsRoot = GetDshSkillsRoot(projectRoot);

            if (!enabled)
            {
                DeleteManagedSkillDirectories(skillsRoot);
                return;
            }

            Directory.CreateDirectory(skillsRoot);
            WriteManagedSkillDirectories(skillsRoot, manifest, SkillPlatform.Dsh);
        }

        private static void SyncAntigravity(string projectRoot, ProjectSkillsManifest manifest)
        {
            var enabled = UsesSharedAgentSkills(manifest);
            var skillsRoot = GetAntigravitySkillsRoot(projectRoot);

            if (!enabled)
            {
                DeleteManagedSkillDirectories(skillsRoot);
                return;
            }

            Directory.CreateDirectory(skillsRoot);
            WriteManagedSkillDirectories(skillsRoot, manifest, SkillPlatform.Agents);
        }

        private static void WriteManagedSkillDirectories(string skillsRoot, ProjectSkillsManifest manifest, SkillPlatform platform)
        {
            DeleteManagedSkillDirectories(skillsRoot);

            foreach (var skill in GetInstalledSkills(manifest))
            {
                var directory = Path.Combine(skillsRoot, $"funplay-{skill.Id}");
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "SKILL.md"), BuildSkillDocument(skill, platform));
                WriteManagedSkillReferences(directory, skill);
            }
        }

        private static void WriteManagedCursorRules(string rulesRoot, ProjectSkillsManifest manifest)
        {
            DeleteManagedCursorRules(rulesRoot);

            foreach (var skill in GetInstalledSkills(manifest))
            {
                var path = Path.Combine(rulesRoot, $"funplay-{skill.Id}.mdc");
                File.WriteAllText(path, BuildCursorRuleContent(skill));
                WriteManagedSkillReferences(rulesRoot, skill);
            }
        }

        private static void WriteManagedSkillReferences(string root, SkillDefinition skill)
        {
            foreach (var reference in ProjectSkillReferences.GetForSkill(skill.Id))
            {
                var path = Path.Combine(root, reference.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,
                    ManagedMarker + "\n" + BuildSkillVersionMarker(skill) + "\n\n" + reference.Value);
            }
        }

        private static void DeleteManagedSkillReferences(string root, SkillDefinition skill)
        {
            foreach (var relativePath in ProjectSkillReferences.GetForSkill(skill.Id).Keys)
            {
                var path = Path.Combine(root, relativePath);
                if (IsManagedFile(path))
                    File.Delete(path);

                // Remove only empty generated parents; leave user notes and other providers alone.
                var parent = Path.GetDirectoryName(path);
                while (!string.Equals(parent, root, StringComparison.Ordinal) && Directory.Exists(parent))
                {
                    if (Directory.EnumerateFileSystemEntries(parent).Any())
                        break;
                    Directory.Delete(parent);
                    parent = Path.GetDirectoryName(parent);
                }
            }
        }

        private static void DeleteManagedSkillDirectories(string skillsRoot)
        {
            if (!Directory.Exists(skillsRoot))
                return;

            foreach (var directory in Directory.GetDirectories(skillsRoot, "funplay-*", SearchOption.TopDirectoryOnly))
            {
                var skillPath = Path.Combine(directory, "SKILL.md");
                if (IsManagedFile(skillPath))
                {
                    File.Delete(skillPath);
                    var skill = SkillCatalog.FirstOrDefault(candidate =>
                        string.Equals(Path.GetFileName(directory), $"funplay-{candidate.Id}", StringComparison.OrdinalIgnoreCase));
                    if (skill != null)
                        DeleteManagedSkillReferences(directory, skill);
                    if (!Directory.EnumerateFileSystemEntries(directory).Any())
                        Directory.Delete(directory);
                }
            }
        }

        private static void DeleteManagedCursorRules(string rulesRoot)
        {
            if (!Directory.Exists(rulesRoot))
                return;

            foreach (var file in Directory.GetFiles(rulesRoot, "funplay-*.mdc", SearchOption.TopDirectoryOnly))
            {
                if (IsManagedFile(file))
                    File.Delete(file);
            }

            foreach (var skill in SkillCatalog)
                DeleteManagedSkillReferences(rulesRoot, skill);
        }

        // Write `block` (which begins with ManagedMarker and ends with ManagedEndMarker) into a
        // shared root instructions file, managing ONLY the delimited region and preserving all
        // user content outside it:
        //   - file absent/empty        -> create `defaultTitle` + block
        //   - complete begin..end block -> replace just the block region in place
        //   - begin marker, no end      -> migrate an exact legacy generated file; otherwise stop
        //                                  with a manual-migration error rather than clobber content
        //   - no begin marker           -> append the block below the existing user content
        private static void WriteManagedBlock(string path, string defaultTitle, string block, params string[] legacyContents)
        {
            if (!File.Exists(path))
            {
                File.WriteAllText(path, defaultTitle + "\n\n" + block + "\n");
                return;
            }

            var content = File.ReadAllText(path);
            var beginCount = CountOccurrences(content, ManagedMarker);
            var endCount = CountOccurrences(content, ManagedEndMarker);
            var begin = content.IndexOf(ManagedMarker, StringComparison.Ordinal);
            var end = begin >= 0
                ? content.IndexOf(ManagedEndMarker, begin + ManagedMarker.Length, StringComparison.Ordinal)
                : -1;

            if (beginCount == 1 && endCount == 1 && end > begin)
            {
                var prefix = content.Substring(0, begin);
                var suffix = content.Substring(end + ManagedEndMarker.Length);
                File.WriteAllText(path, prefix + block + suffix);
                return;
            }

            if (beginCount == 1 && endCount == 0)
            {
                if (MatchesAnyLegacyContent(content, legacyContents))
                {
                    File.WriteAllText(path, defaultTitle + "\n\n" + block + "\n");
                    return;
                }

                throw new InvalidOperationException(
                    $"'{path}' contains a legacy Funplay begin marker without an end marker and no longer exactly matches the known generated file. No content was changed. Preserve any hand-authored text, then either remove the legacy begin marker so Funplay can append a new block, or add '{ManagedEndMarker}' immediately after the Funplay-managed section.");
            }

            if (beginCount != 0 || endCount != 0)
                throw new InvalidOperationException(
                    $"'{path}' contains duplicate, unmatched, or out-of-order Funplay managed markers. No content was changed. Keep exactly one '{ManagedMarker}' followed by one '{ManagedEndMarker}'.");

            var trimmed = content.TrimEnd('\n', '\r', ' ', '\t');
            var userContent = trimmed.Length == 0 ? defaultTitle : trimmed;
            File.WriteAllText(path, userContent + "\n\n" + block + "\n");
        }

        // Inverse of WriteManagedBlock, used when a platform is disabled: strip ONLY the managed
        // block and keep the user's content. If nothing but a bare title (or whitespace) remains,
        // the file was Funplay-only, so delete it. Exact legacy generated files can also be safely
        // deleted; edited legacy files are left untouched and reported for manual cleanup.
        private static void RemoveManagedBlock(string path, string defaultTitle, params string[] legacyContents)
        {
            if (!File.Exists(path))
                return;

            var content = File.ReadAllText(path);
            var beginCount = CountOccurrences(content, ManagedMarker);
            var endCount = CountOccurrences(content, ManagedEndMarker);
            var begin = content.IndexOf(ManagedMarker, StringComparison.Ordinal);
            var end = begin >= 0
                ? content.IndexOf(ManagedEndMarker, begin + ManagedMarker.Length, StringComparison.Ordinal)
                : -1;

            if (beginCount == 0 && endCount == 0)
                return;

            if (beginCount == 1 && endCount == 0)
            {
                if (MatchesAnyLegacyContent(content, legacyContents))
                {
                    File.Delete(path);
                    return;
                }

                throw new InvalidOperationException(
                    $"'{path}' contains an edited legacy Funplay file with no end marker. It was left untouched while disabling Project Skills. Preserve any hand-authored text and remove the stale Funplay section manually.");
            }

            if (beginCount != 1 || endCount != 1 || end <= begin)
                throw new InvalidOperationException(
                    $"'{path}' contains duplicate, unmatched, or out-of-order Funplay managed markers. It was left untouched while disabling Project Skills.");

            var prefix = content.Substring(0, begin);
            var suffix = content.Substring(end + ManagedEndMarker.Length);
            var remaining = (prefix + suffix).Trim();

            if (remaining.Length == 0 || remaining == defaultTitle.Trim())
            {
                File.Delete(path);
                return;
            }

            File.WriteAllText(path, prefix.TrimEnd() + "\n" + suffix.TrimStart('\n', '\r'));
        }

        private static int CountOccurrences(string content, string marker)
        {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(marker))
                return 0;

            var count = 0;
            var index = 0;
            while ((index = content.IndexOf(marker, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += marker.Length;
            }
            return count;
        }

        private static bool ManagedTextEquals(string left, string right)
        {
            return string.Equals(NormalizeManagedText(left), NormalizeManagedText(right), StringComparison.Ordinal);
        }

        // A legacy (begin-marker-only) file is safe to rewrite wholesale only if it is byte-identical
        // to something Funplay generated. `legacyContents` therefore carries the current rendering AND
        // the renderings older plugin versions produced: the comparison is against text, so editing the
        // managed block's wording would otherwise make every not-yet-migrated file on disk look
        // hand-authored and hard-fail the migration.
        private static bool MatchesAnyLegacyContent(string content, string[] legacyContents)
        {
            if (legacyContents == null)
                return false;

            foreach (var legacy in legacyContents)
            {
                if (ManagedTextEquals(content, legacy))
                    return true;
            }

            return false;
        }

        private static string NormalizeManagedText(string value)
        {
            return (value ?? string.Empty)
                .Replace("\r\n", "\n")
                .Replace('\r', '\n')
                .TrimEnd('\n', ' ', '\t');
        }

        private static List<SkillVersionEntry> BuildCurrentSkillVersionEntries(ProjectSkillsManifest manifest)
        {
            return GetInstalledSkills(manifest)
                .OrderBy(skill => skill.Id, StringComparer.OrdinalIgnoreCase)
                .Select(skill => new SkillVersionEntry { id = skill.Id, version = skill.Version })
                .ToList();
        }

        private static string BuildSkillVersionSignature(SkillDefinition skill)
        {
            return $"{skill.Id}@{skill.Version}";
        }

        private static string BuildSkillVersionMarker(SkillDefinition skill)
        {
            return $"{SkillVersionMarkerPrefix}{BuildSkillVersionSignature(skill)} -->";
        }

        private static string BuildProjectSkillVersionsSummary(IEnumerable<SkillDefinition> skills)
        {
            return string.Join(
                ", ",
                (skills ?? Array.Empty<SkillDefinition>())
                    .OrderBy(skill => skill.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(BuildSkillVersionSignature));
        }

        private static string BuildProjectSkillVersionsMarker(IEnumerable<SkillDefinition> skills)
        {
            return $"{ProjectSkillVersionsMarkerPrefix}{BuildProjectSkillVersionsSummary(skills)} -->";
        }

        private static List<ExpectedSkillVersionFile> GetExpectedVersionedFilesForPlatform(
            string projectRoot,
            ProjectSkillsManifest manifest,
            string platformId)
        {
            var skills = GetInstalledSkills(manifest).ToArray();
            var result = new List<ExpectedSkillVersionFile>();

            switch (platformId?.Trim().ToLowerInvariant())
            {
                case "codex":
                    AddProjectVersionFile(result, GetCodexAgentsPath(projectRoot), skills);
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetCodexSkillsRoot(projectRoot), $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "claude":
                    AddProjectVersionFile(result, GetClaudeInstructionsPath(projectRoot), skills);
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetClaudeSkillsRoot(projectRoot), $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "cursor":
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetCursorRulesPath(projectRoot), $"funplay-{skill.Id}.mdc"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "opencode":
                    AddProjectVersionFile(result, GetCodexAgentsPath(projectRoot), skills);
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetOpenCodeSkillsRoot(projectRoot), $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "dsh":
                    AddProjectVersionFile(result, GetCodexAgentsPath(projectRoot), skills);
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetDshSkillsRoot(projectRoot), $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "antigravity":
                case "pi":
                    AddProjectVersionFile(result, GetAntigravityAgentsPath(projectRoot), skills);
                    foreach (var skill in skills)
                    {
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetAntigravitySkillsRoot(projectRoot), $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id,
                            skill.Version,
                            BuildSkillVersionMarker(skill)));
                    }
                    break;
                case "vscode":
                case "qoder":
                case "codebuddy":
                case "trae":
                case "trae_cli":
                case "kiro":
                case "kimi":
                    foreach (var skill in skills)
                        result.Add(new ExpectedSkillVersionFile(
                            Path.Combine(GetAdditionalSkillsRoot(projectRoot, platformId.Trim().ToLowerInvariant()),
                                $"funplay-{skill.Id}", "SKILL.md"),
                            skill.Id, skill.Version, BuildSkillVersionMarker(skill)));
                    break;
            }

            return result;
        }

        private static void AddProjectVersionFile(
            List<ExpectedSkillVersionFile> result,
            string path,
            IReadOnlyList<SkillDefinition> skills)
        {
            result.Add(new ExpectedSkillVersionFile(
                path,
                "project",
                BuildProjectSkillVersionsSummary(skills),
                BuildProjectSkillVersionsMarker(skills)));
        }

        private static SkillFileVersionStatus InspectVersionedFile(ExpectedSkillVersionFile expected)
        {
            var primary = InspectVersionedFileOnly(expected);
            if (primary.RequiresUpgrade)
                return primary;

            // One status per skill is retained for existing clients. If its entrypoint is current
            // but a supporting reference is not, report the failing reference as that skill's path.
            foreach (var relativePath in ProjectSkillReferences.GetForSkill(expected.SkillId).Keys)
            {
                var reference = InspectVersionedFileOnly(new ExpectedSkillVersionFile(
                    Path.Combine(Path.GetDirectoryName(expected.Path), relativePath),
                    expected.SkillId, expected.ExpectedVersion, expected.ExpectedMarker));
                if (reference.RequiresUpgrade)
                    return reference;
            }
            return primary;
        }

        private static IEnumerable<ExpectedSkillVersionFile> GetProtectedSkillFiles(
            string projectRoot, ProjectSkillsManifest manifest, string platformId)
        {
            foreach (var entry in GetExpectedVersionedFilesForPlatform(projectRoot, manifest, platformId))
            {
                // An edition may discover an existing user-owned SKILL.md even on
                // first setup. Do not replace it just because a sibling edition is enabled.
                if (AdditionalSkillPlatforms.Contains(platformId))
                    yield return entry;
                foreach (var relativePath in ProjectSkillReferences.GetForSkill(entry.SkillId).Keys)
                    yield return new ExpectedSkillVersionFile(
                        Path.Combine(Path.GetDirectoryName(entry.Path), relativePath),
                        entry.SkillId, entry.ExpectedVersion, entry.ExpectedMarker);
            }
        }

        private static SkillFileVersionStatus InspectVersionedFileOnly(ExpectedSkillVersionFile expected)
        {
            if (!File.Exists(expected.Path))
            {
                return new SkillFileVersionStatus(
                    expected.Path,
                    expected.SkillId,
                    expected.ExpectedVersion,
                    "missing",
                    true,
                    false,
                    true);
            }

            string content;
            try
            {
                content = File.ReadAllText(expected.Path);
            }
            catch
            {
                return new SkillFileVersionStatus(
                    expected.Path,
                    expected.SkillId,
                    expected.ExpectedVersion,
                    "unreadable",
                    false,
                    true,
                    true);
            }

            var managed = content.Contains(ManagedMarker, StringComparison.Ordinal);
            if (!managed)
            {
                return new SkillFileVersionStatus(
                    expected.Path,
                    expected.SkillId,
                    expected.ExpectedVersion,
                    "unmanaged",
                    false,
                    true,
                    true);
            }

            if (expected.SkillId == "project")
            {
                var beginCount = CountOccurrences(content, ManagedMarker);
                var endCount = CountOccurrences(content, ManagedEndMarker);
                var begin = content.IndexOf(ManagedMarker, StringComparison.Ordinal);
                var end = begin >= 0
                    ? content.IndexOf(ManagedEndMarker, begin + ManagedMarker.Length, StringComparison.Ordinal)
                    : -1;
                if (beginCount != 1 || endCount != 1 || end <= begin)
                {
                    return new SkillFileVersionStatus(
                        expected.Path,
                        expected.SkillId,
                        expected.ExpectedVersion,
                        beginCount == 1 && endCount == 0 ? "legacy marker" : "invalid markers",
                        false,
                        false,
                        true);
                }
            }

            if (content.Contains(expected.ExpectedMarker, StringComparison.Ordinal))
            {
                return new SkillFileVersionStatus(
                    expected.Path,
                    expected.SkillId,
                    expected.ExpectedVersion,
                    expected.ExpectedVersion,
                    false,
                    false,
                    false);
            }

            var installedVersion = expected.SkillId == "project"
                ? ExtractMarkerValue(content, ProjectSkillVersionsMarkerPrefix)
                : ExtractSkillVersion(content, expected.SkillId);
            if (string.IsNullOrEmpty(installedVersion))
                installedVersion = "unknown";

            return new SkillFileVersionStatus(
                expected.Path,
                expected.SkillId,
                expected.ExpectedVersion,
                installedVersion,
                false,
                false,
                true);
        }

        private static string ExtractSkillVersion(string content, string skillId)
        {
            var markerValue = ExtractMarkerValue(content, SkillVersionMarkerPrefix);
            if (string.IsNullOrEmpty(markerValue))
                return null;

            var prefix = skillId + "@";
            return markerValue.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? markerValue.Substring(prefix.Length)
                : markerValue;
        }

        private static string ExtractMarkerValue(string content, string markerPrefix)
        {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(markerPrefix))
                return null;

            var start = content.IndexOf(markerPrefix, StringComparison.Ordinal);
            if (start < 0)
                return null;

            start += markerPrefix.Length;
            var end = content.IndexOf(" -->", start, StringComparison.Ordinal);
            if (end < 0)
                return null;

            return content.Substring(start, end - start).Trim();
        }

        // Shared by every AGENTS.md-reading client; see SyncAgentsInstructions.
        private static string BuildAgentsManagedBlock(string projectRoot, ProjectSkillsManifest manifest)
        {
            var installed = GetInstalledSkills(manifest);
            return
$@"{ManagedMarker}
{BuildProjectSkillVersionsMarker(installed)}

# Funplay Unity MCP Project Guidance

{CodexManagedNotice}

## Installed project skills

{string.Join("\n", installed.Select(skill => $"- `funplay-{skill.Id}` v{skill.Version} - {skill.Description}"))}

## Agent workflow rules

- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode, `.dsh/skills/` for DeepSeek Harness, `.agents/skills/` for Antigravity.
- Prefer structured MCP tools; use `execute_code` for project-specific gaps. For new snippets, include `using Funplay.Editor.Tools.Scripting;`, implement `IFunplayCommand`, and use `ctx.RegisterObjectCreation` / `RegisterObjectModification` / `DestroyObject` so changes participate in Undo automatically.
- Confirm the Unity project root, active scene, and real object/prefab/asset path before edits. Treat user-provided object names as hints, not paths.
- Inspect Unity objects through MCP before changing user-named scene or prefab targets. Carry the returned `instanceId` into follow-up calls (`find_method=by_id`) instead of re-resolving by name.
- Tool returns are structured JSON (`{{success, message, data}}` / `{{success: false, code, error, data}}`). Branch on `code`, not free-form text.
- Set component fields with `set_component_property(ies)` — it picks up `[SerializeField] private` fields and accepts Object references as `{{""fileID"": <instanceId>}}` or `{{""assetPath"": ""Assets/...""}}`.
- For field-only prefab asset edits, use `set_prefab_property(ies)` with a verified `Assets/**/*.prefab` path. If it reports duplicate paths or components, retry only with an index from that response; use Prefab Mode for structural edits.
- Read editor state through dedicated tools (`get_selection`, `get_prefab_stage`, `get_tags`, `get_layers`, `get_build_settings`); use `execute_menu_item` before falling back to ad-hoc `execute_code`.
- Never edit `.unity`, `.prefab`, or `.asset` files with shell text tools or patches; use Unity MCP / Editor APIs for scenes, prefabs, and ScriptableObject assets.
- Save only the scene or prefab assets intentionally modified, then read back exact values.
- Prefer structured query/audit/edit tools in Core; low-frequency configuration and preview management remain in Full. Use `get_tool_capabilities` to check exposure; respect customized allowlists.
- `execute_code` refreshes by default; use skip_refresh only after verifying the intended assemblies are ready.
- In `execute_code`, null-guard every lookup and return explicit missing path/object/component messages; do not run self-healing fallback loops.
- For Unity object references, do not use `??=` for lazy rebinding; use explicit `if (field == null) field = Resolve();`.
- After edits use `prepare_editor` with the intended mode and a unique request_key; use the returned task_id with `get_task`, wait_seconds and after_revision until operation.status=ready and current_editor confirms readiness and mode, then check console errors. Honor poll_after_ms on unchanged results.
- `request_recompile` is rejected while Unity is in Play Mode. Call `exit_play_mode` first, then retry.
- On disconnect, retry the same operation status read by ID/key. Historical reload recovery or HTTP reachability alone does not establish current readiness.
- An interrupted arbitrary mutation has unknown outcome until exact object/asset readback confirms it; never automatically replay it.
- Avoid changing `Library/`, `Temp/`, `Logs/`, or `obj/`.

## Project

- Project root: `{projectRoot}`
- Product name: `{Application.productName}`

## Notes

- Re-run `Funplay > Project Skills` after changing selected skills or platforms.
{ManagedEndMarker}";
        }

        private static string BuildClaudeManagedBlock(string projectRoot, ProjectSkillsManifest manifest)
        {
            var installed = GetInstalledSkills(manifest);
            return
$@"{ManagedMarker}
{BuildProjectSkillVersionsMarker(installed)}

# Funplay Unity MCP Project Guidance

{ClaudeManagedNotice}

## Installed skills

{string.Join("\n", installed.Select(skill => $"- `{skill.Id}` v{skill.Version} - {skill.Description}"))}

## Preferred workflow

- Use Funplay MCP tools for Unity editor state and automation.
- Prefer structured MCP operations; use `execute_code` only for project-specific orchestration not covered by them. For new snippets, include `using Funplay.Editor.Tools.Scripting;`, implement `IFunplayCommand`, and use `ctx.RegisterObjectCreation` / `RegisterObjectModification` / `DestroyObject` so changes participate in Undo and `ctx.Log` for traceable output.
- Confirm the Unity project root, active scene, and real object/prefab/asset path before edits. Treat user-provided object names as hints, not paths.
- Inspect Unity objects through MCP before changing user-named scene or prefab targets. Carry the returned `instanceId` into follow-up calls (`find_method=by_id`) instead of re-resolving by name.
- Tool returns are structured JSON (`{{success, message, data}}` / `{{success: false, code, error, data}}`). Branch on `code`, not free-form text.
- Set component fields with `set_component_property(ies)` — it picks up `[SerializeField] private` fields and accepts Object references as `{{""fileID"": <instanceId>}}` or `{{""assetPath"": ""Assets/...""}}`.
- For field-only prefab asset edits, use `set_prefab_property(ies)` with a verified `Assets/**/*.prefab` path. If it reports duplicate paths or components, retry only with an index from that response; use Prefab Mode for structural edits.
- Read editor state through `get_selection`, `get_prefab_stage`, `get_tags`, `get_layers`, `get_build_settings`; try `execute_menu_item` before writing ad-hoc `execute_code`.
- Never edit `.unity`, `.prefab`, or `.asset` files with shell text tools or patches; use Unity MCP / Editor APIs for scenes, prefabs, and ScriptableObject assets.
- Save only the scene or prefab assets intentionally modified, then read back exact values.
- Prefer structured query/audit/edit tools in Core; low-frequency configuration and preview management remain in Full. Use `get_tool_capabilities` to check exposure; respect customized allowlists.
- `execute_code` refreshes by default; use skip_refresh only after verifying the intended assemblies are ready.
- In `execute_code`, null-guard every lookup and return explicit missing path/object/component messages; do not run self-healing fallback loops.
- For Unity object references, do not use `??=` for lazy rebinding; use explicit `if (field == null) field = Resolve();`.
- After edits use `prepare_editor` with the intended mode and a unique request_key; use the returned task_id with `get_task`, wait_seconds and after_revision until operation.status=ready and current_editor confirms readiness and mode, then check console errors. Honor poll_after_ms on unchanged results.
- `request_recompile` is rejected while Unity is in Play Mode. Call `exit_play_mode` first, then retry.
- On disconnect, retry the same operation status read by ID/key. Historical reload recovery or HTTP reachability alone does not establish current readiness.
- An interrupted arbitrary mutation has unknown outcome until exact object/asset readback confirms it; never automatically replay it.
- If a Claude Code session reports another `funplay-*` MCP server entry as unreachable, check whether its name matches this project's own before treating Funplay as broken. Funplay registers one independent entry per Unity project, but Claude Code's connection check surfaces every registered entry on the machine regardless of which project the session is in — a different project's entry being disconnected is expected when that project's Editor isn't currently open, and it should not be deleted, since it may still be in active use by that project.
- Additional installed skills are available under `.claude/skills/`.

## Project

- Project root: `{projectRoot}`
- Product name: `{Application.productName}`
{ManagedEndMarker}";
        }

        private static string BuildLegacyCodexAgentsContent(string projectRoot, ProjectSkillsManifest manifest)
        {
            var block = RemoveManagedEndMarker(BuildAgentsManagedBlock(projectRoot, manifest))
                .Replace(CodexManagedNotice, "This file is managed by Funplay MCP for Unity.");
            return "# AGENTS.md\n" + RestoreLegacyWorkflowWording(block, false) + "\n";
        }

        /// <summary>
        /// Every rendering of the legacy AGENTS.md a released plugin version could have written, newest
        /// first. Only the wording differs between them, so each older rendering is expressed as a
        /// reverse substitution on the current one rather than as a second frozen copy of the whole
        /// block -- append a new entry here whenever <see cref="BuildAgentsManagedBlock"/>'s text
        /// changes, or files still carrying the previous wording stop migrating.
        /// </summary>
        private static string[] BuildLegacyCodexAgentsContentVariants(
            string projectRoot, ProjectSkillsManifest manifest)
        {
            var current = BuildLegacyCodexAgentsContent(projectRoot, manifest);

            // Pre-Antigravity: the skills bullet named Codex, OpenCode and DSH before Antigravity
            // joined the shared AGENTS.md block.
            var preAntigravity = current
                .Replace(
                    "- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode, `.dsh/skills/` for DeepSeek Harness, `.agents/skills/` for Antigravity.",
                    "- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode, `.dsh/skills/` for DeepSeek Harness.");

            // Pre-DSH: the block named Codex and OpenCode before DeepSeek Harness joined the shared
            // AGENTS.md block. Files on disk still carrying this wording must keep migrating.
            var preDsh = preAntigravity
                .Replace(
                    "- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode, `.dsh/skills/` for DeepSeek Harness.",
                    "- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode.");

            // <= 0.6.2: the block predates OpenCode support and was worded for Codex alone.
            var codexOnly = preDsh
                .Replace("## Agent workflow rules", "## Codex workflow rules")
                .Replace(
                    "- Prefer project-local Funplay skills: `.codex/skills/` for Codex, `.opencode/skills/` for OpenCode.",
                    "- Prefer project-local Funplay skills under `.codex/skills/`.");

            return new[] { current, preAntigravity, preDsh, codexOnly };
        }

        private static string BuildLegacyClaudeInstructionsContent(string projectRoot, ProjectSkillsManifest manifest)
        {
            var block = RemoveManagedEndMarker(BuildClaudeManagedBlock(projectRoot, manifest))
                .Replace(ClaudeManagedNotice, "This file is managed by Funplay MCP for Unity for Claude Code.");
            return "# CLAUDE.md\n" + RestoreLegacyWorkflowWording(block, true) + "\n";
        }

        // Legacy begin-marker-only files are matched exactly before replacement. Keep their
        // released wording stable when the current managed guidance gains new tool workflows.
        private static string RestoreLegacyWorkflowWording(string block, bool claude)
        {
            return block
                .Replace("Prefer structured MCP tools; use `execute_code` for project-specific gaps.", "Use `execute_code` as the primary Unity automation tool.")
                .Replace("Prefer structured MCP operations; use `execute_code` only for project-specific orchestration not covered by them.", "Use `execute_code` for non-trivial Unity orchestration.")
                .Replace("Prefer structured query/audit/edit tools in Core; low-frequency configuration and preview management remain in Full. Use `get_tool_capabilities` to check exposure; respect customized allowlists.", "With default `core` exposure, use the focused workflow tools. With default `full` exposure, prefer specific MCP tools for simple editor operations.")
                .Replace("`execute_code` refreshes by default; use skip_refresh only after verifying the intended assemblies are ready.", claude
                    ? "`execute_code` refreshes assets and waits for compilation before running. For other tools that depend on freshly compiled code, still call `request_recompile` after external script edits."
                    : "`execute_code` refreshes the asset database and waits for compilation before running. For other tools that depend on freshly compiled code, still call `request_recompile` after external script edits.")
                .Replace("After edits use `prepare_editor` with the intended mode and a unique request_key; use the returned task_id with `get_task`, wait_seconds and after_revision until operation.status=ready and current_editor confirms readiness and mode, then check console errors. Honor poll_after_ms on unchanged results.", "After code or resource edits, exit Play Mode if needed, call `request_recompile`, `wait_for_compilation`, then read compilation or console errors.")
                .Replace("On disconnect, retry the same operation status read by ID/key. Historical reload recovery or HTTP reachability alone does not establish current readiness.", "After `enter_play_mode`, the HTTP server briefly drops while Unity reloads the domain. Poll `tools/list` or `get_reload_recovery_status` until it responds again before issuing the next tool call.")
                .Replace("An interrupted arbitrary mutation has unknown outcome until exact object/asset readback confirms it; never automatically replay it.", claude
                    ? "If domain reload interrupts a request, treat the result as unknown until `get_reload_recovery_status`, compilation checks, and MCP readback confirm it."
                    : "If recompilation triggers a domain reload or interrupts a request, treat the result as unknown until `get_reload_recovery_status`, compilation checks, and MCP readback confirm it.");
        }

        private static string RemoveManagedEndMarker(string block)
        {
            var suffix = "\n" + ManagedEndMarker;
            return block != null && block.EndsWith(suffix, StringComparison.Ordinal)
                ? block.Substring(0, block.Length - suffix.Length)
                : block;
        }

        private static string BuildCursorRuleContent(SkillDefinition skill)
        {
            if (string.Equals(skill.Id, "unity-ui-composition", StringComparison.OrdinalIgnoreCase))
                return BuildUnityUiCompositionCursorRuleContent(skill);

            var alwaysApply = skill.IsBuiltIn ? "true" : "false";
            var isWorkflow = string.Equals(skill.Id, "unity-mcp-workflow", StringComparison.OrdinalIgnoreCase);
            var recordingGuidance = isWorkflow
                ? BuildReliableUiToolGuidance() + BuildGameViewRecordingGuidance()
                : string.Empty;
            return
$@"---
description: {skill.Description}
alwaysApply: {alwaysApply}
version: {skill.Version}
---
{ManagedMarker}
{BuildSkillVersionMarker(skill)}

# {skill.Title}

{skill.WhenToUse}
{(isWorkflow ? BuildUiAutomationGuidance() : string.Empty)}
{(isWorkflow ? BuildProjectCompatibilityRouting() : string.Empty)}

## Rules

{string.Join("\n", skill.Rules.Select(rule => $"- {rule}"))}
{recordingGuidance}
## Metadata

- Skill id: `{skill.Id}`
- Skill version: `{skill.Version}`
- Built-in: `{skill.IsBuiltIn}`
- Source: `https://github.com/FunplayAI/funplay-unity-mcp`
";
        }

        private static string BuildUnityUiCompositionCursorRuleContent(SkillDefinition skill)
        {
            var alwaysApply = skill.IsBuiltIn ? "true" : "false";
            return
$@"---
description: {skill.Description}
alwaysApply: {alwaysApply}
version: {skill.Version}
---
{ManagedMarker}
{BuildSkillVersionMarker(skill)}

# {skill.Title}

{skill.WhenToUse}
{BuildUnityUiCompositionBody()}
## Metadata

- Skill id: `{skill.Id}`
- Skill version: `{skill.Version}`
- Built-in: `{skill.IsBuiltIn}`
- Source: `https://github.com/FunplayAI/funplay-unity-mcp`
";
        }

        private static string BuildSkillDocument(SkillDefinition skill, SkillPlatform platform)
        {
            if (string.Equals(skill.Id, "unity-mcp-workflow", StringComparison.OrdinalIgnoreCase))
                return BuildUnityMcpWorkflowSkillDocument(skill, platform);

            if (string.Equals(skill.Id, "unity-ui-composition", StringComparison.OrdinalIgnoreCase))
                return BuildUnityUiCompositionSkillDocument(skill, platform);

            return
$@"---
name: funplay-{skill.Id}
description: {skill.Description}
---
{ManagedMarker}
{BuildSkillVersionMarker(skill)}

# {skill.Title}

{skill.WhenToUse}

## Rules

{string.Join("\n", skill.Rules.Select(rule => $"- {rule}"))}

## Metadata

- Original skill id: `{skill.Id}`
- Skill version: `{skill.Version}`
- Platform: `{platform.ToString().ToLowerInvariant()}`
- Source repository: `https://github.com/FunplayAI/funplay-unity-mcp`
";
        }

        private static string BuildUnityUiCompositionSkillDocument(SkillDefinition skill, SkillPlatform platform)
        {
            return
$@"---
name: funplay-{skill.Id}
description: {skill.Description}
---
{ManagedMarker}
{BuildSkillVersionMarker(skill)}

# {skill.Title}

{skill.WhenToUse}
{BuildUnityUiCompositionBody()}
## Metadata

- Original skill id: `{skill.Id}`
- Skill version: `{skill.Version}`
- Platform: `{platform.ToString().ToLowerInvariant()}`
- Source repository: `https://github.com/FunplayAI/funplay-unity-mcp`
";
        }

        private static string BuildProjectCompatibilityRouting()
        {
            return
@"
## Version And Package Compatibility

For package setup, unresolved types or version-dependent APIs, read [Project compatibility and package readiness](references/unity-mcp-workflow/project-compatibility.md). Distinguish requested, resolved and actually loaded packages before using their APIs. Keep the current MCP session and the project's Unity version; this skill does not require Unity 6 or the Unity CLI.

For identity guards, recoverable execution tasks/results, strict input, PlayerLoop stalls, owned cleanup, serialized-reference protection and hash-validated continuation, read [Execution trust and faithful verification](references/unity-mcp-workflow/execution-trust.md). Keep compile, resource, input, render and application acceptance separate.

For a new `execute_code` operation, use `get_editor_state`'s `data.request_key_prefix` (or the prefix from a recent execution receipt) plus a unique suffix. Keep the complete original `request_key` (128 characters max) and task ID. For lost replies query `get_task(kind=execution)`; on `EXECUTION_RECEIPT_EXPIRED` verify the actual effect. Never change the prefix to retry.

";
        }

        private static string BuildUiReferenceRouting()
        {
            return
@"
## Framework And Task Routing

Identify the target screen's framework before editing. The Canvas component guidance below applies to uGUI, not automatically to UI Toolkit or IMGUI. Preserve the existing framework, text convention and bindings; do not convert or rebuild a screen to fit this skill.

Read only the references needed for the current task:

- For unfamiliar or mixed UI frameworks and Editor windows: [UI framework selection](references/unity-ui-composition/ui-frameworks.md).
- Before changing Sprite borders, pivots or slicing: [Sprite importer safety](references/unity-ui-composition/sprite-importers.md).
- For font assets, text effects, missing glyphs or requested localization: [TMP and localization](references/unity-ui-composition/text-localization.md).
- When a supplied design image defines a page or several states: [Design image to editable prefab](references/unity-ui-composition/image-to-prefab.md). Map independent parts, reuse assets and compare actual captures region by region.

These are original Funplay adaptations informed by the pinned Unity official plugin 0.1.8-beta. They supplement, not replace, the MCP-first, prefab-preservation and design-fidelity rules here.

";
        }

        private static string BuildUnityUiCompositionBody()
        {
            return BuildUiAutomationGuidance() + BuildUiReferenceRouting() +
@"
## Operating Loop

1. Inspect before editing.
   - Confirm the active scene, Canvas render mode, Canvas Scaler settings, EventSystem and input module, target orientations, design resolution, safe-area policy, and relevant prefab asset paths.
   - Inspect the existing hierarchy, anchors, pivots, offsets, layout controllers, sibling order, Canvas sorting, serialized references, animation targets, and Prefab overrides.
   - Inspect representative screens and prefabs to determine whether `UnityEngine.UI.Text` or `TextMeshProUGUI` is the project's prevailing text component, and inspect existing visual-effect components and material presets before introducing a new UI effect.
   - Treat screenshots and design coordinates as visual intent, not as permission to replace a working hierarchy.
   - When design images are supplied, follow Design References And Clarification below to map screens and states, resolve material uncertainty, and validate the actual result against each requested reference.
2. Classify each region.
   - Identify full-bleed art and the design's existing edge spacing; reuse any existing safe-area policy without adding a new adaptation layer by default.
   - Mark placement as fixed to an edge or corner, stretched between regions, content-sized, repeated-layout content, scrollable content, modal, or world-space UI.
   - Decide which component owns each axis. One axis must not be driven concurrently by a Layout Group, ContentSizeFitter, AspectRatioFitter, animation, and manual code.
3. Make the smallest coherent change.
   - Preserve the prefab root, existing children, components, names, serialized references, animation bindings, and Prefab overrides unless a specific replacement is required.
   - Modify only the necessary RectTransforms, components, fields, and children. Do not recreate an entire UI or GameObject prefab unless the user explicitly requests a rebuild.
   - Author reusable user-facing screens, panels, and controls as prefabs with their hierarchy and component references wired in the Editor. Prefer a complete, saved page prefab that can be inspected and reused without running a UI-construction script; use nested prefabs for repeated controls as appropriate. Runtime code should instantiate or pool the authored prefabs, bind data and listeners, and handle state or animation. Do not move a stable UI hierarchy into procedural runtime construction merely for implementation convenience.
   - Use Unity MCP or Unity Editor APIs for `.prefab`, `.unity`, and `.asset` changes; never patch Unity YAML as text.
4. Read back and validate.
   - Read exact hierarchy, anchors, offsets, sizes, sprites (including borders for Sliced Images), text settings, raycast state, sorting, and references back from Unity.
   - Test layout, input, safe area, localization, animation interruption, close and reopen state, and runtime data changes.
   - Capture screenshots at representative aspect ratios for static layout; use a short `record_game_view` clip when correctness depends on an animation or interaction sequence. Use a real device build for performance and platform behavior before claiming device validation.

## Design References And Clarification

- For one or more design images, map each reference to its intended screen, popup, state, or responsive variant before editing. Do not merge incompatible variants or assume that upload order establishes version priority. Inspect every requested reference at a readable scale and look for matching project sprites, fonts, materials, and existing controls before assuming a detail is unavailable.
- Keep a compact per-screen checklist of visible details that matter: composition, alignment, spacing, sizes, text and line breaks, typography and effects, colors, icons, borders and corners, layering, and shown control states. Distinguish what the image actually shows from inferred behavior. Do not omit decorative details, reuse an approximate asset, or simplify a control merely because the rough layout already looks similar.
- When revising existing UI, preserve prefab structure, serialized references, and working behavior, not known visual mismatches. A clearly requested design change calls for scoped visual edits; the old UI looking different is not itself a reason to ask. If matching the design would conflict with an explicit preservation requirement or require changing existing behavior, explain the conflict and ask before that affected change.
- If reference and asset inspection still leave a material ambiguity, proactively ask a focused question before committing to that interpretation: identify the image, screen and region, state what cannot be determined, and offer plausible alternatives and their impact when useful. Examples include unreadable copy, conflicting versions, unclear page or state mapping, or missing exact artwork; request a clearer crop or source asset when that would resolve it. Do not silently invent text, omit an element, or substitute an approximation. Continue independent, clearly specified work while awaiting an answer; use project conventions for low-risk reversible details and disclose assumptions that affect the visible result rather than asking about every pixel.
- Validate every requested screen and state with actual Unity captures at the reference aspect ratio and comparable content, then check responsive variants separately. Inspect the captures, compare each region against its reference (side-by-side or with aligned overlays when useful), correct the differences, and recapture. Compilation success, component readback, or one correct page does not establish visual fidelity for the other pages. Do not stretch or crop the comparison to hide a mismatch.
- Before reporting completion, distinguish verified matches, user-approved deviations, unresolved differences, and unverified screens or states. Include any missing assets, unanswered visual decisions, or capture limitations. Do not claim full fidelity while known unapproved mismatches remain; ask the user to resolve remaining design choices instead of declaring an approximation complete.

## Component Selection

| Component | Use it for | Configure deliberately | Avoid |
| --- | --- | --- | --- |
| `Canvas` | Root render and sorting space | Use Screen Space - Overlay for ordinary HUD and menus, Screen Space - Camera when camera composition or scene interleaving is required, and World Space only for UI that belongs in the 3D world | Adding independent canvases only to organize folders; leaving Event Camera unset in Camera or World Space modes |
| `CanvasScaler` | Converting a design resolution to screen-space scale | For mobile screen UI, normally use Scale With Screen Size and a documented portrait or landscape reference resolution; choose Match from actual width and height constraints | Assuming Match `0.5` solves every aspect ratio or relying on Constant Physical Size without validating device DPI |
| `RectTransform` | Parent-relative position and size | Set anchors first, then pivot and offsets; keep local scale at one; use stretch anchors for flexible regions | Using anchoredPosition from one screenshot as universal placement or using Transform scale as a layout tool |
| `HorizontalLayoutGroup` / `VerticalLayoutGroup` | Dynamic rows, columns, button rails, and variable-length lists | Set padding, spacing, child size control, expansion, and child `LayoutElement` intent | Applying a Layout Group to hand-composed full-screen art or manually positioning driven children |
| `GridLayoutGroup` | Uniform inventory, level, or card cells | Choose cell size, spacing, start axis, and a row or column constraint | Expecting child preferred sizes to change grid cells; GridLayoutGroup assigns fixed cells |
| `LayoutElement` | Declaring minimum, preferred, flexible, or ignored layout behavior | Use it to override an Image, text, or nested group's layout contribution and to make selected siblings flexible | Adding it without selecting the properties that should override layout input |
| `ContentSizeFitter` | Making the current RectTransform follow its content on one or two axes | Prefer a single required axis; set the pivot to control growth direction; allow deferred layout unless immediate measurement is truly required | Putting it on every child controlled by a parent Layout Group or writing the same driven size manually |
| `AspectRatioFitter` | Preserving aspect for an isolated preview, card art, or media surface | Use Fit In Parent for letterboxing or Envelope Parent for cover behavior | Treating it as general safe-area or screen-aspect adaptation, or combining it with another controller on the same axis |
| `Image` | Sprite UI, icons, frames, progress fills, and nine-sliced controls | Use Simple for fixed art, Sliced for resizable panels and buttons only after verifying suitable Sprite borders, Tiled for repeatable patterns, and Filled for progress or radial values | Sliced with all-zero borders, stretching bordered art as Simple, leaving decorative graphics as Raycast Target, or using a unique material without need |
| `RawImage` | Arbitrary Texture, RenderTexture, camera, video, downloaded, or generated texture content | Preserve the source aspect and manage texture lifetime explicitly | Using RawImage for ordinary Sprite UI that should atlas and batch with other Images |
| `UnityEngine.UI.Text` | Text in an established legacy uGUI project or screen family | Use it only after inspection shows it is the prevailing project convention; match the existing Font, material, alignment, line spacing, overflow, and localization behavior | Introducing it into a new project, mixing it casually into a TMP-based screen, or converting existing labels without checking layout and serialized references |
| `TextMeshProUGUI` | Text in an established TMP project and the default for a new project with no existing text convention | Match the project's font assets and material presets; set wrapping, alignment, overflow, fallback fonts, and localization limits; constrain Auto Size to a narrow range; when the design explicitly shows a text effect, use TMP's own component and shader-material controls | Replacing an established `Text` component merely to modernize, continuous Auto Size on rapidly changing text, or shipping without required CJK and symbol glyphs |
| TMP font material / material preset | An outline, underlay or shadow, glow, face dilation, softness, or other text treatment explicitly visible in the design for a `TextMeshProUGUI` project | For a simple outline set the TMP component's `outlineColor` and `outlineWidth`; for underlay, glow, or other shader effects reuse an approved project preset or create a dedicated preset or material instance and verify it with fallback fonts | Adding a uGUI `Outline` or `Shadow` to TMP text by habit, changing a shared `fontSharedMaterial` and unintentionally restyling other labels, or enabling effects absent from the design |
| `Outline` / `Shadow` / similar `BaseMeshEffect` | A specifically designed effect on legacy `UnityEngine.UI.Text` or another Graphic, when required by the design or established project style | Reuse the project's approved style and keep effect distance, color, alpha, and stacking minimal; verify legibility and cost on target hardware; prefer TMP-native effects when the text component is `TextMeshProUGUI` | Adding generic polish by default, stacking effects, applying them broadly, or using them to compensate for weak contrast or incorrect layout; these effects duplicate UI geometry and increase overdraw |
| `TMP_InputField` | Editable TMP text | Author and validate a prefab with `textComponent`, `textViewport`, `placeholder` when used, target Graphic, navigation, and input settings already serialized; instantiate the prefab and bind data or listeners at runtime | Rebuilding a stable input hierarchy in code; if dynamic construction is genuinely required, never add it to an active GameObject and bind `textComponent` afterward because affected TMP versions create the caret renderer in `OnEnable` only when that reference is already present |
| `ScrollRect` | Drag or wheel scrolling through content larger than a viewport | Use `ScrollRect -> Viewport + RectMask2D -> Content`, reference both Viewport and Content, enable only required axes, and choose Clamped or Elastic intentionally | Unrestricted movement without recovery, deeply nested competing scroll axes, or instantiating thousands of live rows without virtualization |
| `RectMask2D` | Rectangular clipping in 2D Canvas UI | Prefer it for scroll viewports and rectangular reveal areas | Using stencil `Mask` for a simple rectangle |
| `Mask` | Clipping to a non-rectangular Graphic shape | Use only when the shape matters and account for stencil and material cost | Deeply nested masks or using it where RectMask2D is sufficient |
| `CanvasGroup` | Fading and enabling or disabling a whole panel | Change alpha, interactable, and blocksRaycasts together according to visible state; decide whether parent groups apply | Setting alpha to zero while leaving an invisible panel interactive or raycast-blocking |
| `Button` and other `Selectable` controls | Click, toggle, slider, dropdown, and navigation behavior | Put the main Raycast Target on the interactive root, set Target Graphic and navigation, and add and remove runtime listeners symmetrically | Multiple child Raycast Targets for one control, duplicate listeners, or visual-only disabled states |
| `EventSystem` and `GraphicRaycaster` | Routing pointer, touch, submit, cancel, and navigation events | Keep one EventSystem and one active matching input module; use `InputSystemUIInputModule` with the Input System; enable raycast only where required | A second EventSystem in additive scenes or physics blocking checks when they are unnecessary |

## Sliced Images And Sprite Borders

- Before setting `Image.type = Image.Type.Sliced`, inspect the Sprite actually displayed, including `overrideSprite` when present, and read its `Sprite.border`. An all-zero border does not produce nine-slicing; selecting Sliced alone is insufficient. Do not leave `This Image doesn't have a border.` unresolved and claim that the frame is correctly sliced.
- Choose border insets from the source artwork in pixels, preserving its rounded corners, outlines, and other non-stretchable edge details while leaving a usable stretchable center. `Vector4` order is **left, bottom, right, top** (`x, y, z, w`). Do not invent arbitrary nonzero values just to suppress the warning. Zero on some sides can be intentional for one-axis stretching; not every design needs four positive insets.
- Configure Border in Sprite Editor and Apply, or use the matching Sprite import API: for Single mode, set `TextureImporter.spriteBorder` and call `SaveAndReimport`; for Multiple mode, edit only the intended sub-sprite's border metadata, preserving its rect, name, IDs, and other slices. For atlased sprites, edit the source Sprite metadata, not the packed atlas texture or atlas padding.
- Check other consumers before changing a shared Sprite's border. Reuse a suitable existing bordered Sprite when possible; if the art is unsuitable or cannot safely be changed, report the limitation and choose an appropriate Image type or asset within the task scope. Do not replace the whole prefab or silently alter unrelated UI to resolve a border warning.
- After Apply or reimport, reacquire the displayed Sprite and read back `Sprite.border` and `Image.type`; an importer assignment alone is not verification. Resize at the intended minimum and representative target sizes and aspect ratios, then inspect the result: corners retain their shape, edge thickness is consistent, and the center has no seams or clipping. `pixelsPerUnitMultiplier` changes border sizing, not the slicing insets, and cannot replace missing borders.

## Canvas And Layering

- Use a small number of semantic layers such as Background, Screen, HUD, Overlay, Modal, Loading, and Debug. Make each layer a full-stretch RectTransform and define sibling or sorting order once.
- Preserve the design's full-bleed backgrounds and edge spacing. Reuse an existing safe-area container when the project already uses one; do not automatically insert a SafeAreaRoot or additional margins into a page prefab.
- When Modal or Loading UI is visible, block gameplay input explicitly; a visible scrim alone does not prove input is blocked.
- Keep one stable scrim per popup layer when a popup stack owns it. Restore the previous popup and its input state when the top popup closes.
- Distinguish Hide from Close. Hide can retain a cached instance; Close must release instantiated assets, handles, listeners, and transient state.
- Split static and frequently changing UI only when profiling shows rebuild cost. Nested canvases isolate rebuilds but prevent batching across canvas boundaries, so do not create one Canvas per widget.

## Canvas Scaler And RectTransform Rules

- Choose the Canvas Scaler reference resolution in this order: explicit user requirements or design specifications first; otherwise preserve an existing project's established baseline, including when adding a new page. Do not silently rescale the project's Canvas to match a newly supplied image.
- For a new portrait project with no specified reference resolution, inspect the supplied full-page design image and use its actual pixel width and height as the design coordinates. Only when no design image is supplied, default to `1080 x 2340`. This fallback is not a landscape default and does not override an existing project's baseline.
- If design images have conflicting page sizes, show only a cropped region, or do not establish the full-page dimensions, ask which page size or source artboard to use; do not infer the Canvas size from a thumbnail or silently apply the no-image fallback. Resolve conflicting explicit requirements before changing the affected layout.
- Record the chosen resolution and its source. Reference resolution defines design coordinates, not a fixed device or Game View resolution; continue validating other aspect ratios and safe areas.
- Start with Scale With Screen Size and Match `0.5` when width and height are equally important, then verify. Move Match toward width when horizontal design width must remain stable, or toward height when vertical design height must remain stable.
- Use anchors to express attachment: top bars to top stretch, bottom actions to bottom or bottom stretch, edge buttons to their corner, and center gameplay viewports to stretch between reserved regions.
- Set anchors before recording offsets. With separated anchors, `sizeDelta` is the delta relative to the anchor rectangle, not the final absolute size.
- Resize UI through RectTransform width, height, anchors, and offsets; leave localScale at one. Animate a child named Visual or Container when the root is layout-driven.
- When maintaining required dynamic layout code, respond to `OnRectTransformDimensionsChange` or an equivalent resolution and orientation signal for calculated page widths or aspect branches. Prefer authored anchors and offsets when they suffice; do not add a layout script by default or poll and rewrite every RectTransform every frame.
- Prefer `LayoutRebuilder.MarkLayoutForRebuild` for deferred updates. Use `Canvas.ForceUpdateCanvases` or `LayoutRebuilder.ForceRebuildLayoutImmediate` only when code must measure the final layout in the same operation, never as a routine per-frame fix.

## Safe Area

- Do not proactively write safe-area adaptation scripts, add a SafeAreaRoot, or apply extra edge insets merely because this is mobile UI. Assemble the page prefab with the design's intended spacing first; do not double-inset or shrink a design that already reserves sufficient space.
- Preserve and reuse the project's existing adaptation where applicable. This default is not permission to remove an existing component, change its behavior, or change platform settings.
- Check representative cutouts and system bars without adding adaptation code: top and bottom in portrait, and both sides in landscape. Design spacing may already be sufficient, but matching one design image does not establish support for every device. If an actual overlap remains, report the affected device, region and control, then confirm the desired fix before introducing new adaptation unless the user already requested it.
- Only when implementing explicitly requested or confirmed safe-area adaptation, read `Screen.safeArea`, convert both minimum and maximum corners to normalized anchors, guard zero screen dimensions, and update on relevant size or orientation changes. Inspect `PlayerSettings.Android.renderOutsideSafeArea` and the existing hierarchy to avoid applying the same inset twice; keep full-bleed art outside the adapted content.
- For that confirmed adaptation, measure nested edge content after layout using `RectTransformUtility.CalculateRelativeRectTransformBounds(parent, visualRoot)` when complete visual bounds are needed. Do not attach runtime clamping scripts to otherwise-correct authored pages by default.

## Portrait Mobile Pattern

- Organize the screen as Top, Center, and Bottom regions. Anchor persistent status and currency UI to Top; navigation, primary actions, and skill buttons to Bottom; stretch the game or page viewport through Center.
- Reserve top and bottom space with offsets on the stretched center viewport instead of giving the viewport a fixed height.
- Let additional height on tall phones expand the center region. Do not multiply every vertical coordinate by the screen aspect ratio.
- For horizontally paged home screens, compute each page from the current viewport width and recompute content width and selected-page position when dimensions change.
- Keep centered popup content within a safe maximum height. Use scrolling for localized or data-driven content that can exceed that height.

## Landscape Mobile Pattern

- Organize the screen as Left, Center, Right, plus stable corners. Put high-frequency gameplay content in Center and distribute controls so neither side becomes a single crowded column.
- Use 16:9 as a common gameplay baseline, but branch deliberately for ultrawide, 16:10, and 4:3 tablet layouts. Anchors handle attachment; a small aspect-aware layout policy handles genuine composition changes.
- Keep camera framing separate from Canvas scaling. A narrow landscape viewport may require a larger orthographic size or alternate camera composition to preserve world-space gameplay even when the Canvas itself is correct.
- Use background cover scaling or phone and tablet background variants when one crop cannot preserve the art direction across 16:9 and 4:3.
- Reposition only the controls whose composition genuinely changes at tablet aspect ratios. Do not fork the entire screen prefab when a few region offsets or constraints are sufficient.

## Auto Layout And Dynamic Content

- Remember the allocation order: minimum size, then preferred size, then flexible size. Use `LayoutElement` to state which sibling can consume extra space.
- A Layout Group drives its children. Do not manually edit a driven child position or size and expect it to persist after the next rebuild.
- A ContentSizeFitter drives its own RectTransform and expands around its pivot. Use a top pivot for content that must grow downward and a left pivot for content that must grow rightward.
- Do not put ContentSizeFitter on children whose RectTransforms are already controlled by the parent Layout Group. Disable Child Force Expand and use child layout input instead.
- GridLayoutGroup ignores child minimum, preferred, and flexible dimensions and assigns the configured fixed cell size. Use a different layout or custom controller for variable-sized grid cells.
- Keep layout nesting shallow. Repeated layout invalidation walks the hierarchy; batch model changes, update content, then request one rebuild.

## Images, Text, Scrolling, And Input

- For scalable button and panel frames, follow Sliced Images And Sprite Borders above before using Image Type Sliced. Keep ornamental children non-raycastable.
- Use Sprite Atlas for compatible UI sprites, platform-specific texture overrides, sensible maximum sizes, and no mipmaps for ordinary screen-space UI unless a measured use case needs them.
- Treat large full-screen images separately from small control atlases. Verify memory, compression artifacts, overdraw, and crop behavior on target hardware.
- Before adding a label, inspect representative UI prefabs and scenes rather than inferring the text system from package availability. Preserve the component type on existing labels and use the text component that is most common in the relevant project or screen family. If the project is new and has no established convention, default to `TextMeshProUGUI`.
- Do not opportunistically migrate `UnityEngine.UI.Text` to `TextMeshProUGUI`, or the reverse, while composing unrelated UI. Such a migration can change preferred sizes, wrapping, materials, fallback behavior, animation bindings, and serialized component references and requires separate validation.
- In TMP projects, use font fallback chains for CJK, symbols, and localized glyphs. Keep common glyphs in the primary asset and verify fallback material appearance and draw-call impact.
- Prefer wrapping, truncation, or a known layout expansion policy over broad Auto Size ranges. TMP Auto Size performs repeated layout passes and is unsuitable for frequently changing counters or timers.
- Do not add `Outline`, `Shadow`, or another `BaseMeshEffect` merely because a control looks unfinished. Require an explicit design need or a verified existing project style, prefer the existing shared prefab or TMP material preset when applicable, avoid stacked effects, and verify the extra geometry and overdraw.
- When the reference image or design explicitly shows an outline or another font effect and the project uses `TextMeshProUGUI`, reproduce the visible treatment through the TMP component rather than omitting it or attaching a uGUI mesh effect by habit. Use `outlineColor` and `outlineWidth` for a simple outline; use an existing approved TMP material preset, or a dedicated preset or material instance, for underlay or shadow, glow, face dilation, softness, and other shader effects.
- Treat TMP material scope as part of the edit. Do not modify a shared `fontSharedMaterial` when the effect is local to one label or prefab because every user of that material may change. Reuse a matching project preset when one exists; otherwise create a deliberately scoped preset or instance, preserve the font atlas and fallback chain, and verify the result against the reference at target resolution.
- Prefer a prefab for `TMP_InputField` and other stable controls so hierarchy, references, navigation, styling, localization, and focus behavior are inspectable before Play Mode. Runtime code should instantiate the prefab and supply data and listeners, not recreate its child objects and component wiring.
- Only when procedural construction is explicitly required, treat the first enable of a runtime-created `TMP_InputField` as an initialization boundary. Create and wire its text hierarchy while the root is inactive (or the component is disabled), assign at least `textComponent` and `textViewport` plus `placeholder` when used, then enable it. In affected TMP versions, `OnEnable` creates the cached `Caret` renderer only when `textComponent` is already bound; assigning the property after that first enable does not retroactively create it.
- If a dynamically constructed `TMP_InputField` accepts text but shows no insertion caret, inspect whether a `Caret` / `TMP_SelectionCaret` object was created and whether `textComponent` was assigned before first enable. After wiring the missing references, disable and re-enable the field to run initialization again; then verify focus, blinking caret, selection highlight, placeholder state, and editing in Play Mode.
- For a vertical ScrollRect, top-anchor the Content and set its pivot to the top so growth is predictable. Preserve the normalized position intentionally when refreshing content.
- Use RectMask2D for rectangular viewports. Use Mask only when the clipping shape must follow a Graphic.
- Give touch controls a project-defined minimum hit area even when the visible art is smaller. Use one transparent or visible root Graphic or raycast padding rather than making every child Image a target.
- __INPUT_BACKEND_COMPATIBILITY__
- __BACKGROUND_EXECUTION_GUIDANCE__
- Add listeners once and remove them in the matching lifecycle. Disable interaction while entrance or exit animation makes a control visually unavailable.

## Animation And Prefab Safety

- Animate a popup Container or Visual child while leaving the full-screen scrim stable. This avoids scaling the raycast blocker and avoids fighting layout-driven roots.
- Before replaying an animation, kill or cancel the prior sequence and restore a deterministic base position, scale, alpha, interactable, and blocksRaycasts state.
- Use unscaled time for menu, pause, modal, and loading animations that must continue while gameplay time is zero.
- Preserve existing prefab objects by default. Replacing an asset at the same path can preserve the asset GUID while still changing child or component file IDs, breaking animation bindings, serialized references, Prefab Variants, and Scene overrides.
- Prefer serialized references or stable binding components. Use `Transform.Find` only for a verified stable hierarchy and fail clearly if it is missing; never silently create an alternate hierarchy.
- Use semantic names such as TopBar, ContentViewport, BottomActions, Visual, and Label. Replace ambiguous default names only when doing so will not break bindings, and update references atomically.

## Performance And Validation

- Profile before restructuring. Common uGUI bottlenecks are overdraw, Canvas batch rebuilds, repeated layout rebuilds, raycast candidates, text mesh generation, and excess materials or textures.
- Separate mostly static UI from high-frequency counters, timers, scrolling content, or animations when profiling justifies the extra Canvas. Co-locate elements that change together.
- Disable Raycast Target on decorative Images and TMP text. An active Graphic Raycaster tests eligible Graphics and raycast filters along their hierarchy.
- Avoid hiding large inactive screens only with alpha zero; they can still render or receive input depending on CanvasGroup state. Use the project's hide or pooling policy and measure reopen cost.
- Validate portrait at 16:9, 19.5:9 or 20:9, a cutout phone, and a portrait tablet. Validate landscape at 16:9, ultrawide, 16:10, 4:3, and both cutout sides.
- In every profile, verify full-bleed art, safe interactive content, text overflow and fallback glyphs, scroll bounds, modal input blocking, touch hit areas, selection navigation, animation interruption, and close and reopen state.
- Use `capture_game_view` for static composition, text fit, and before/after comparisons. Use a short `record_game_view` clip for behavior a still image cannot establish, such as popup transitions, scroll inertia, caret blinking, interrupted animations, or repeated close and reopen actions; record only the sequence relevant to the change.
- For a clip, finish compilation, enter Play Mode and wait for MCP recovery, keep the Game tab visible at a fixed resolution, then start recording before performing the interaction. Save `data.recording_id`, pass it to `action=status` or `action=stop`, and wait for `data.ready=true` before reviewing the local MP4. The Unity MCP Workflow skill describes supported Editors and failure handling. If recording or video viewing is unavailable, report that limitation; screenshots and hierarchy readback alone do not prove timing or transition correctness.
- Review intermediate frames as well as the final state: look for clipping or layout jumps, stuck raycast blocking, input leaking through a modal, and interruption or reopen state. Pair the clip with component-state readback and actual input checks; a visual result alone cannot prove event routing. Recording is silent and adds overhead, so it cannot validate audio or replace Profiler and real-device performance checks.
- Use Device Simulator for layout, safe-area, orientation, and basic single-touch checks. It does not simulate target CPU, GPU, memory, rendering backend, native plugins, or multitouch; use representative device builds for performance and final interaction validation.

## Official Unity References

- [Canvas render modes and nesting](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/class-Canvas.html)
- [CanvasScaler API and Match behavior](https://docs.unity.cn/Packages/com.unity.ugui%402.0/api/UnityEngine.UI.CanvasScaler.html)
- [RectTransform](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/class-RectTransform.html) and [multi-resolution UI](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/HOWTO-UIMultiResolution.html)
- [Auto Layout](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/UIAutoLayout.html), [LayoutElement](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-LayoutElement.html), and [ContentSizeFitter](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-ContentSizeFitter.html)
- [ScrollRect](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-ScrollRect.html), [RectMask2D](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-RectMask2D.html), and [Mask](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-Mask.html)
- [Image](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-Image.html), [CanvasGroup](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/class-CanvasGroup.html), and [Selectable navigation](https://docs.unity.cn/Packages/com.unity.ugui%402.0/manual/script-SelectableNavigation.html)
- [Image.Type.Sliced and its border prerequisite](https://docs.unity3d.com/2018.4/Documentation/ScriptReference/UI.Image.Type.Sliced.html), [Sprite.border component order](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Sprite-border.html), and [TextureImporter.spriteBorder](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/TextureImporter-spriteBorder.html)
- [TextMeshPro UI text and Auto Size](https://docs.unity.cn/Packages/com.unity.textmeshpro%403.2/manual/TMPObjectUIText.html) and [fallback fonts](https://docs.unity.cn/Packages/com.unity.textmeshpro%404.0/manual/FontAssetsFallback.html)
- [Screen.safeArea](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Screen-safeArea.html), [relative RectTransform bounds](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/RectTransformUtility.CalculateRelativeRectTransformBounds.html), and [Device Simulator](https://docs.unity3d.com/6000.0/Documentation/Manual/device-simulator-introduction.html)
- [Sprite Atlas](https://docs.unity3d.com/6000.0/Documentation/Manual/sprite/atlas/create-sprite-atlas.html), [platform texture overrides](https://docs.unity3d.com/6000.0/Documentation/Manual/class-TextureImporter-type-specific.html), and [official uGUI optimization guide](https://learn.unity.com/course/introduction-to-ui-in-unity/tutorial/optimizing-unity-ui)

".Replace("__INPUT_BACKEND_COMPATIBILITY__", ProjectSkillReferences.InputBackendCompatibilityGuidance)
                .Replace("__BACKGROUND_EXECUTION_GUIDANCE__", ProjectSkillReferences.BackgroundExecutionGuidance) + BuildReliableUiToolGuidance();
        }


        private static string BuildUiAutomationGuidance()
        {
            return "\n## MCP-First Unity UI Operations\n\n- " + MCPLiteTools.Guidance +
                "\n- For example, search_tools(query=\"get_task\") then call_tool(name=\"get_task\", arguments={\"task_id\":\"<receipt>\"}). If search has no match, respect the allowlist; do not retry the hidden target directly.\n" +
                MCPServerInstructions.UiAutomationGuidance + "\n";
        }

        private static string BuildReliableUiToolGuidance()
        {
            return
@"
## Structured UI Workflows

- Short MCP tasks briefly wait for completion (wait_seconds defaults to 2; zero returns immediately). For longer tasks use `get_task(data.task.task_id, wait_seconds=20, after_revision=<last revision>)`; it waits for completion or a meaningful state change. Honor poll_after_ms on unchanged responses instead of making the model poll every second. wait_complete is not proof of success: inspect native status, errors and ready/complete/restoration fields. A read_timeout carries only the snapshot_at observation. Cancellation of the HTTP wait does not cancel the task. On lost preparation/preview responses recover through kind + the original request_key; do not replay mutations. Recording and Test Runner starts return immediately, as do preparation/preview starts without a recovery key.
- If a project-specific UI check/edit requires `execute_code`, pass a unique request_key and retain its execution task ID. Unkeyed MCP starts return a receipt first; query `get_task(kind=execution, request_key=...)` after a lost response, not the snippet again. Native Unity values remain structured JSON. Check executed, execution_status, serialization_status and result_success independently: a failed serialization/timeout does not undo a prefab save. For large snapshots, use get_task result_format=items with a JSON Pointer/result_path, or text with the returned next_offset; keep the original SHA256. Never hide missing results behind ToString, truncate evidence silently, or infer that ~345 KB alone caused a timeout. Cancel can stop preparation, not synchronous Unity code; cleanup removes only the owned result, not project changes or retry protection.
- Inspect before modifying: use `find_game_objects` with component/property filters and projections, `inspect_ui_sprites` for Image/effective Sprite/importer/border/local-ID associations, and `find_project_types` for exact type and assembly names. Check ambiguity, partial errors, scan completeness and pagination; an incomplete scan is not proof of absence. Component setters distinguish live in-memory readback from saved/reimported prefab values.
- Run `audit_ui` on relevant live roots or saved prefabs/scenes; small scans can finish in one call, otherwise read status and finding pages through `get_task`. It checks missing borders, missing/required references, transparent raycast blockers, text/clipping and layout conflicts without fixing or saving assets. Review measured evidence and contextual warnings; suppress intentional exceptions only with an explicit project reason. Do not invent border values or infer design fidelity from a clean audit.
- Before creating new UI, read `get_ui_defaults`. `create_project_ui` can reuse templates and retain their prefab connection, label bindings, font/material and authored geometry. Explicit overrides take precedence; existing template component types are not converted. `configure_ui_defaults` changes project-scoped authoring preferences, so use it only when that shared convention is intended. Tied/incomplete convention scans or missing TMP resources require a deliberate choice/action, never a silent legacy fallback. This is Edit Mode authoring: save the intended scene/prefab explicitly and preserve existing UI when revising it.
- When preview management is exposed (Full by default), use `start_ui_preview_session` with verified prefab_paths and/or a project scene_template, optionally enter_play_mode and target width/height. It needs saved clean original scenes and no open Prefab Stage; do not save/discard unrelated user work merely to satisfy this precondition. Retain session_id and data.task.task_id; use `get_task` until ready. Business data and initialization remain project-specific; entering the scene may run lifecycle code.
- End the matching session with `end_ui_preview_session`, then inspect scenes_restored, view_restored, selection_restored, assets_cleaned and warnings. Do not claim full restoration from a success envelope. Changed scene setup, dirty preview or modified temporary scene requires inspection; discard_preview_changes applies only to the owned preview scene and must reflect an intended discard. Network/save-game effects and source asset edits are not rolled back. Preserve user-created files and changed window choices; report recovery still needed.
- Use screenshot `geometry`, not an unrelated `Screen` size: render size and returned image size can differ. Pass coordinate_space=image_pixels, origin=top_left and a fresh capture_id to click/drag/scroll or `raycast_at_point` when measuring a screenshot. `get_object_screen_bounds` and `get_visual_coordinates` share the mapping. Expired IDs or changed mode/view/scene/camera viewport/render dimensions require a fresh capture, not clamping or guessing. Geometry validity does not prove animated content stayed unchanged.
- Before clicking an overlapping or risky control, verify `raycast_at_point` mapping_valid and the intended click_receiver.object_id, then pass it as target_id to `simulate_mouse_click` with input_route=ui_eventsystem. On UI_COORDINATE_MISMATCH or a different receiver, inspect the same-frame probe, masks and overlays; never guess a scale or fall through to direct_button or physics. A direct callback is not a pointer click; verify the resulting UI separately.

";
        }

        // Keep the recording lifecycle identical in Cursor rules and standard SKILL.md documents.
        private static string BuildGameViewRecordingGuidance()
        {
            return
@"
## Game View Recording

Use `capture_game_view` for static layout or a single visual state. Use `record_game_view` when the task needs evidence over time, such as animation, transitions, or a reproducible interaction sequence; do not record every routine UI edit.

1. Prepare. Use `prepare_editor` targeting play (or a ready preview session) and verify current readiness. Recording requires a graphics-enabled macOS or Windows Unity Editor with a visible, rendering Game tab. Keep that tab visible and its resolution unchanged throughout capture; hiding it or resizing the source can fail the recording. The MP4 includes overlay UI but no audio.
2. Start a short, bounded clip before performing the relevant actions. For example, call `record_game_view` with:

   ```json
   {""action"":""start"",""duration_seconds"":10,""fps"":15,""max_dimension"":1280}
   ```

   Save `data.recording_id` from the response, then perform the interaction. Start returns immediately; recording stops automatically at the duration limit. These are the default settings; accepted ranges are 1-120 seconds, 1-60 fps, and a 128-1920 pixel maximum edge. Aspect ratio is preserved without upscaling. Prefer a shorter clip or lower sampling rate/resolution if capture overhead is disruptive.
3. After performing the interactions, use `get_task` with the returned data.task.task_id for bounded status waits. To finish early, use `record_game_view` with `{""action"":""stop"",""recording_id"":""<returned id>""}`, then query the matching task if finalization is still pending. Legacy action=status remains compatible. Always pass the saved ID so a stale request cannot inspect or stop a newer recording. If another recording is already active, report it rather than stopping someone else's capture.
4. Check the receipt, not just `success`. While `data.status` is `recording` or `stopping`, the file is not ready. Read the MP4 only when `data.ready=true`; a `success=true` status query can still describe a failed recording. Stop polling on terminal `completed`, `interrupted`, or `failed` status and inspect `error`, `stop_reason`, and the actual captured extent (`frame_count`, `elapsed_seconds`, `last_frame_seconds`). Leaving Play Mode or reloading scripts finalizes early; recover the receipt after reload and treat any usable partial clip as partial evidence, not a complete test.
5. Review the actual file at `data.path`, under `<UnityProject>/Library/FunplayMcp/Recordings/`. MCP returns a local-file receipt, not video bytes or base64; the client must have access to that filesystem and a video viewer. A remote MCP connection alone does not provide file access. If video viewing is unavailable, inspect extracted frames when supported and state their limits, or report that the clip was saved but not reviewed. Do not claim to have watched an inaccessible clip or upload project footage without authorization.

- Report reproduction steps, clip path, observed result, and interruptions or unverified portions. Combine visual evidence with Unity state readback and console checks.
- Use `mark_recording` when exposed (Full by default) for named before/after project actions. Click, drag and `simulate_ui_scroll` tools record automatic markers in Core; a marker identifies dispatch, not proof that the intended behavior succeeded.
- Once ready, use `extract_recording_frames` with recording_id and 1..16 timestamps; if still pending use `get_task`, then inspect images with `get_recording_frame`. Check requested_seconds, actual_seconds and delta_seconds: it selects the first decoded frame at or after the request, not an exact-time guarantee. Markers after last_frame_seconds have no captured frame. Historical frame geometry is not valid for live input.
- Frame extraction can be cancelled; cleanup deletes only that job's generated PNGs, never the video. Preserve needed evidence before cleanup. Native decoder support depends on Unity version; interrupted/failed extraction and partial clips are not complete verification. Sparse frames cannot establish motion or timing between samples.
- Capture is best-effort with real elapsed timestamps, not guaranteed target-fps sampling. Use it for visual behavior, not frame-accurate performance measurement; use Profiler and device tests for performance.
- If the tool, platform, or rendering prerequisites are unavailable, report the limitation and use screenshots or state checks only for what they can establish. Do not loop on terminal failures or install recording dependencies merely to bypass the limitation.

";
        }

        private static string BuildUnityMcpWorkflowSkillDocument(SkillDefinition skill, SkillPlatform platform)
        {
            var header =
$@"---
name: funplay-{skill.Id}
description: {skill.Description}
---
{ManagedMarker}
{BuildSkillVersionMarker(skill)}

# {skill.Title}

{skill.WhenToUse}
{BuildUiAutomationGuidance()}
";

            var body =
@"
## Operating Loop

1. Establish context.
   - Confirm the Unity project root and active scene.
   - Check that Unity MCP is reachable before assuming Editor state.
   - Inspect hierarchy, prefab paths, selected objects, and relevant component references through MCP.
   - If the user names an object, treat the name as a hint and verify the real Unity object path before editing.
2. Choose the edit surface.
   - Edit source files with normal repo tools, then trigger Unity recompilation.
   - Edit scene objects through Unity APIs, mark the scene dirty, and save the scene.
   - Edit prefab fields with `set_prefab_property(ies)` when available. Use `PrefabUtility.LoadPrefabContents`, `SaveAsPrefabAsset`, and `UnloadPrefabContents` for structural changes.
   - Unless the user explicitly requests a full rebuild, preserve the existing hierarchy when editing UI or GameObject prefabs and modify only the required objects, components, and serialized fields; do not recreate the entire prefab.
   - Edit ScriptableObject assets through `SerializedObject`, `EditorUtility.SetDirty`, and `AssetDatabase.SaveAssetIfDirty` / `SaveAssets`.
   - Never patch `.unity`, `.prefab`, or `.asset` YAML with shell text tools.
   - If the user is looking at an open scene instance, update the visible scene instance as well as the prefab asset when appropriate.
3. Execute changes.
   - Prefer structured query/edit/audit tools for supported work. Use a guarded `execute_code` batch only for project-specific gaps, after resolving full type names and assemblies when needed.
   - Use null guards for every object, component, asset, and path lookup.
   - Return explicit missing-path/object/component messages that include the expected path and the scene or prefab searched.
   - Return concise before/after values from snippets.
   - Save only the assets or scenes intentionally modified.
   - Do not run self-healing fallback loops; if a reference, path, package, or tool is missing, report it once and stop or skip that item.
4. Validate.
   - Read back the changed objects through MCP.
   - For code or resource edits, use `prepare_editor` and poll its durable operation ID to verified readiness in the intended mode, then inspect compilation errors and console errors.
   - For runtime behavior, enter Play Mode or inspect live objects when needed.
   - If MCP is unreachable, do not claim scene, prefab, asset, or runtime verification.
   - Report exactly what was verified and what still requires device, store, network, or manual validation.

## Unity Serialized Asset Safety

- Do not use shell text tools, scripts, or patches to modify `.unity`, `.prefab`, or `.asset` files. These are Unity-owned serialized assets; changing them outside Unity can corrupt file IDs, prefab overrides, references, import state, or scene dirtiness.
- Shell tools may inspect or locate serialized Unity assets, but scene, prefab, and ScriptableObject modifications must go through Unity MCP tools or Editor APIs.
- For scenes, modify live objects through Unity APIs, mark only the touched scene dirty, and save that scene.
- For prefabs, use Prefab Mode tools or `PrefabUtility.LoadPrefabContents` / `SaveAsPrefabAsset` / `UnloadPrefabContents`.
- For ScriptableObjects or other `.asset` files, load the asset with `AssetDatabase`, modify serialized properties through `SerializedObject` when possible, mark that asset dirty, and save only that asset.
- If Unity readback and raw file text disagree, trust Unity readback and investigate the asset path instead of hand-editing YAML.

## Tool Exposure

- With default `core` exposure, prefer structured inspection/editing, audits, durable preparation, unified task reads, project-aware UI creation and visual evidence. `execute_code` remains a fallback for project-specific gaps.
- `full` retains legacy status and compile/Play tools, history, project-default configuration, preview management, explicit recording markers and specialized diagnostics. Check exposure before choosing those workflows; do not silently widen a custom list.
- Use `get_tool_capabilities` to distinguish implemented/enabled/exposed tools. Respect customized allowlists; report missing exposure rather than claiming an implementation does not exist.

## MCP Call Pattern

If native MCP tools are not directly available, probe the local HTTP endpoint. The port is
per project, so read it from the Funplay MCP Server window (it is also the port in the
configured client entry) instead of assuming a fixed one:

```bash
PORT=24312 # replace with the port shown in the Funplay MCP Server window
curl -sS -m 1 -X POST http://127.0.0.1:$PORT/mcp \
  -H 'Content-Type: application/json' \
  -d '{""jsonrpc"":""2.0"",""id"":1,""method"":""tools/list""}'
```

For multi-line `execute_code` calls over curl, generate JSON with a real encoder instead of hand-escaping C#: Set FUNPLAY_REQUEST_KEY once to the complete key for this logical operation.

```bash
node - <<'NODE'
const code = String.raw`
using UnityEngine;

public class InspectSomething
{
    public static string Run()
    {
        var obj = GameObject.Find(""PracticeInGameUiRoot"");
        return obj != null ? obj.name : ""not found"";
    }
}
`;
const request_key = process.env.FUNPLAY_REQUEST_KEY;
if (!request_key) throw new Error(""Missing FUNPLAY_REQUEST_KEY"");
const payload = {
  jsonrpc: ""2.0"",
  id: 1,
  method: ""tools/call"",
  params: { name: ""execute_code"", arguments: { code, request_key } }
};
process.stdout.write(JSON.stringify(payload));
NODE
```

## Recommended `execute_code` Template

For non-trivial snippets, prefer `IFunplayCommand` over the legacy `public static string Run()` template. `execute_code` auto-adds `using Funplay.Editor.Tools.Scripting;` when `IFunplayCommand` is used, but include it explicitly in generated snippets for readability:

```csharp
using Funplay.Editor.Tools.Scripting;
using UnityEngine;

public class CommandScript : IFunplayCommand
{
    public void Execute(ExecutionContext ctx)
    {
        var root = GameObject.Find(""PracticeInGameUiRoot"");
        if (root == null)
        {
            ctx.LogWarning(""PracticeInGameUiRoot not found"");
            ctx.ReturnValue = ""missing root"";
            return;
        }

        ctx.RegisterObjectModification(root);
        ctx.Log(""Found {0}, active={1}"", root.name, root.activeInHierarchy);
        ctx.ReturnValue = new
        {
            name = root.name,
            active = root.activeInHierarchy
        };
    }
}
```

Use `ctx.RegisterObjectCreation(obj)`, `ctx.RegisterObjectModification(obj)`, and `ctx.DestroyObject(obj)` instead of direct Undo calls when possible. Use `ctx.Log`, `ctx.LogWarning`, and `ctx.LogError` for output returned in the MCP response without polluting the Unity Console.

## Unity C# Patterns

Add explicit `using` directives or use fully qualified types for project code. `execute_code` does not auto-inject project namespaces by default:

```csharp
var root = UnityEngine.GameObject.Find(""PracticeInGameUiRoot"");
var rect = root.GetComponent<UnityEngine.RectTransform>();
```

Use Unity null semantics for `UnityEngine.Object` references:

```csharp
if (image == null)
{
    return ""Image missing"";
}
```

Do not use `??=` to lazily resolve or rebind `UnityEngine.Object` references. Unity's destroyed or unbound serialized references can be fake-null: `field == null` returns true through Unity's overloaded operator, while C# `??=` can still treat the managed wrapper as non-null and skip the fallback assignment. Use an explicit Unity-null check instead:

```csharp
if (_hud == null)
{
    _hud = GetComponentInChildren<MyHud>(true);
}
```

For prefab edits:

```csharp
var path = ""Assets/MyGame/UI/Prefabs/PF_PracticeInGameUiRoot.prefab"";
var prefab = UnityEditor.PrefabUtility.LoadPrefabContents(path);
try
{
    var target = prefab.transform.Find(""SafeArea/SwingCancelZone"");
    if (target == null)
    {
        return ""SwingCancelZone not found in prefab"";
    }

    var rect = target.GetComponent<UnityEngine.RectTransform>();
    var before = rect.anchoredPosition;
    rect.anchoredPosition = new UnityEngine.Vector2(-76f, 448f);

    UnityEditor.EditorUtility.SetDirty(rect);
    UnityEditor.PrefabUtility.SaveAsPrefabAsset(prefab, path);
    UnityEditor.AssetDatabase.SaveAssets();
    return ""Prefab saved: pos "" + before + "" -> "" + rect.anchoredPosition;
}
finally
{
    UnityEditor.PrefabUtility.UnloadPrefabContents(prefab);
}
```

For scene edits:

```csharp
var obj = UnityEngine.GameObject.Find(""PracticeInGameUiRoot/SafeArea/SwingCancelZone"");
if (obj == null)
{
    return ""Scene object not found"";
}

var rect = obj.GetComponent<UnityEngine.RectTransform>();
var before = rect.sizeDelta;
UnityEditor.Undo.RecordObject(rect, ""Update cancel zone"");
rect.sizeDelta = new UnityEngine.Vector2(220f, 116f);
UnityEditor.EditorUtility.SetDirty(rect);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(obj.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(obj.scene);
return ""Scene saved: size "" + before + "" -> "" + rect.sizeDelta;
```

## Recompile And Reload

After external C# or asset file edits:

1. Call `prepare_editor` with target=edit or play, refresh_assets=true and a unique request_key.
2. Retain data.task.task_id and use `get_task` with bounded waiting and the last revision. If HTTP drops during reload, reconnect and repeat the status read with that handle or kind=editor and the original request_key.
3. Continue only when operation.status=ready, current_editor.ready=true and current_editor.is_playing matches the intended mode.
4. Stop on failed/cancelled/interrupted status; inspect compiler errors, phase history, deadline and current state before deciding the next action.
5. Check console/runtime initialization separately. Preparation does not prove business logic, visual fidelity or event routing.

Do not replay an interrupted arbitrary mutation. Its outcome is unknown until exact object/asset readback establishes what executed.

If durable preparation is unavailable in an older/customized configuration, use the legacy exit/request_recompile/wait/error-check/enter sequence and explicitly read back state after reconnection. `get_reload_recovery_status` is historical information, not a readiness flag.

## Verification Checklist

Use structured component/property readback that returns exact values and persistence state. Resolve all candidates with `find_game_objects`, choose the verified ID, and query `get_component_properties`; never select the first duplicate name. Only use a guarded readback snippet when the structured API cannot express the project-specific check.

For UI work, verify prefab or scene hierarchy, sprite references, anchors, sorting order, active state, text fit, and button listeners. A populated `Content` hierarchy does not prove the user can see the UI.

For gameplay or network work, verify object identity, ownership, live instance existence, transform values, animation state, visibility, and whether client-side filters are discarding valid data.

## Failure Handling

- If MCP is unreachable, say so and fall back only to safe filesystem inspection or code edits. Do not claim scene, prefab, or runtime verification without Unity readback.
- If an object lookup fails, inspect hierarchy and prefab contents instead of inventing a path.
- If multiple matching objects exist, print their paths and choose the one matching the user-visible UI or current scene.
- If a reference, package, tool, or path is missing, return one clear error and stop or skip that item. Do not loop through guessed fallback paths, create replacement objects silently, or report success after a best-effort fallback.
- If compile errors appear after a change, fix them before Play Mode validation.
- When Unity and text files disagree for serialized scene or prefab state, trust Unity readback and inspect the asset path.
";

            var footer =
$@"
## Metadata

- Original skill id: `{skill.Id}`
- Skill version: `{skill.Version}`
- Platform: `{platform.ToString().ToLowerInvariant()}`
- Source repository: `https://github.com/FunplayAI/funplay-unity-mcp`
";

            return header + BuildProjectCompatibilityRouting() +
                ProjectSkillReferences.InputBackendCompatibilityGuidance + "\n\n" +
                ProjectSkillReferences.BackgroundExecutionGuidance + "\n" + body +
                BuildReliableUiToolGuidance() + BuildGameViewRecordingGuidance() + footer;
        }

        private static ProjectSkillsManifest CreateDefaultManifest()
        {
            return new ProjectSkillsManifest
            {
                platforms = new List<string>(),
                optionalSkills = new List<string>()
            };
        }

        private static ProjectSkillsManifest NormalizeManifest(ProjectSkillsManifest manifest)
        {
            manifest ??= CreateDefaultManifest();
            manifest.platforms ??= new List<string>();
            manifest.optionalSkills ??= new List<string>();
            manifest.skillVersions ??= new List<SkillVersionEntry>();

            manifest.platforms = manifest.platforms
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim().ToLowerInvariant())
                .Where(value => SupportedPlatforms.Contains(value, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var optionalIds = new HashSet<string>(
                GetOptionalSkills().Select(skill => skill.Id),
                StringComparer.OrdinalIgnoreCase);

            manifest.optionalSkills = manifest.optionalSkills
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Where(value => optionalIds.Contains(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var installedIds = new HashSet<string>(
                GetInstalledSkills(manifest).Select(skill => skill.Id),
                StringComparer.OrdinalIgnoreCase);

            manifest.skillVersions = manifest.skillVersions
                .Where(entry => entry != null &&
                                !string.IsNullOrWhiteSpace(entry.id) &&
                                !string.IsNullOrWhiteSpace(entry.version) &&
                                installedIds.Contains(entry.id))
                .GroupBy(entry => entry.id.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var first = group.First();
                    return new SkillVersionEntry { id = group.Key, version = first.version.Trim() };
                })
                .OrderBy(entry => entry.id, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return manifest;
        }

        internal enum SkillPlatform
        {
            Codex,
            Claude,
            Cursor,
            OpenCode,
            Dsh,
            Antigravity,
            Agents,
            Vscode,
            Trae,
            Kiro,
            Kimi,
            Qoder,
            CodeBuddy,
            Trae_Cli
        }

        [Serializable]
        internal sealed class ProjectSkillsManifest
        {
            public List<string> platforms = new List<string>();
            public List<string> optionalSkills = new List<string>();
            public List<SkillVersionEntry> skillVersions = new List<SkillVersionEntry>();
        }

        [Serializable]
        internal sealed class SkillVersionEntry
        {
            public string id;
            public string version;
        }

        internal sealed class SkillDefinition
        {
            public SkillDefinition(string id, string version, string title, string description, bool isBuiltIn, string whenToUse, IReadOnlyList<string> rules)
            {
                Id = id;
                Version = version;
                Title = title;
                Description = description;
                IsBuiltIn = isBuiltIn;
                WhenToUse = whenToUse;
                Rules = rules ?? Array.Empty<string>();
            }

            public string Id { get; }
            public string Version { get; }
            public string Title { get; }
            public string Description { get; }
            public bool IsBuiltIn { get; }
            public string WhenToUse { get; }
            public IReadOnlyList<string> Rules { get; }
        }

        private sealed class ExpectedSkillVersionFile
        {
            public ExpectedSkillVersionFile(string path, string skillId, string expectedVersion, string expectedMarker)
            {
                Path = path;
                SkillId = skillId;
                ExpectedVersion = expectedVersion;
                ExpectedMarker = expectedMarker;
            }

            public string Path { get; }
            public string SkillId { get; }
            public string ExpectedVersion { get; }
            public string ExpectedMarker { get; }
        }

        internal sealed class ProjectSkillsUpgradeStatus
        {
            public ProjectSkillsUpgradeStatus(IReadOnlyList<SkillFileVersionStatus> files)
            {
                Files = files ?? Array.Empty<SkillFileVersionStatus>();
                HasUpdates = Files.Any(file => file.RequiresUpgrade);
            }

            public IReadOnlyList<SkillFileVersionStatus> Files { get; }
            public bool HasUpdates { get; }
        }

        internal sealed class SkillFileVersionStatus
        {
            public SkillFileVersionStatus(
                string path,
                string skillId,
                string expectedVersion,
                string installedVersion,
                bool missing,
                bool unmanaged,
                bool requiresUpgrade)
            {
                Path = path;
                SkillId = skillId;
                ExpectedVersion = expectedVersion;
                InstalledVersion = installedVersion;
                Missing = missing;
                Unmanaged = unmanaged;
                RequiresUpgrade = requiresUpgrade;
            }

            public string Path { get; }
            public string SkillId { get; }
            public string ExpectedVersion { get; }
            public string InstalledVersion { get; }
            public bool Missing { get; }
            public bool Unmanaged { get; }
            public bool RequiresUpgrade { get; }
        }
    }
}
