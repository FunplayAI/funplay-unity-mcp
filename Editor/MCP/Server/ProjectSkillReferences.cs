// Copyright (C) Funplay. Licensed under MIT.

using System;
using System.Collections.Generic;

namespace Funplay.Editor.MCP.Server
{
    // Independently authored Funplay guidance, informed by the pinned official sources below.
    // No Unity Companion License skill prose, scripts or assets are redistributed here.
    internal static class ProjectSkillReferences
    {
        internal const string OfficialPluginRevision = "cf6b2da24e424b0a60d560a57f39f676cb6f79f3";
        private const string OfficialSource =
            "https://github.com/Unity-Technologies/unity-agent-plugin/tree/" + OfficialPluginRevision + "/skills/";

        internal const string InputBackendCompatibilityGuidance =
            "For legacy-input-only projects that need New Input System click/drag simulation, recommend `Active Input Handling = Both` after compatibility checks and user approval. Do not silently change input settings; `Both` does not make legacy `UnityEngine.Input` receive synthetic input. Read the workflow's execution-trust reference for setup and verification.";

        internal const string BackgroundExecutionGuidance =
            "For background Play Mode verification, recommend enabling `Player > Run In Background` with user approval. Also check Input System background/focus policies: advancing frames and accepting input are separate requirements. Read the workflow's execution-trust reference; do not silently change persistent settings.";

        private static readonly IReadOnlyDictionary<string, string> Workflow = new Dictionary<string, string>
        {
            ["references/unity-mcp-workflow/execution-trust.md"] =
@"# Execution Trust And Faithful Verification

Read this for execution-journal recovery, source-backed restoration, risky serialized-reference edits, real input validation, stalled Play Mode or continued work across reloads. This does not authorize changing another project's state, widening exposure, installing dependencies or synthesizing application-ready flags.

## Identity and recovery

Independently match initialize.funplay.context.project_path/project_id to the user's intended project before any mutation. A friendly endpoint name, an open socket or an old screenshot is not proof of identity. Prefer generated project-scoped URLs; legacy URLs require expected_context for writes. Keep project/session/reload identity on evidence and reject stale instance/capture receipts. Context is a misrouting guard, not authentication.

Use the current tools/list and exposed get_tool_capabilities. Distinguish implemented, enabled, exposed and runtime-available backends. Recover prepare_editor/get_task using the original task ID or request_key; honor bounded waits and backoff. Never replay an interrupted arbitrary edit just because the response was lost. If a recovery tool is unavailable, use the exposed exact-state reader or report the blocker, not a guessed hidden route.

## Acceptance layers

Report compilation/import, resource provenance, configured components, API/event dispatch, actual input edges, actual rendered output and end-to-end application behavior separately. Editor ready means import/compile/mode readiness only. Require multiple actual PlayerLoop frame/clock samples; advancing wall time or encoded video frames does not prove gameplay Update advanced. Inspect pause, timeScale, focus and runInBackground without changing them through a status read.

Select strict input_route when fidelity matters. UI EventSystem dispatch, direct Button.onClick and physics messages are distinct test paths, not legacy UnityEngine.Input injection. Unsupported legacy polling must be reported. New Input System synthetic input must show Down/Held/Up on distinct real PlayerLoop frames; even those edges do not prove the application's handler accepted the action. Never patch gameplay input or fabricate focus/SDK-ready/outcome state to make a test pass.

For sensitive UI clicks inspect raycast_at_point and match the intended click_receiver.object_id before supplying target_id. Treat UI_COORDINATE_MISMATCH as a stop: compare the probe's Screen, render and overlay sizes, wait for a stable Game View and recapture. Never rescale by guesswork or bypass a blocker by invoking a callback.

## Recoverable C# execution and result delivery

Use specialized tools first. When a project-specific gap needs execute_code, give that logical operation a unique request_key and retain data.task.task_id (execution:<id>). Admission durably records an ID before scheduling Unity code. A keyed short job can return its result within wait_seconds (default 2, 0..30); unkeyed MCP starts return the receipt first. The snippet still runs on Unity's main thread, never a pool thread. Cached execution status can be read while that thread is busy.

After a lost response use get_task(kind=execution, request_key=<original>) or the original task ID. Identical retained keys do not run again; changed code/settings/context conflict. Reload/restart never replays arbitrary code: interrupted preparation reports not_executed, an interrupted body reports outcome_unknown, and confirmed return remains returned even if delivery was interrupted. Revalidate current project/process context and read the actual saved asset/object state before deciding on a NEW operation. A journal receipt is not a business transaction, global actor lock, rollback or power-loss exactly-once guarantee. Do not delete Library/journal files to bypass protection. replay_execute_code explicitly starts a new logical operation, not recovery.

Separate result_success, execution_status/executed, serialization_status and the success of the status query. Vector/Color/Quaternion and other supported Unity values are emitted as finite field-only JSON; Unity object references are bounded identities, not recursive scene graphs. Cycles, excessive depth/non-finite values or output over 8 MiB return explicit RESULT_SERIALIZATION_FAILED/RESULT_TOO_LARGE with execution/recovery metadata. The operation may already have saved a prefab. Never replace failed output with ToString or repeat the write to recover missing data.

Results over 16 KiB become immutable SHA256 snapshots. Read get_task(result_format=items, result_path=/data/returnValue/rows, offset=0, limit=100), then use result_page.next_offset. Paths are JSON Pointers, not C# expressions/JSONPath. An oversized single item requires a narrower pointer or result_format=text; text offsets are UTF-16 code units, so always use next_offset to avoid splitting surrogate pairs. Each content page is capped at 16 KiB. Verify the same result SHA256 across pages; changed/missing files are errors, not permission to regenerate by replaying. Summary reads disclose whether the hash was checked; expired or evicted data is not available indefinitely.

Storage is project-local Library/FunplayMcp/Executions: 32 MiB payload quota, 128 receipts and 24-hour result retention. For each new logical execution prefer request_key_prefix from get_editor_state or a recent receipt + a unique suffix (128 characters total max). Plain keys still work. The 4096-key window rolls automatically (16384 in previously expanded projects); a full window is normal. Keep the entire original key for recovery, even if the prefix changes. EXECUTION_RECEIPT_EXPIRED is not permission to retry: verify the effect in Unity. Never delete the journal or key blocks. Writes/explicit cleanup perform retention work; read-only get_task never deletes, cancels, forgets keys or changes Unity state. An evicted receipt's key remains protected. execute_code(action=cleanup, task_id=...) removes only an unchanged owned terminal result; it does not undo Unity edits. Full-only action=forget plus confirm_forget=true deliberately removes retry protection and can allow another execution; never do this automatically to recover an error. A changed cached file is preserved for review.

For EXECUTION_JOURNAL_UNAVAILABLE, retain the original ID/key, journal and result files. Inspect journal_diagnostic.integrity_reason when present: FILE_CHANGED differs from FILE_SIZE_LIMIT and FILE_MISSING. The stage, file role, I/O operation, HRESULT and attempt count help distinguish persistence from output serialization; a serializing phase does not imply rollback. After access errors are resolved, or for a compatible rewrite, an authorized Full operator may call execute_code(action=recover_journal) without code/task_id/request_key. It can reconcile a valid changed snapshot (adopted_external_journal=true) without deleting snapshots, dropping protection or replaying code. An active execution, missing/invalid history, conflicting receipt/key evidence or capacity excess stays blocked. If it fails, report the reason and preserve the current receipts; do not loop recovery, clear Library, change JSON defaults, restart to bypass a conflict, forget keys or widen exposure.

Distinguish response wait (wait_seconds), cooperative preparation budget (timeout_seconds, 5..900), and transport deadlines (direct HTTP 60 seconds, broker/client 300 seconds, wrapper default 120 seconds/configurable). Ending a wait/disconnecting is not cancellation. Explicit action=cancel works only before user code begins; synchronous Unity calls cannot be force-stopped, and an over-budget completed write is still a completed write. Use phase timings/UTF8 byte counts and current Editor evidence to diagnose latency, not payload size alone. Optional get_task(include_diagnostics=true) for execution/input exposes bounded stage/type/method identities, without raw source paths, arguments or unsanitized stack text. Keep device ownership and cleanup_verified/cleanup_pending separate from input delivery or application acceptance.

## Legacy input projects and simulation

- Inspect the installed `com.unity.inputsystem` package, active backends, actual input consumer and EventSystem module before recommending a change. An ordinary uGUI click via `simulate_mouse_click(input_route=ui_eventsystem)` may already work without changing backends; use it when handler dispatch is the intended test.
- If a legacy-input-only project needs `simulate_mouse_click(input_route=new_input_system)` or `simulate_mouse_drag`, recommend **Both** rather than disabling legacy support. With user approval, use `Edit > Project Settings > Player > Active Input Handling = Both` and ensure a compatible Input System package is installed. Preserve unsaved work before the required Editor restart; reconnect MCP, reverify project/process identity, and wait for package/import/compile readiness before retesting. Installing dependencies, changing settings and restarting are not authorized merely by asking to inspect UI.
- Both enables two backends, not a bridge between them. Synthetic New Input System devices do not feed `UnityEngine.Input.GetMouseButton*`, `GetTouch` or legacy-only third-party input. Preserve the existing EventSystem/module and bindings; do not automatically replace `StandaloneInputModule`, stack active UI input modules, re-pair `PlayerInput` or migrate gameplay code. Verify that the intended New Input System consumer accepts the device, that Dynamic updates and real PlayerLoop frames advance, and that focus policies allow input. Report an unsupported legacy polling test rather than claiming that Both fixes it.

See [Unity Input System installation and backend activation](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.7/manual/Installation.html); check the installed Unity/package version before applying setup instructions.

## Background execution and input

- When verification needs the Unity game to continue while another application is foreground, recommend `Edit > Project Settings > Player > Run In Background`, where available for the installed version/platform. Enabling this persistent default (`PlayerSettings.runInBackground`) requires user approval; inspect the runtime `Application.runInBackground` separately because game code can override it. This is not a guarantee of mobile background execution.
- Do not diagnose an unfocused Editor from that checkbox alone: Unity's Input System documentation treats background execution as already enabled in the Editor. Verify real PlayerLoop frame progression, pause state and the actual device/consumer. Inspect `Input System Package > Background Behavior` and `Play Mode Input Behavior`: devices may still be reset, disabled or routed away from Game View when focus is lost. Changing these policies can affect normal game/Editor input; do not automatically set Ignore Focus or route every device to Game View. A running loop does not prove a click/drag reached the application.
- Distinguish a permanent project preference from an explicitly authorized temporary test. When exposed, `verification_scope(allow_background=true)` can own a temporary runtime flag; end that scope and inspect cleanup/restoration instead of leaving a test-only override behind. It does not change Input System focus policies. Status reads must never enable background execution, steal focus or unpause the game.

See [PlayerSettings.runInBackground](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/PlayerSettings-runInBackground.html), [Application.runInBackground and platform limits](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Application-runInBackground.html), and [Input System background/focus settings](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.7/manual/Settings.html#background-behavior).

## Owned verification and resources

Use the actual authored scene and real camera. When exposed, verification_scope manages explicitly enrolled jobs and an explicitly requested temporary background flag, with a bounded deadline and compare-before-restore cleanup. End explicitly; inspect cleanup_pending and native job status. A read-only get_task never cleans, cancels, restores or clears dirty state. A scope does not roll back business data, network effects, arbitrary callbacks or user scene edits. Stop actual producers before taking final state; do not clear flags to simulate disposal.

For unresolved serialized references, distinguish missing scripts from unresolved GUID/fileID slots. Before a selective asset write, capture the exact file hash and persistent IDs. Prefer patch_serialized_reference for one ObjectReference change when available: disposable-copy preflight, untouched PPtr comparison and post-import readback must pass before accepting a live save. Ambiguous/unsupported serialization must fail closed. Exact-byte recovery cannot undo arbitrary serialization callback side effects; inspect rollback_verified, backup_path and cleanup_pending. Never text-patch Unity YAML to repair a live graph.

For visual defects, inspect_render_bindings traces the real runtime instance/prefab override through shared material slots, particle trails, shaders and textures plus camera/canvas/mask context. Do not instantiate Renderer.material during inspection. Shader.isSupported and a fixture overlay are not rendered acceptance. Work in coherent code/resource/render batches, preserve original correct assets, and compare the actual scene output after each batch.

## Evidence and continuation

Review finalized videos with their real presentation timestamps, geometry and source hash. If Unity's decoder is unavailable, use already-installed ffmpeg only with explicit external-decoder opt-in; do not install software or change Play state just to decode. Extracted historical frames cannot be used as current click captures.

Retain completed extraction receipts before the eight-job detail cache rotates. Scope end uses separate settlement evidence. For a legacy cleanup_pending scope only, verification_scope(action=recover_frames, verification_id=..., completed_extraction_json=...) can verify the original completed job's data object against its PNG hashes. Then retry end and inspect cleanup_pending. Missing evidence or FRAME_JOB_NOT_FOUND alone never proves settlement; do not invent receipts, delete video or rerun an extraction to clear a lease.

When exposed, save_verification_evidence/read_verification_evidence reuse static inventories only after file/meta/import-dependency/configuration hashes match. Checkpoints record caller-authored next steps, blockers and unverified layers, not independently verified acceptance. Always refresh runtime/frame/input/application observations. A changed input or incomplete scan invalidates the relevant claim; do not rescan unrelated unchanged resources merely to restate old evidence.

A confirmed blocking native Unity modal that MCP cannot handle may use computer use for that modal only. Explain the blocker first; preserve save/discard/overwrite/install/security authorization boundaries. Then return to MCP, recheck identity/state and read back the interrupted operation. A temporary disconnection alone is not a reason to switch methods.

## Source boundaries

Original Funplay guidance derived from local restoration evidence and public Unity API behavior. Official plugin compatibility provenance remains pinned at __REVISION__; no third-party skill prose or scripts are copied.
".Replace("__REVISION__", OfficialPluginRevision),
            ["references/unity-mcp-workflow/project-compatibility.md"] =
@"# Project Compatibility And Package Readiness

Read this for package installation, unresolved namespaces, version-dependent APIs or project setup. It does not authorize installing packages or changing project settings outside the user's task.

## Establish the actual environment

- Read `ProjectSettings/ProjectVersion.txt`, requested dependencies in `Packages/manifest.json`, and resolved dependencies in `Packages/packages-lock.json`. These describe different stages; a lock-file entry alone does not prove the assembly is loaded in the connected Editor.
- Query the active Unity session and use `find_project_types` when exposed to resolve the exact namespace and assembly before generating project-specific code. Check assembly-definition references, Editor-only boundaries and the installed package's public API. Gate Unity 6 or newer package examples against the actual project; Funplay also supports Unity 2022.3.
- Identify the relevant UI framework, render pipeline, input system and existing project services. A package recommendation is not a requirement to replace working project conventions. Report an unavailable type or unsupported version rather than reflecting into internal APIs or repeatedly guessing names.
- Scope editable asset searches to the intended `Assets` directories. Inspect all plausible matches instead of choosing the first GUID; package examples and read-only assets are not project-owned defaults.

## Package operations are asynchronous

1. Confirm the required package ID/version and intended add/remove/upgrade scope. Reuse installed compatible dependencies. Do not install Localization, TMP examples, a CLI or a render pipeline merely because a reference mentions it.
2. Prefer the exposed MCP package operation. If an authorized gap requires an Editor API, use `UnityEditor.PackageManager.Client` and let the Editor update loop process its request. Never busy-wait on `IsCompleted` on the main thread or treat the initial request handle as completion.
3. Observe the request's terminal result with a bounded deadline. After reload, recover available receipts and inspect the resolved package/version; a lost response is not permission to repeat a mutation. A `prepare_editor` request key does not make arbitrary `Client.Add` calls replay-safe.
4. Use `prepare_editor` / `get_task` to establish current readiness in the intended mode. Confirm the required types are loaded and check import/compilation errors before using them. Report requested, resolved and loaded state separately when they disagree.

Use the current Editor session rather than opening a second process on its project. Only an explicitly needed, separately owned headless bootstrap may launch the Editor directly: asynchronous UPM work must keep the process alive without `-quit`, yield to Editor updates, enforce a deadline and exit its own process after completion. Never call `EditorApplication.Exit` on the user's interactive session.

## Sources and adaptation

This is original Funplay workflow guidance, informed by Unity's official plugin 0.1.8-beta at the pinned revision:

- [Package management](__OFFICIAL__unity-package-management)
- [Editor search](__OFFICIAL__generate-editor-search-query)
".Replace("__OFFICIAL__", OfficialSource)
        };

        private static readonly IReadOnlyDictionary<string, string> Ui = new Dictionary<string, string>
        {
            ["references/unity-ui-composition/image-to-prefab.md"] =
@"# Design Image To Editable Page Prefab

Read when a supplied image defines one or more requested UI pages/states. This is a composition and acceptance workflow, not permission to rebuild an existing prefab or change project settings.

## Establish the comparison contract

- Retain the original references at their pixel dimensions. Identify the actual game viewport, page/tab, locale, counters, scroll position and selected/disabled states. A device frame or cropped fragment is not a full viewport. Ask focused questions when references conflict or a hidden/unclear detail materially changes implementation; do not silently simplify it.
- Follow explicit user/design dimensions, otherwise preserve an established project's CanvasScaler baseline. For a new portrait project without a baseline use the intended full design viewport; only when no design exists use 1080x2340. Do not rescale the existing project to fit a screenshot. Reuse the project's safe-area policy without proactively adding scripts, containers or insets.
- Map each significant region to its reference-pixel bounds, asset source, prefab/node path, stacking order, text/font/material, state and fixed/flexible edges. Distinguish visible artwork from its layout rectangle and clickable area. Preserve an existing hierarchy and its bindings; fix visual discrepancies at their source.

## Reuse assets and save real UI

- Prefer layered exports and existing project Sprites, fonts and approved material presets. Inspect Sprite rect, padding, alpha edges and borders before compensating with RectTransform scale. Use Sliced only with verified suitable non-zero borders; use the importer-safety reference before editing a shared Sprite.
- Do not put a flattened page image behind the UI to masquerade as editable content or use it as the acceptance capture. Separate background art, panel/button surfaces, icons, captions, dynamic values, badges, progress track/fill and state overlays. Use the project's native text convention (TMP by default for a new project), including required TMP-native text effects. Decorative graphical lettering may remain art; live/localized text must remain editable.
- Author a complete saved page prefab, with reusable navigation and repeated row prefabs where appropriate. In a navigation bar keep icon, caption, selected/normal backgrounds and dividers separate; their positions and hit areas must follow the slot, not a baked full-bar texture. Preserve icon proportions and intentional margins.
- For lists use ScrollRect -> clipped Viewport -> Content, with independent row art/text/bindings. Let the viewport occupy remaining space; assign one layout owner per driven axis. Use anchors for pinned controls and aspect-preserving cover/fit for flexible artwork, rather than uniformly stretching the whole page. Wire stable serialized references in the prefab; runtime code binds data/listeners or instantiates prepared rows, not reconstructs a stable page.
- Save using Unity APIs and verify exact asset/component references after reopening or fresh instantiation. Do not replace user-authored scenes or edit Unity YAML. Use an owned preview session only when needed and restore its state; a fixture overlay is not the actual authored page.

## Validate the rendered result, not just the boxes

1. Capture the saved page in its actual Unity Game View/camera under the comparison state and viewport dimensions. Check landmarks, crop and scaling: equal PNG dimensions alone do not prove equal content framing. Retain project/session and available capture geometry; do not mix screen, render, Canvas and reference coordinates.
2. Compare at one common scale, whole-page first and then every mapped region. Check icon silhouette/trim, spacing, glyph baselines, wrapping, outlines/shadows, alpha edges, corners, dividers and clipping. Same-scale side-by-side or overlay/difference views may help; do not independently shift/stretch regions to hide errors. Use available analysis tools without assuming image generation or a decoder is installed.
3. Read RectTransform/layout/reference state separately from visible pixels. A matching node box may contain the wrong Sprite, font, text or state. A large matching background must not outweigh a small missing control: if using metrics, choose project-appropriate tolerances and evaluate required regions independently. Never invent scores or declare visual verification from metadata alone.
4. Correct the source discrepancy and recapture under the same conditions. Keep the references, fresh captures, region results, approved departures and remaining mismatches. Missing artwork, placeholders and unknown states must be disclosed; do not claim fidelity while unapproved differences remain.
5. Separately test requested aspect ratios, locales and actual interactions: navigation states, changing values, list scrolling/masks and reopen behavior. Pointer delivery is not business acceptance; use current MCP tools and inspect the resulting state. Do not claim untested adaptation or device behavior.

Image generation is optional for genuinely missing/occluded art, not a substitute for composition. If an appropriate client tool or art pipeline is available and in scope, request only the missing asset with explicit dimensions/style/transparency, inspect it at its intended size and treat it as approximate until reviewed. Otherwise request clean source/layered assets when fidelity is blocked; do not fabricate hidden design details or install tools silently.

## Sources and adaptation

Adapted to Unity from the original Funplay Cocos v0.7.3 image-to-prefab workflow, preserving this project's prefab, baseline, TMP, safe-area and MCP-first policies:

- [Pinned Funplay Cocos reference](https://github.com/FunplayAI/funplay-cocos-mcp/blob/8062c0f9e2c7/lib/project-skill-references.js)
- [Unity prefab authoring](https://docs.unity3d.com/2022.3/Documentation/Manual/CreatingPrefabs.html)
- [Unity UI routing](__OFFICIAL__ui)
".Replace("__OFFICIAL__", OfficialSource),

            ["references/unity-ui-composition/ui-frameworks.md"] =
@"# Choose The Existing UI Framework

Read this before applying the Canvas component guidance to an unfamiliar or mixed-framework project.

- Classify the target screen, not the whole repository: uGUI uses `Canvas`, `RectTransform` and `Graphic`; UI Toolkit uses `UIDocument`, UXML, USS and `VisualElement`; IMGUI uses `OnGUI` / `EditorGUI` / `GUILayout`. Runtime and Editor tooling can use different systems in the same project.
- Follow the target's existing framework and bindings. Do not convert a working screen, install a package, or wrap UI Toolkit in a new Canvas to make uGUI instructions fit. If a new screen's framework is genuinely undecided, explain the project-compatible choices and clarify a consequential choice.
- The component table, prefab-first authoring, layout audits and raycast advice in the main skill primarily describe uGUI. Do not claim that a uGUI audit covers UI Toolkit or IMGUI. Inspect the tool's supported scope; use scoped public Editor APIs through MCP for actual gaps.

## UI Toolkit

Reuse project UXML/USS, reusable visual-tree templates, PanelSettings, styles and data/event conventions. Author stable structure in those assets rather than rebuilding it procedurally; add runtime behavior only when the task requires it. UXML/USS/C# are source files and can use normal repository tools; Unity-owned PanelSettings `.asset` edits still require Unity APIs.

Check the installed Unity/package version before assuming support for runtime data binding, controls, style properties or UI Builder features. USS is not browser CSS: verify supported properties/selectors rather than importing web layout rules unchanged. UI Toolkit text uses the version's TextCore/TextSettings system, not automatically TMP font assets. Inspect flex layout, resolved styles, clipping, focus, picking and panel scaling in the live panel. CanvasScaler, Image.Type.Sliced, RectMask2D and GraphicRaycaster settings are not UI Toolkit fixes. Test the requested input and rendered states in the appropriate panel, not just UXML syntax.

## IMGUI and Editor UI

Preserve the existing EditorWindow/Inspector framework; IMGUI redraws its layout during GUI events and is not an authored mobile page prefab. Keep event handling and layout balanced, avoid asset writes on every repaint, and verify changes in the actual window. Use Undo/serialized properties for intentional edits. Do not introduce a runtime IMGUI interface merely to avoid building a requested uGUI page.

## Sources and adaptation

Original Funplay guidance informed by the official plugin 0.1.8-beta, with framework routing adapted to MCP and the existing project's conventions:

- [UI routing](__OFFICIAL__ui)
- [UI Toolkit](__OFFICIAL__ui-uitk)
- [IMGUI](__OFFICIAL__ui-imgui)
".Replace("__OFFICIAL__", OfficialSource),

            ["references/unity-ui-composition/sprite-importers.md"] =
@"# Sprite Importer Safety

Read this when changing nine-slice borders, pivots, slicing or shared Sprite imports. Setting an Image to Sliced alone is not a border repair.

## Identify the source and scope

- Inspect the Image's effective Sprite, its source asset and importer, Single/Multiple mode, packing/atlas membership, import scale and other consumers. An atlas texture is not the source to edit. Verify the exact sub-sprite identity, not just a duplicate display name.
- Derive border insets from the source artwork's non-stretchable corners and edges. Sprite Editor rectangles and borders use source-pixel coordinates; imported texture dimensions may be reduced by platform/max-size settings, and packed atlas coordinates may be rotated. Do not copy dimensions from a screenshot or the runtime packed texture into importer data without resolving this distinction.
- Preserve names, pivots, existing slice rectangles and identities unless the requested change needs them. Explain shared-asset effects before a change that would alter unrelated consumers; prefer an explicitly scoped variant when appropriate.

## Use the public importer API for the installed version

- For a verified Single Sprite TextureImporter, `spriteBorder` / supported importer properties may suffice. For Multiple sprites, layered source importers or slicing, inspect availability of the Sprite Editor Data Provider API in the installed 2D Sprite/importer version. Do not assume all importers support TextureImporter or silently convert their import mode.
- Where supported, initialize `SpriteDataProviderFactories` and the selected `ISpriteEditorDataProvider`, read its existing SpriteRects, and update only the intended entries. Preserve each surviving `spriteID`. Keep `ISpriteNameFileIdDataProvider` name/ID mappings consistent for supported versions when adding, removing or renaming slices; a border-only change must not generate new IDs or replace every mapping.
- Check the importer's permission for the actual edit, not merely that a provider exists. Where the installed API exposes `ISpriteFrameEditCapability`, require the matching border/pivot/rectangle/name or create/delete capability. A denied or required-but-missing capability stops the edit; do not override importer locks. Older versions need their documented supported edit path, not an assumed newer interface.
- Apply provider changes, reimport through its AssetImporter, then reacquire the imported Sprites. If the provider/API is absent, report the exact capability gap and stop that edit; do not patch `.meta`, use internal reflection, or rebuild slices as a fallback.

## Verify the saved result

Read the imported border, source identity and prefab/scene references again after reimport. Verify no missing or switched sprites, and resize the actual Sliced Image in the intended UI to check corners, edges and center. Restore any temporary validation size. Nonzero borders alone do not establish correct artwork, and an import success message does not prove reference preservation.

## Sources and adaptation

- [Official plugin 0.1.8-beta Sprite Editor guidance](__OFFICIAL__sprite-editor)
- [Unity Sprite Editor Data Provider API](https://docs.unity3d.com/Packages/com.unity.2d.sprite@1.0/manual/DataProvider.html) (use the manual matching the installed package)
".Replace("__OFFICIAL__", OfficialSource),

            ["references/unity-ui-composition/text-localization.md"] =
@"# TMP Fonts, Effects And Localization

Read the relevant section for font creation/repair, missing glyphs, text performance or requested localization. Ordinary UI work is not authorization to localize the project or replace legacy Text.

## Font assets and visual effects

- Follow the existing Text/TMP convention and font/material presets. Check TMP settings/resources and actual loaded APIs before font creation; if required resources are missing, locate the installed package's supported import asset and verify completion. Do not assume a menu command that opened a modal dialog completed an import, or import Examples & Extras as a routine prerequisite.
- Reproduce reference-visible TMP effects with component settings or a scoped material preset. Reuse the font atlas rather than duplicating font assets for styles. Check shader compatibility, SDF padding, fallback font weight/baselines and effect clipping at the target scale; do not mutate a shared material for a local change.
- Choose static/dynamic atlases, fallbacks or locale-specific font swaps from glyph coverage, the project's localization system, target devices and measured memory. Neither a universal CJK fallback ban nor mandatory font swapping is appropriate. Use licensed project fonts; system availability does not imply redistribution rights or reliable coverage on every device.
- For dynamic fonts inspect atlas growth, multi-atlas behavior and supported clear-on-build options. Evaluate autosizing and Canvas rebuild cost for frequently changing text before altering them. Do not prescribe fixed atlas sizes, font metrics, one Canvas per counter or OS-font modes across all Unity/TMP versions.
- When creating a TMP font asset through public APIs, persist any newly created material and atlas sub-assets as required by that version, without re-adding already persistent assets. Save and inspect `LoadAllAssetsAtPath`, material/texture links and a fresh load after reimport. An in-memory non-null material does not prove it was saved. Verify representative glyphs and effects after reopening the prefab.

## Localization coverage and bindings

1. Confirm the requested languages, existing localization solution and loaded package version. Do not replace project services or install Localization/Addressables automatically. Read the package-readiness guidance in the workflow skill if setup is required.
2. Inventory both authored legacy `Text` and `TMP_Text` across the requested scenes/prefabs, including inactive content. Separately inspect code-created strings, interpolated assignments, `SetText`, constants and project formatters; a component scan cannot find them all. Report scanned scope and unconverted sites with reasons.
3. Map table data by locale identifier, not enumeration/array order. Preserve stable keys, GUIDs, variables, pluralization and project-specific bindings. Never populate missing translations with the base language merely to make a completeness check pass; report intentional exceptions and unresolved gaps.
4. For Unity Localization, use public `LocalizeStringEvent` and persistent UnityEvent APIs when authored bindings are needed. Preserve unrelated listeners, avoid duplicates and read back target, method and call state. Use `EditorAndRuntime` only when authoring preview is intended; a runtime-only binding can be correct for runtime. Refresh the binding and verify the actual label changes after a save/reload. Do not edit private persistent-call fields or invoke internal localization plug-ins.
5. Check required key/locale pairs for missing or empty values and count what was examined. A zero-entry scan is inconclusive, not complete. For localized assets verify references and the existing Addressables build flow when applicable; avoid moving assets or rebuilding all content outside the requested scope.
6. Preview via the existing localization system, and test runtime switching when requested. Verify missing glyphs, fallback/style continuity, line breaks, clipping, long strings, RTL/shaping where relevant and reference fidelity in each requested locale. Preserve layout ownership rather than adding ContentSizeFitter to already driven children. Restore the original preview locale and editor state after verification.

## Sources and adaptation

Original Funplay guidance informed by the pinned official plugin 0.1.8-beta; its recommendations are filtered for project conventions, public APIs and Unity 2022.3 compatibility:

- [TMP optimization](__OFFICIAL__optimize-text-mesh-pro)
- [Localization](__OFFICIAL__localization)
- [TMP font properties](https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.2/manual/FontAssetsProperties.html) (check the installed version)
".Replace("__OFFICIAL__", OfficialSource)
        };

        private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

        internal static IReadOnlyDictionary<string, string> GetForSkill(string skillId)
        {
            if (string.Equals(skillId, "unity-mcp-workflow", StringComparison.OrdinalIgnoreCase))
                return Workflow;
            if (string.Equals(skillId, "unity-ui-composition", StringComparison.OrdinalIgnoreCase))
                return Ui;
            return Empty;
        }
    }
}
