# Changelog

## [0.8.3] - 2026-12-30

### Fixed

- A full execution history no longer blocks new work. The most recent 4,096 keyed operations roll forward automatically, or 16,384 for projects that previously expanded the limit. No cleanup, manual expansion or journal reset is required.
- Duplicate requests still resolve to the original task while its receipt exists. An expired key cannot silently start the operation again. Recovery protects uncertain outcomes and reconciles snapshots across a rollover without counting it twice.

### Upgrade notes

- Refresh the built-in Unity MCP Workflow skill (1.1.2). For a new `execute_code` operation, append a unique suffix to `get_editor_state`'s `data.request_key_prefix`. For a lost response, use `get_task` with the original full key or task ID. Never change the prefix to retry.
- MCP Settings now shows a rolling window instead of a remaining quota. Plain keys remain supported and retain a growing historical index. Generation-prefixed keys let the plugin reclaim ordinary expired entries automatically.
- Existing journals migrate automatically. Keep `journal.json` and its `keys.*.json` files together: older plugin versions cannot read the new v2 format. See [rolling execution keys](https://github.com/FunplayAI/funplay-unity-mcp/blob/v0.8.3/Documentation~/execution-trust.md#rolling-execution-keys).

### Validation

- Verified 8,300 consecutive admissions and a mixed history of 66,647 keys, including legacy keys and unknown outcomes. Tested migration from a full v1 journal and recovery after restarting Unity through a real MCP client.
- All 376 execution, recovery, task and skill checks passed in both Unity 2022.3.62f3c1 and Unity 6000.3.29f1.
- Known issue: optional video frame extraction with FFmpeg 9.0 rejects the legacy `-vsync` option. Reproduced on unmodified v0.8.2; the native Unity decoder is unaffected.

### Community

- Pull requests: None.
- GitHub issues closed: None.
- Thanks to the users who reported that cleanup did not restore execution capacity.

## [0.8.2] - 2026-12-22

### Added

- Choose **MCP Server → Tool Exposure → Lite** and reconnect to discover tools on demand. Lite normally advertises only `get_editor_state`, `search_tools` and `call_tool`. It shares Core's enabled list and keeps the original tool's project checks, execution rules, retries and activity records. Core remains the default; Full retains its own selection.
- Both exposure panels now estimate the size of visible tool definitions. On the tested default selection, Lite reduced the initial estimate from 10,985 to 344 tokens (UTF-8 bytes / 4, not a billing measurement). Search in English or Chinese and call with structured arguments or `argumentsJson`.
- Added separate configuration targets for VS Code Insiders, standalone GitHub Copilot, Qoder IDE and CLI/App including CN editions, CodeBuddy IDE 4.x, WorkBuddy Code IDE 5+ and TRAE CLI 2. Project Skills recognize shared client directories.
- Updated both built-in skills to 1.1.1 for Lite discovery and invocation. The UI guidance prioritizes explicit requirements, existing project baselines and design dimensions; 1080 × 2340 is only the fallback for a new portrait project without a specified size or design.

### Fixed

- Export typed item schemas for arrays and lists, including nested inputs, so strict clients such as Gemini can load them. Preserve literal brackets inside quoted arguments and validate values before dispatch.
- Preserve Copilot tool restrictions on refresh, honor `CLAUDE_CONFIG_DIR`, and correct Kimi SSE and Kiro URL configuration. Shared project skill files are protected when switching clients.

### Validation

- Full EditMode runs in Unity 2022.3.62f3c1 and Unity 6000.3.29f1 each passed 1,187 tests with zero failures and one optional ffmpeg-dependent skip.
- Validated both built-in skill formats and checked generated instructions across 12 distinct installation destinations.

### Community

- Pull requests: None.
- GitHub issues closed: None.
- Thanks to the users who highlighted tool-definition overhead and mobile UI defaults. Adapted the array, discovery and client configuration improvements from [Funplay Cocos MCP v0.8.0–v0.8.2](https://github.com/FunplayAI/funplay-cocos-mcp/releases).

## [0.8.1] - 2026-12-14

### Fixes and improvements

- Replaced the native Core/Full popup in both Tool Exposure entry points with an inline selector. Opening or cancelling does not change the active profile or custom tool lists.
- Unified UI hit diagnostics and dispatch. Guard clicks with the expected `target_id`, inspect the same-frame Screen/render/Canvas probe, and distinguish EventSystem dispatch from explicit direct callbacks. Unsafe mappings stop before fallback.
- Scoped extraction jobs retain settlement evidence beyond the eight-job detail cache. Legacy pending scopes can explicitly verify previously completed frame receipts and retry cleanup without replaying jobs or deleting recordings.
- Protected execution keys warn at 90% capacity. A local operator can expand 4096 to 16384 through MCP Settings while preserving history and retry protection. Updated both built-in skills to 1.1.0.

### Validation

- Full EditMode runs in Unity 2022.3.62f3c1 and Unity 6000.3.29f1 each passed 1,091 tests with zero failures and one optional ffmpeg-dependent skip.
- Checked Core → Full → Core in the Editor (40 → 185 → 40 tools), custom tool selection, and frame receipt recovery. The inline selector avoids the native popup path; the original crash cause remains unconfirmed.

### Community

- Pull requests: None.
- GitHub issues closed: None.
- Thanks to the users who reported the four workflow problems and supplied reproduction details.

## [0.8.0] - 2026-12-09

### Fixed

- Asset Import Workers no longer open or recover `Library/FunplayMcp/Executions/journal.json`, or subscribe to execution lifecycle events. This prevents the separate `execute_code` store from marking an active main-Editor task abandoned while it is trying to save a result. `prepare_editor` retains the equivalent worker exclusion introduced in v0.7.10.
- New execution-journal writes identify their writer by PID, OS start time when available, session and domain. Writer diagnostics are advisory; guarded atomic writes still refuse `FILE_CHANGED`. Schema-v1 history, result hashes and request keys are retained, with no replay or reconstruction of missing results.

### Release numbering

- Routine releases now carry at 9: `0.8.9 → 0.9.0`, then `0.9.9 → 1.0.0`. Existing releases are unchanged. Use `scripts/release.sh --next-version` for the next routine version.

### Validation

- Real Asset Import Workers were started while an execution receipt was active. Neither worker opened the store, the journal bytes stayed unchanged, and the main Editor saved a result with verified SHA-256 and retained the original request key.
- Full EditMode runs on macOS in Unity 2022.3.62f3c1 and Unity 6000.3.29f1 each passed 1,078 tests with zero failures and one optional ffmpeg-dependent skip.

## [0.7.10] - 2026-12-03

### Fixed

- [Issue #66](https://github.com/FunplayAI/funplay-unity-mcp/issues/66): Unity Asset Import Workers no longer open or recover the `prepare_editor` journal or subscribe to its lifecycle callbacks. The main Editor resumes the original receipt across a script domain reload. A different process interrupts unfinished receipts without replay. New receipts capture PID and OS start time; legacy receipts remain readable using the Editor session token.
- Preparation now verifies saved bytes and persists every native action's step even when Unity has already reported the same phase label. Failed or conflicting persistence stops further dispatch; it does not expose unverified readiness, and it preserves retained receipts for diagnosis. `operation.journal_persisted`, `last_writer` and a sanitized writer/integrity diagnostic distinguish storage faults from native Editor readiness.

### Pull requests, issues and credits

- Fixes [#66](https://github.com/FunplayAI/funplay-unity-mcp/issues/66), reported by [@solaceyyyy](https://github.com/solaceyyyy). The preparation journal is separate from the `execute_code` journal fixed in #65. No pull requests were merged; tool counts, exposure and built-in Skills versions are unchanged.

### Validation

- On macOS, real import workers reproduce the false interruption and pre-replace conflict on v0.7.9. With the patch, both workers skip journal ownership and the main Editor can still persist the same task. This verifies one causal path; the exact Windows/Tuanjie incident was not reproduced on its original platform.
- Unity 2022.3.62f3c1 and Unity 6000.3.29f1 each passed 1,074 tests with zero failures and one ffmpeg-dependent skip. Coverage includes process/PID reuse, same-process reload, legacy receipts, durable action steps and storage conflicts before and after replacement.

## [0.7.9] - 2026-12-01

### Fixed

- [Issue #65](https://github.com/FunplayAI/funplay-unity-mcp/issues/65): Full-only `execute_code(action=recover_journal)` can now reconcile a valid rewritten execution journal without a domain reload. It validates the exact disk bytes used as its write baseline, combines protected keys, and keeps newer compatible receipts without requeueing commands. The merged snapshot becomes visible only after a guarded atomic write and readback. Success reports `adopted_external_journal` and `evicted_receipts`.
- Missing/corrupt history, inconsistent key bindings, contradictory receipts and over-limit unions still fail closed. Recovery never deletes result snapshots or forgets keys. When combined receipts exceed 128, only oldest terminal receipt metadata is evicted. The 4,096-key ceiling remains deliberate protection against replay after receipt expiry.
- Added bounded `journal_diagnostic.integrity_reason` codes to distinguish changed, missing, oversized and conflicting journals without exposing raw exception messages or paths.

### Skills and compatibility

- Built-in `unity-mcp-workflow` v1.0.11 documents compatible journal recovery and when to stop. Update installed Project Skills after upgrading. `unity-ui-composition`, tool counts, exposure and the journal schema are unchanged.

### Pull requests, issues and credits

- Fixes [#65](https://github.com/FunplayAI/funplay-unity-mcp/issues/65); thanks to [@dehuaichendragonplus](https://github.com/dehuaichendragonplus) for diagnosing the hash mismatch and proposing reconciliation. The process responsible for the original rewrite was not established. No pull requests were merged.

### Validation

- The two-writer regression fails on v0.7.8 and passes with the fix. Additional tests cover compatible receipt revisions, conflicting keys/revisions, another rewrite during recovery, unconfirmed persistence, legacy byte backups, capacity limits and no replay.
- On macOS, Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.29f1 / Input System 1.20.1 each passed 1,063 tests with zero failures and one ffmpeg-dependent skip. The generated Codex workflow skill passed validation.

## [0.7.8] - 2026-11-23

### Fixed

- [Issue #64](https://github.com/FunplayAI/funplay-unity-mcp/issues/64): execution-journal replacement now retries exact Win32 `ERROR_UNABLE_TO_REMOVE_REPLACED` (1175, `0x80070497`), alongside sharing/lock violations (32/33). At most three file attempts total (20/40 ms delays) recheck both destination and staged bytes before replacing again. This does not retry user code, repeat a request or disable idempotency. Exhausted retries, different or missing files, permission failures and unknown I/O still fail closed.
- When replacement throws an I/O error after consuming the staged file, exact destination-byte readback can confirm persistence without another replace. Partial native replacement errors (1176/1177) are not retried; remaining staged data is retained for review without deleting or reinstalling the destination.
- `prepare_editor` uses the same guarded writer for its operation journal. Its existing record format is retained. Failed persistence cannot dispatch further native Editor steps or report an unpersisted transition as ready. Diagnostics identify the operation journal and the failed I/O attempt; execution-journal recovery does not write the preparation journal.

### Pull requests, issues and credits

- Fixes [#64](https://github.com/FunplayAI/funplay-unity-mcp/issues/64), reported and measured by [@bailang1](https://github.com/bailang1) on Windows 11 / Unity 6000.3.25f1. This addresses the observed native error and retry behavior; it does not infer which process held the file or equate this with the distinct Windows/Tuanjie environment in [#63](https://github.com/FunplayAI/funplay-unity-mcp/issues/63).
- No pull requests were merged. Tool availability, defaults and both built-in Skills versions are unchanged.

### Validation

- Regression tests reproduce the missing 1175 retry on v0.7.7 and cover successful and exhausted retries, changed or missing files, a committed write followed by an exception, and journal gates before Editor side effects. Windows error codes were injected; the original Windows file-lock conditions were not reproduced directly.
- macOS: Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.29f1 / Input System 1.20.1 each passed 1,042 tests with zero failures and one ffmpeg-dependent skip. The isolated Unity 6 project used a persistent Input Settings asset so the existing input fixtures could restore the original settings after Play Mode. No user project settings changed.

## [0.7.7] - 2026-11-19

### Added

- Pi 1.0+ one-click Streamable HTTP setup at the resolved workspace's `.pi/mcp.json`, with project-trust/reload guidance and project-bound URLs. Configure + Skills shares the same workspace's `.agents/skills` and managed AGENTS block with Antigravity. A single existing hyphen/underscore namespace spelling is reused; ambiguous duplicates are refused. Disabling one shared client retains the other's files.
- Project Skills support for the existing Kimi Code, VS Code / Copilot, Trae and Kiro targets, including managed references, version status, conflict checks and updates through the existing manager. Skills locations follow each client; no MCP tool or default exposure is added.
- Built-in `unity-ui-composition` v1.0.12 adds an on-demand design-image-to-editable-prefab workflow adapted from Funplay Cocos v0.7.3: source/state/region mapping, asset reuse, separate navigation layers, reusable list rows and same-scale, same-state region-by-region comparison of actual Unity captures. Existing prefab structure, project resolution, TMP effects, Sprite borders, MCP-first operation and no-proactive-safe-area policies remain intact. Missing artwork and ambiguous details are disclosed; image generation is optional.

### Fixed

- VS Code/OpenCode JSONC configuration uses source-preserving edits for comments, trailing commas, unrelated values and custom remote-entry options. Strict JSON remains strict; both paths reject duplicate keys, invalid documents, non-object containers, disabled/local-command entries and unverifiable endpoint changes. Configuration serialization is isolated from project JSON defaults. JSON writes use private temporaries, bounded reads, best-effort unchanged-content checks and atomic replacement; detected races, read-only files and symlinked destinations are refused without overwriting them. These checks do not claim cross-process transactions.
- Trae setup writes the Unity project's `.trae/mcp.json` with visible Project MCP guidance, leaving historical global entries untouched. VS Code uses its canonical macOS profile even before the directory exists and honors portable/appdata/XDG overrides. Codex setup honors `CODEX_HOME`; its existing Skills location and conservative TOML surface are not migrated. TOML writes also receive unchanged-content checks and retain a UTF-8 BOM.
- The client panel checks the selected project's actual remote entry, enabled state and transport rather than treating any existing file as configured. An exact current endpoint can be reused after a lost local name record instead of creating another hash-suffixed entry.

### Pull requests, issues and credits

- No numbered Unity MCP pull requests or issues are included or closed by this release. Thanks to the [Funplay Cocos MCP project](https://github.com/FunplayAI/funplay-cocos-mcp) for the reference implementations and guidance: [v0.7.2 client setup](https://github.com/FunplayAI/funplay-cocos-mcp/releases/tag/v0.7.2), [v0.7.3 prefab workflow](https://github.com/FunplayAI/funplay-cocos-mcp/releases/tag/v0.7.3) and [v0.7.6 Pi integration](https://github.com/FunplayAI/funplay-cocos-mcp/releases/tag/v0.7.6).

### Validation

- Final graphics-enabled full EditMode suites on macOS each passed **1022 tests, zero failures, one environment skip** out of 1023 in Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.12f1 / Input System 1.19.0 / uGUI 2.0.0. The sole skip requires an already-installed ffmpeg. The Unity 6 scratch fixture imported its own version's TMP Essential Resources and saved a baseline scene before the final run. Final runs used explicitly owned graphical sessions, not batch mode's skipped or unsuitable interactive/media fixtures. Unsupported-client assertions now exercise genuinely unsupported clients, with new cases for the newly supported targets.
- Regression coverage includes strict JSON/JSONC grammar and duplicate keys, lossless comments/number spelling/Unicode, all property-removal combinations, preserved remote options, disabled/repointed/command-entry refusal, detected concurrent changes, read-only/symlink refusal, bounded/deep configs, isolated JSON defaults, platform paths and Pi namespace/shared-Skills behavior. Eleven-platform export produced eighteen valid SKILL.md documents, two Cursor rules and sixty managed references with valid local links. These are configuration-generation and Unity tests, not live end-to-end sessions in every external AI client; Windows/Linux were not live-tested.
- The actual FunplayMcp Player settings and package manifest/lockfile retained their original SHA256 hashes; unrelated projects were not changed. No numbered issue/PR was closed or merged by this work.

## [0.7.6] - 2026-11-12

### Fixed

- Issue #63: isolate execution-journal writing/reading/copying, idempotency request signatures and serialization-error envelopes from project-wide `JsonConvert.DefaultSettings`. Global type metadata, naming conventions or converters no longer alter this private persistence contract. Existing valid schema-v1 `jobs`/`keys` `$type/$values` wrappers are read without type instantiation; the first canonical save preserves the exact original backup, task IDs, result files and protected keys. Invalid/ambiguous formats still fail closed.
- Journal I/O diagnostics disclose the storage stage, atomic operation/file role, HRESULT and bounded attempt count without leaking raw paths/messages. Read handles allow atomic replacement on Windows; only explicit sharing/lock violations retry the file operation, at most three attempts. There is no delete-before-replace fallback. This hardens and diagnoses the separate `File.Replace` report; its original Windows/Tuanjie cause is not claimed reproduced or universally fixed.

### Changed

- Full-only `execute_code(action=recover_journal)` explicitly verifies/persists retained history after the actual storage problem is resolved. It refuses active work, changed/deleted history and unsafe formats; it preserves failed-admission receipts/keys and never replays commands or clears unknown outcomes. No new tool or default-exposure change is introduced.
- Built-in `unity-mcp-workflow` v1.0.10 adds conditional journal-recovery guidance. Status reads remain non-mutating; neither Skills nor error hints advise deleting Library/history, changing project JSON defaults or repeating a write.

### Validation

- The three initial isolated regressions failed on v0.7.5: global array metadata changed the persisted container shape, legacy wrapped lists could not be reloaded, and persistence consulted a throwing project-default-settings delegate. The repaired path passes those cases plus global metadata/naming variants, exact legacy backups (including UTF-8 BOM), invalid/ambiguous journal refusal, request-signature stability and no-replay key retention.
- Final graphics-enabled full EditMode runs on macOS each passed **935 tests, zero failures, one environment skip** out of 936 in Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.12f1 / Input System 1.19.0 / uGUI 2.0.0. The skip requires an already-installed ffmpeg. The fresh Unity 6 fixture imported its own version's TMP Essential Resources before the final run; no actual project dependencies or Player settings were changed.
- Fault injection covers bounded sharing/lock retries, permission/disk-full failures, preserved destinations, failed-admission recovery, replacement committed before an exception, no replay of uncertain work, active-execution refusal and externally changed/deleted/emptied history. Windows/Tuanjie was not live-tested; the original `File.Replace` cause remains unconfirmed.
- Real project-scoped HTTP calls in an explicitly owned FunplayMcp Editor succeeded while global `TypeNameHandling.Arrays` was enabled: vectors/arrays stayed structured, journal containers remained arrays, task recovery by key worked, a duplicate request executed only once, and Core denied journal-management recovery. Temporary globals/counters/results were restored/cleaned and the owned Editor closed. Six-platform Skills validation covered ten SKILL.md documents, two Cursor rules, thirty references and all local links. The original Player settings and package manifest/lockfile SHA256 hashes remained unchanged.

## [0.7.5] - 2026-11-02

### Fixed

- Unity vectors, integer vectors, colors, quaternions, rects, bounds, rays, planes, poses and matrices retain explicit finite JSON fields inside nested command results. Unity object references become bounded identities instead of recursively traversed graphs. Cycles, non-finite nullable/JToken values, unsupported raw/JavaScript tokens, nesting over 64 and output over 8 MiB return honest `RESULT_SERIALIZATION_FAILED` / `RESULT_TOO_LARGE` errors; failed serialization never becomes a successful `ToString()` message. Execution identity, confirmed execution and bounded recovery evidence remain separate from result delivery.
- Boolean parameters follow the same typed/case-insensitive parsing through the durable and legacy invocation paths. Direct C# execution/replay remains a privileged API; MCP admission and deferred execution preserve exposure and project-context checks.
- A failed journal write closes new admission and leaves an honest terminal in-memory receipt, rather than a queued/running task that can never finish. Corrupt journals fail closed; cached-result cleanup verifies ownership and unchanged bytes before deletion.
- The stdio proxy's configurable response deadline now covers the complete HTTP body, not only response headers. Proxy, direct HTTP, broker/client and stored-read errors identify their layer and preserve unknown execution outcome/no-automatic-retry semantics. Broker protocol v6 replaces older processes so hold-deadline errors carry the new diagnostics.

### Added

- Durable `execute_code` receipts persisted before scheduling main-thread Unity execution, using the existing `execution:<id>` / `get_task` surface. Keyed short jobs support bounded single-call completion; unkeyed MCP starts deliver their receipt first. A repeated identical request key returns the retained task, while changed code/effective settings/context conflicts. Domain/process recovery never schedules arbitrary code again: interrupted preparation, unknown body outcome and confirmed return are distinct states.
- Project-local immutable JSON snapshots with SHA256, item pagination via JSON Pointer, exact text chunks with surrogate-safe `next_offset`, 16 KiB inline/page limits, 8 MiB per-result limit, 32 MiB payload quota, 128 receipts, 24-hour retention and 4096 protected keyed receipts/tombstones. Eviction and cleanup retain retry protection; read-only queries never expire/delete files or mutate Unity state. Changed/unclaimed files are preserved for explicit review.
- Explicit `execute_code` cancel-before-body and terminal-result cleanup controls. Full-only `forget` additionally requires `confirm_forget=true`; it deliberately removes retry protection and is never automatic recovery. Cooperative preparation budgets, response waits and transport deadlines remain separate; synchronous Unity calls are not force-stopped or rolled back and can report a completed over-budget write.
- Queue/refresh/compile/body/serialization/persistence timings and UTF-8 result byte counts, plus optional bounded stage/type/sanitized method diagnostics through `get_task(include_diagnostics=true)` for execution/input. Input failures keep stable codes, owned device identity and separate cleanup verification; no raw source paths/arguments/stack text are collected in diagnostics. Capability discovery describes the durable execution limits without enabling tools.

### Skills and compatibility

- Built-in `unity-mcp-workflow` v1.0.9 and `unity-ui-composition` v1.0.11 explain execution recovery, structured Unity values, paging, unknown outcomes, layered timeouts, cancellation and owned cleanup. Shared guidance and conditional references are synchronized across all six supported clients; existing prefab-first/design-fidelity/input/background/native-modal policies remain intact. Update installed Project Skills after upgrading.
- No tool was added: Core remains 40, Full remains 185 across 43 modules. `get_task` stays read-only and respects the originating tool/custom exposure; it cannot cancel, clean or forget keys. A durable receipt is not a business transaction, global actor lock, side-effect rollback, security sandbox or exactly-once guarantee after storage loss.

### Reports and scope

- Implements the five approved priorities from the user's `MCP修改建议.md`: honest Unity-value serialization, recoverable/idempotent execution, bounded result storage/paging, layered timeouts/performance evidence and structured diagnostics. Adds the original long-numeric GUID mouse/touch samples to the existing synthetic-device regression tests. No numbered GitHub PR or issue is merged/closed by this release.
- Frida/iOS/TypeTree resource/422 reports belong to the separate Reverse Hub backend and are not represented as fixes in this Unity package. Original report statuses are unchanged.

### Validation

- Final graphics-enabled full EditMode runs on macOS each passed **906 tests, zero failures, one environment skip** out of 907: Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.12f1 / Input System 1.19.0 / uGUI 2.0.0, both with dual input backends and TMP Resources. The skip requires an already-installed ffmpeg; no decoder was installed for testing. Coverage includes nested Unity values, invalid JSON extensions, real command writes followed by serialization failure, no-replay keys/conflicts, actual main-thread blocking, cancellation boundaries, journal corruption/write failure, retention/quota/key capacity, cache integrity and lossless Unicode paging.
- A real 4+ MiB prefab fixture with 1026 transforms and 105 text components was saved through the execution path; repeating its key did not repeat the write. The fixture and temporary preview scene were removed without rebuilding or editing the project's authored UI.
- Project-scoped HTTP MCP checks in the owned FunplayMcp Editor retained 40 Core tools, returned cached task state in about 1.3 ms while the Editor thread was blocked, recovered a deliberately abandoned client response, and reassembled a 374108-byte JSON snapshot with its exact SHA256. A real compile/domain reload retained the original interrupted-preparation ID with `executed=false`; repeating the key left the execution counter at zero. Owned source fixtures/counters/results were cleaned, and the owned Editor was closed. The project's Player settings and dependency manifests retained their original SHA256 hashes.
- The v0.7.5 stdio wrapper built with zero warnings/errors and a headers-first/stalled-body HTTP fixture returned a one-second timeout in about 1.1 seconds without repeating the request. Generated Skills passed the skill-creator validator for all 10 SKILL.md documents plus checks for two Cursor rules, 30 conditional references and all local links across six clients. Unity 7/Windows were not independently live-tested in this release.

## [0.7.4] - 2026-11-02

### Fixed

- `execute_code` strict filesystem safety no longer classifies quoted backslash-only separator literals (such as `path.Replace("\\", "/")`) as absolute/UNC paths. Windows drive/rooted/UNC paths with actual path content, Unix system paths, home/config paths, traversal and filesystem-write checks remain enforced. The safety defaults and per-call overrides are unchanged; this remains a defensive heuristic, not a complete sandbox.
- Declare the uGUI package dependency and reference `UnityEngine.UI` from the editor and test assemblies. Fresh package imports can now resolve UI and EventSystems types used by inspection, input simulation and UI tools (PR #62, issue #61).
- `execute_code` works more than once per code reload on CoreCLR editors (Unity 7). Every snippet compiled to the same `Snippet` assembly name; Mono accepts duplicate names from `Assembly.Load(byte[])`, but Unity's collectible load context rejects them, so every call after the first failed with `COMPILATION_BACKEND_UNAVAILABLE`. Output assemblies now get a unique name.
- The dotnet-hosted Roslyn path no longer waits ~20 s per compile. `/shared:false` is not a toggle: csc reads it as the pipe name of a compiler server called `false`, waits for it, then falls back to compiling in-process. csc compiles in-process by default, so the flag is dropped (24.5 s -> 0.55 s in a Unity 7 Editor).
- The dotnet compiler host is also found in Unity 7's `DotNetSdk` layout (`DotNetSdk/dotnet` + `DotNetSdk/sdk/<version>/Roslyn/bincore/csc.dll`), and a missing Mono reference profile no longer fails the toolchain: it only backfilled references the editor had not loaded itself. Mono stays the preferred host, so existing editors resolve the same toolchain as before.
- The keepalive broker no longer keeps editor sockets alive. On macOS/Linux, CoreCLR editors start children without closing the editor's descriptors, so the broker held e.g. the asset-import worker IPC listener after Unity exited; the broker now closes inherited sockets before opening its own. On Windows, both Mono and CoreCLR create children with `bInheritHandles: TRUE`; the broker is now started through ShellExecute (hidden window), which does not inherit handles. An already-running broker is reused as before, so the change applies the next time the broker is started.
- Object ids stay numeric on Unity 7. Unity 7 formats `EntityId.ToString()` as `index:version` (for example `28613:256`), so ids handed to clients were no longer numeric and the by-id/by-name auto-detection treated them as names: parent/target ids failed with `UI_PARENT_NOT_UNIQUE` / `INVALID_OBJECT_QUERY`. Unity 7 now uses the public `EntityId.ToULong` / `FromULong` round trip; `index:version` input is still accepted, and 6.4-6.x keep their existing format.
- UI creation accepts TMP's built-in settings on com.unity.ugui 7 (Unity 7). ugui 7 no longer ships TMP Essential Resources: it uses a TMP Settings asset inside the package when the project has none. TMP text creation used to require `Resources/TMP Settings` and refused with `TMP_RESOURCES_NOT_IMPORTED`. The lookup now also finds the package asset, the way TMP does; older ugui versions without an import still report the error.
- The Edit Mode video decoder is found on Unity 6+. `UnityEditorInternal.Media.MediaDecoder` moved from `UnityEditor.CoreModule` to `UnityEditor.MediaModule`, so frame extraction reported `VIDEO_DECODER_UNAVAILABLE` on Unity 6 and 7. The decoder is now looked up next to `MediaTime`, falling back to the old assembly.
- Camera `clearFlags` reports `SolidColor` on every runtime. `CameraClearFlags.Color` and `SolidColor` share a value, and `Enum.ToString` picks a different alias on Mono (`SolidColor`) and CoreCLR (`Color`).
- Tests: the TMP material fixture reads `TMP_Asset.material` as a field or a property (it is a property in com.unity.ugui 2.0+) and skips when TMP settings are unavailable instead of when no font asset exists (ugui ships font assets in the package); the exported Core tool count accounts for the two Input System-only tools in projects using the legacy Input Manager.
- Integration follow-ups preserve TMP's actual project-over-built-in settings selection through its side-effect-free editor resolver; older TMP packages still require imported Resources rather than accepting an unrelated settings asset. The compiler toolchain assertion permits a CoreCLR-only SDK, and object lookup recognizes valid `index:version` identifiers while retaining id-first/name-fallback behavior for numeric and colon-containing names. Regression cases include uncached numeric EntityId parsing on Unity 7, serialized component references, TMP resolver selection and native media-module decoder discovery.
- Synthetic mouse/touch device names end in a non-numeric suffix. Input System's unique-name helper otherwise parses a random GUID's trailing digits as an Int32 and can throw an overflow before a click/drag starts. Four deterministic mouse/touch regressions retain another device so headless tests cannot bypass the unique-name path; ownership-prefix checks and cleanup remain unchanged.

### Pull requests and issues

- PR #62 fixes the missing uGUI dependency/assembly references reported in issue #61. PR #60 adds Unity 7/CoreCLR compatibility, inherited-socket cleanup, TMP/decoder discovery and stable camera flag names; the integration includes the follow-up fixes above.

### Validation

- Maintainer release checks on macOS (2026-11-02), including the strict-filesystem separator fix: graphics-enabled full EditMode runs each passed **855 tests, zero failures, one skipped** out of 856 in Unity 2022.3.62f3c1 / Input System 1.14.0 and Unity 6000.3.12f1 / Input System 1.19.0 / uGUI 2.0.0, both with dual input backends and TMP Resources. The only skip requires an already-installed ffmpeg; native decoder pixel/timestamp tests passed. A clean Unity 6 package import with no direct uGUI dependency resolved uGUI transitively and compiled without the UI/EventSystems errors; an earlier PR-integration legacy-input/no-TMP run passed 827 tests with zero failures and three explicit environment skips. The actual FunplayMcp project's Player settings and dependency manifests retained their original SHA256 hashes.
- A standalone macOS inherited-socket harness kept an intentionally leaked listener alive without broker cleanup and released it with the fix while the broker remained healthy. The four deterministic synthetic-device name regressions failed before the suffix fix and passed in both final full suites. Unity 7 and Windows were not independently live-tested by the maintainer; the reported Windows Script Updater crash still needs confirmation on that exact Editor/platform.
- Contributor-reported validation from PR #60, before maintainer integration: macOS, same source referenced by two projects, Unity 6000.3.13f1 (legacy Input Manager, no TMP resources imported) and Unity 7000.0.0a12 (Input System, ugui 7.0). Full `Funplay.Editor.Tests` EditMode runs:

  | | unmodified v0.7.3 | this change |
  |---|---|---|
  | Unity 6000.3.13f1 | 788 passed / 2 failed | **800 passed / 0 failed** / 23 skipped |
  | Unity 7000.0.0a12 | 772 passed / 26 failed | **801 passed / 0 failed** / 25 skipped |

- Contributor-reported live checks on both editors: repeated `execute_code`, dotnet-hosted compile, and broker survival across domain reloads with zero failed requests. On Unity 7, TMP text creation was also exercised for real through the built-in settings rather than skipped.
- The Windows ShellExecute change is based on the .NET 10 / Mono / Wine sources and has **not** been run on Windows.

## [0.7.3] - 2026-10-28

### Changed

- Built-in `unity-mcp-workflow` v1.0.8 and `unity-ui-composition` v1.0.10 recommend **Active Input Handling = Both** for legacy-input-only projects that need New Input System click/drag simulation, after checking compatibility and obtaining user approval. Guidance preserves existing input consumers, EventSystem modules and bindings; Both does not inject synthetic input into legacy `UnityEngine.Input` polling.
- Both Skills recommend **Player > Run In Background** when background verification is needed, with user approval. The linked execution-trust reference distinguishes persistent Player settings, runtime overrides, actual PlayerLoop progression and Input System background/focus policies. Editor execution is not diagnosed from that checkbox alone, and background execution is not claimed as input acceptance or mobile background support. Explicitly authorized temporary verification scopes retain their owned cleanup/restoration requirements.
- Short shared recommendations reach all six supported client targets; detailed setup, restart/reconnect, compatibility and focus checks remain in the conditional reference. Existing managed Skills installations receive the usual update notice. No tools, dependencies or automatic project-setting mutations are added: Core remains 40 and Full remains 185 across 43 modules.

### Fixed

- The owned drag-cleanup test keeps its temporary in-memory InputSettings through the final Play Mode exit, instead of restoring focus restrictions before starting that last gesture. This removes a background-window test failure without weakening its cleanup assertions or changing production input policies/project settings.

### Pull requests and issues

- Implements the user's direct suggestions about dual input backends and background verification. No numbered GitHub issue is closed or PR merged by this release.

### Validation

- All **824 EditMode cases passed** with zero failures/skips in the owned, graphics-enabled FunplayMcp Unity 2022.3.62f3c1 / Input System 1.14 session on macOS, including 141 Skills-related cases and all 27 drag cases. Skills export preserves an existing legacy-only/background-disabled configuration and package manifest byte-for-byte; the actual test project's Player settings and dependency manifests also retained their original SHA256 hashes.
- All six client targets were exported: ten SKILL.md files passed the skill validator, two Cursor rules retained their metadata, and all 30 relative reference links resolved. The .NET 8 v0.7.3 bridge passed version, Content-Length UTF-8 framing, empty HTTP 202 notification and project-scoped path checks against an isolated local HTTP fixture. Other platforms and Unity versions are not claimed as live-tested.

## [0.7.2] - 2026-10-26

### Fixed

- `simulate_mouse_drag` now presses, moves, holds at the destination and explicitly releases across actual Dynamic PlayerLoop frames. `duration` is real unscaled movement time instead of synchronous interpolation count. The existing tool supports an owned mouse or single-touch New Input System device, with no hardware mutation, manual input updates, business callbacks or silent legacy-input fallback.
- Drag receipts use the existing `get_task` input status path, retain bounded position/frame/clock evidence and keep application acceptance unknown. Idempotent request keys recover lost starts without replay; the original drag tool cancels its own tasks. Cancellation, timeout, pause, changed geometry/update mode, Play exit and reload release owned resources; failed cleanup remains explicit. Custom tool exposure is checked against each input task's originating tool.

### Compatibility

- Existing drag coordinates, screenshot mapping and button arguments remain available. `duration` now controls real movement time (0.05..10 seconds); invalid values fail instead of being silently clamped. Short MCP calls briefly wait for completion, while longer gestures return an `input:<id>` task rather than claiming that a completed drag was already dispatched. The tool definition, server instructions and workflow documentation describe status, cancellation and pointer-device selection. No tool was added: Core remains 40 and Full remains 185 across 43 modules.
- New Input System Dynamic updates and an unpaused, advancing PlayerLoop are required. Mouse and single touch are explicit synthetic devices, not hardware or legacy `UnityEngine.Input` injection. Project focus/background input policies are preserved; a disabled device is reported instead of silently changing settings. The pictured game's actual merge result still requires verification in that project.

### Pull requests and issues

- Addresses the user's report that a merge-style continuous drag could not be completed through MCP. No numbered GitHub issue or PR is closed or merged by this release.

### Validation

- All **818 EditMode cases passed** in the owned, graphics-enabled FunplayMcp Unity 2022.3.62f3c1 / Input System 1.14 test session, including 27 new drag cases. Actual Update consumers observed mouse left/right/middle and single-touch start/intermediate/target/release states, including `timeScale=0`; an isolated uGUI fixture received BeginDrag, Drag, Drop and EndDrag. Owned temporary InputSettings isolate tests from other foreground Editors without modifying project input assets; the production tool never changes those policies.
- Real project-scoped HTTP MCP checks retained 40 Core tools, completed short mouse/touch drags in the initiating response, recovered task IDs by request key, cancelled without coordinates, and interrupted/cleaned a gesture during an actual script reload. The fixture/settings were restored, no owned synthetic devices remained, and the Editor returned to Edit Mode. This verifies input delivery, not the pictured game's board logic, legacy polling, physical-device provenance or other Unity/package versions.

## [0.7.1] - 2026-10-26

### Added

- Project-scoped HTTP endpoints, including Broker forwarding, and verified project/Editor-session guards on tool mutations. Legacy root URLs remain readable; writes require the `expected_context` token from an independently verified initialize response. JSON/image evidence includes identity metadata. Broker protocol v5 replaces older brokers when the package starts.
- Passive PlayerLoop frame/clock evidence separates Editor import/compile/mode readiness, scaled-time pause, actual Update progress and application acceptance. Recording receipts distinguish encoded captures from observed gameplay frames.
- Strict mouse routes for EventSystem, direct-button, physics and cross-frame synthetic New Input System input. Explicit routes never silently fall back; unsupported legacy polling injection fails without patching game input. Input jobs use `get_task(kind=input)` and own only their synthetic device.
- Five low-frequency Full tools: `verification_scope`, `patch_serialized_reference`, `inspect_render_bindings`, `save_verification_evidence`, `read_verification_evidence`. Core remains 40; Full has 185 tools across 43 modules. Scoped verification uses the actual authored scene, bounded ownership and compare-before-restore cleanup; `get_task(kind=verification)` is observation only. Serialized reference transactions require exact preconditions, disposable-copy preflight, untouched PPtr-slot comparisons and verified byte recovery. Rendering inspection traces actual shared slots, particle trails and camera/canvas context without instantiating materials. Persisted checkpoints reuse hash-validated static inputs only, never current runtime observations.
- Recording frame extraction can explicitly opt into an already-installed ffmpeg when the Unity decoder is unavailable. It uses no shell or network protocols, never installs dependencies, enforces existing time/frame/dimension limits and reports presentation timestamps, PNG/source hashes and executable provenance.

### Changed

- The MCP Server window reuses the existing blue Project Skills notice card to flag a selected client's legacy, unbound endpoint; it does not add a second banner. Connection and Skills guidance share one card with a single **Reconfigure MCP + Skills** action and client-reconnect instructions. It uses the existing combined configuration/managed-Skills workflow; clients without Skills support explicitly offer MCP only. Resolving one concern preserves the other. The status no longer labels those old entries as configured; unreadable configuration files disable the action and show a review message without breaking the window or offering an unverified rewrite.
- Built-in workflow v1.0.7 and UI composition v1.0.9 separate compile/resource/input/render/end-to-end acceptance and add conditional execution-trust guidance. A confirmed blocking native Unity modal that MCP cannot handle may use computer use for that modal only, followed by identity/state readback; consequential save/discard/overwrite/install/security choices still require existing authority.
- Recovery hints use the actual enabled/exposed readers; custom allowlists remain authoritative. Capability discovery reports decoder/input backend availability separately from exposure. Task revisions exclude live frame-clock counters.

### Compatibility

- Existing pinned ports are preserved, but generated URLs now include the project identity. Re-run **Reconfigure MCP + Skills** in the existing blue notice card, then reconnect/restart the client. Old unbound URLs still support reads; writes require `expected_context` from an independently verified intended Editor. These guards prevent accidental misrouting, not authentication. See [migration details](Documentation~/execution-trust.md).

### Fixed

- Keyboard press/combo tools are no longer misclassified as read-only.
- Native initialize/tool-result identity metadata is serialized as structural dictionaries rather than a DTO type-name string. Identity is cached on the Editor thread before transport startup so pooled status reads do not perform first-use Unity API access.

### Pull requests and issues

- Implements direct user feedback from the supplied restoration retrospective and MCP setup-window review. No GitHub PR is merged or issue closed by this release.

### Validation

- All **791 EditMode cases passed** in the graphics-enabled FunplayMcp Unity 2022.3.62f3c1 Editor on macOS, with zero failures or skips (61 cases added over v0.7.0). Coverage includes actual PlayerLoop input edges, reference-preserving transactions with 168 slots/unresolved subassets, render-material non-instantiation, checkpoint invalidation, native/external decoder pixels/timestamps, Broker routing, structural native metadata and 52 connection/Skills notice cases. The external decoder was supplied only in an isolated test environment; no system or Unity package dependency was added.
- Real HTTP MCP checks verified identity guards, 40 Core / 185 Full tools, runtime render bindings, recording/frame extraction and scoped cleanup. The v0.7.1 .NET 8 bridge additionally completed initialization, tool discovery and a real read-only tool call against the intended Editor, and preserved missing/stale/wrong-project rejections. Content-Length UTF-8 framing and empty HTTP 202 notifications were verified without spurious replies. Owned sessions returned to Edit Mode/Core; unrelated Editors were untouched.
- Both built-in Skills were exported for all six client targets. Ten SKILL.md files passed the skill validator, two Cursor rules retained metadata, and all 30 relative reference links resolved. The single blue-card/combined-action layout was also captured and visually verified in the actual Unity window. Windows and other Unity versions are not claimed as live-tested.

## [0.7.0] - 2026-10-08

### Changed

- Built-in `unity-mcp-workflow` v1.0.6 and `unity-ui-composition` v1.0.8 integrate selected lessons from [Unity's official GitHub plugin 0.1.8-beta](https://github.com/Unity-Technologies/unity-agent-plugin/tree/cf6b2da24e424b0a60d560a57f39f676cb6f79f3). Four independently authored, linked references cover UI framework routing, safe Sprite importer edits, TMP/font/localization verification and asynchronous package readiness. Substantial conditional guidance is loaded on demand instead of inlining the official skill catalog.
- UI guidance distinguishes uGUI, UI Toolkit and IMGUI per target screen; Sprite edits preserve source coordinates, surviving sprite IDs and supported name/file-ID mappings; TMP guidance checks persisted font/material/atlas assets and project-appropriate font strategies. Requested localization includes authored and code-composed strings, locale-identifier mapping, persistent binding readback, explicit coverage/gap counts and visual checks.
- Package guidance separates requested, resolved and loaded dependencies, gates APIs against the actual Unity/package version, avoids main-thread UPM busy-waits and uses current Editor readiness before proceeding. Unity 2022.3 support, MCP-first operation, project text conventions, prefab-first authoring, design fidelity and existing safe-area policy are retained. No tools or dependencies are added: Core remains 40, with 180 tools across 42 modules in the full catalog.
- All six Project Skills targets export the supporting references. Missing or outdated references trigger the existing update notice even if the entrypoint is current. Sync rejects user-owned reference destinations before writing configuration, preserves user notes during updates, and removes only owned generated files when disabling skills.

### Fixed

- Screenshot readback preserves the caller's active render target before `Graphics.Blit` changes it. The temporary readback texture is unbound before release, avoiding `Releasing render texture that is set to be RenderTexture.active!` warnings and leaving the previous target intact.

### Pull requests and issues

- Includes merged [PR #59](https://github.com/FunplayAI/funplay-unity-mcp/pull/59): screenshot active render target restoration. Thanks [@MoLing14725](https://github.com/MoLing14725).
- No GitHub issues are closed by this release. Skill integration addresses direct user feedback.

### Validation

- All 730 EditMode cases passed in the graphics-enabled FunplayMcp Unity 2022.3 Editor on macOS (0 failures/skips), including 67 new reference-export, upgrade and ownership-protection cases. The test project uses a saved clean scene and imported TMP Essential Resources; these test resources are not added to the plugin package.
- All six client targets were exported: ten SKILL.md files passed the skill validator, two Cursor rules retained their built-in/version metadata, and all 24 relative reference links resolved. The .NET 8 v0.7.0 bridge was packed and verified for Content-Length framing, empty HTTP 202 notifications and subsequent request replies against a local HTTP fixture. Windows and other Unity versions are not claimed as live-tested.

## [0.6.10] - 2026-10-04

### Fixed
- Fixed [Issue #58](https://github.com/FunplayAI/funplay-unity-mcp/issues/58): Broker Mode preserves the request handler's empty notification result and returns HTTP 202 with no body. Initialization, cancellation and custom notifications no longer produce an invalid JSON-RPC reply with `id: null`, allowing strict MCP clients such as Codex to finish their handshake. Normal JSON replies and SSE tool-list-change delivery retain their existing behavior.
- Internal Broker protocol v4 replaces existing v3 processes on the same port when the upgraded package starts, so the corrected HTTP response behavior does not depend on manually stopping an old Broker.

### Changed
- Built-in `unity-ui-composition` Project Skill v1.0.7 makes reference-resolution priority explicit: user requirements or design specifications take precedence, existing projects retain their established baseline, and new portrait projects use the supplied full-page design image's dimensions when no resolution is specified. The `1080 x 2340` fallback applies only when no design image is supplied; conflicting or cropped references require clarification. All six skill targets receive the guidance, and existing installations are marked for an update.
- UI composition prioritizes complete, saved page prefabs over runtime hierarchy construction. Safe-area guidance now preserves design spacing and existing project handling without proactively adding adaptation scripts, containers or extra insets; new adaptation requires an explicit request or confirmation of a demonstrated overlap.

### Validation
- All 661 EditMode cases passed in the graphics-enabled FunplayMcp Unity 2022.3 Editor on macOS (0 failures/skips). Regression coverage includes empty HTTP 202 acknowledgements for initialized/cancelled/custom notifications with JSON and SSE Accept headers, subsequent JSON tool discovery and SSE tool responses, pending tool-list-change preservation, and replacement of a previous-protocol Broker on the same port. Project Skills coverage verifies the shared UI guidance across all six targets and upgrades from UI skill v1.0.6 without changing the workflow skill.
- A real MCP TypeScript SDK v1.32.0 client completed initialization against the actual Unity Broker, discovered 40 exposed tools, read the FunplayMcp project resource and successfully called a read-only tool. Initialization/cancellation/custom notifications returned empty HTTP 202 responses. The packaged .NET Content-Length stdio bridge also completed initialization, notifications, tool discovery and tool invocation without emitting spurious notification replies. Windows and other Unity versions are not claimed as live-tested.

### Pull requests and issues
- Fixed [Issue #58](https://github.com/FunplayAI/funplay-unity-mcp/issues/58). No pull requests are merged in this release.

## [0.6.9] - 2026-09-17

### Added
- Shared read-only `get_task` receipts across Editor preparation, UI audits/previews, recording/frame extraction and Test Runner jobs. MCP short-completion waits and bounded state-change waits reduce round trips; stable revisions ignore frame/scan counters, unchanged phases recommend capped backoff, and interrupted HTTP waits never restart/cancel/clean tasks. Native IDs, recovery keys, payloads and legacy readers remain supported.
- Durable `prepare_editor` operations with status/list/cancel tools, request-key idempotency, phase/error history, deadlines, overlap protection and domain-reload recovery. Current readiness is separate from historical success; arbitrary mutating calls are never replayed.
- Read-only, bounded `audit_ui` jobs for scene/selection/prefab/saved-scene scopes. Findings cover Sliced borders, missing scripts/references, required bindings, invisible raycast targets, live text overflow, clipping and layout ownership, with contextual warnings, project rules, suppressions and explicit incomplete results.
- Structured component/property searches with stable pagination; batch Image/Sprite/importer inspection and reverse dependencies; full project type/assembly lookup; capability discovery distinguishing available from exposed tools. Setters return actual values and persistence/affected-asset provenance.
- Shared capture/recording/input geometry, `get_visual_coordinates` and `get_object_screen_bounds`. Resized screenshot coordinates map into render pixels; stale, reloaded or changed geometry is rejected. Inline images retain native MCP image blocks plus metadata.
- Project UI configuration and prefab templates through `get_ui_defaults`, `configure_ui_defaults` and `create_project_ui`, also used by existing canvas/button/text creation. Verified project conventions select TMP/legacy and input modules; new projects prefer TMP. Fonts/material atlas compatibility, missing resources and ambiguous template labels are validated before mutation. Existing prefab bindings and EventSystems are preserved.
- Explicit and automatic click/drag/scroll recording markers, `simulate_ui_scroll`, asynchronous native keyframe extraction and image retrieval. Receipts include actual presentation timestamps, geometry, interruption/cleanup state and historical recording identity.
- Durable UI preview start/status/end tools using real prefabs or copied scene templates. Saved clean original scenes, selection and supported Game View settings are restored with readback; unrelated/dirty/user-edited state is protected and only owned temporary assets are removed. Business data and side effects remain project responsibilities.

### Changed
- The catalog contains 180 tools across 42 modules. Default Core exposes 40 tools (35 in v0.6.8, curated down from the intermediate 57-tool development set); legacy status/compile/Play APIs, history, project-default configuration, preview management, explicit markers and specialized diagnostics remain in Full. Existing custom lists stay authoritative. Unified status reads enforce enabled/exposed per-kind capabilities; cancellation and cleanup remain separate operations.
- Built-in `unity-mcp-workflow` v1.0.5 and `unity-ui-composition` v1.0.6 guide all six supported skill targets through structured inspection, editor preparation, audits, prefab authoring, coordinate-aware evidence and preview restoration. Both remain built-in, not optional.
- Both built-in skills and server initialization share MCP-first UI authoring/review guidance: supported Unity operations use MCP; desktop computer use is limited to confirmed capability gaps or explicit user requests. Missing exposure and temporary reload/disconnection are distinguished from unsupported functionality, without bypassing custom allowlists.
- Preview status uses runtime-safe scene reads in Play Mode; Game View zoom is restored against the original resolution's constraints and verified after repaint. Corrupt operation journals fail closed without preventing diagnostics.

### Compatibility
- The new Core defaults replace separate compile/Play/status choices with `prepare_editor` and `get_task`. All original APIs remain available in Full or an explicitly customized exposure list. Update the built-in Project Skills so clients use the new workflow; configured custom lists are not overwritten.

### Pull requests and issues
- No GitHub pull requests were merged or issues closed by this release. It addresses direct user feedback on UI authoring, verification/recovery costs, MCP-first operation and tool-selection overhead.

### Validation
- All 653 EditMode cases passed in the graphics-enabled FunplayMcp Unity 2022.3 Editor on macOS (0 failures/skips; 215 cases added over v0.6.8). Native MCP calls verified single-response small audits, recording/frame waits, preview ID ownership and restoration, shared Test Runner status, Core permission guards and a busy Editor returning an explicit unknown outcome within its initial-read budget. Compact default-tool definitions decreased from 44,938 to 36,105 characters compared with the intermediate development set (about 20%); this measures schema size, not billed token savings.
- Real MCP validation also covered compile failures/reload recovery, Play transitions with domain reload on/off, TMP prefab/input creation, resized and camera-viewport clicks, scroll readback, native recording markers/keyframes and preview restoration.
- Both built-in skills were generated for all six targets; ten SKILL.md files passed validation and two Cursor rules retained their metadata. Test-owned resources were moved out of Assets with recoverable backups, and the original clean scene/window/settings restored. Windows and other Unity versions are not claimed as live-tested.

## [0.6.8] - 2026-09-16

### Changed
- Built-in `unity-ui-composition` Project Skill is now v1.0.5. Sliced Image guidance requires checking the displayed Sprite's border, choosing pixel insets from the actual artwork, applying and reading back source Sprite import settings, and verifying resized corners and edges. It covers Single/Multiple sprites, atlas sources, and shared-asset scope; existing skill installations are detected as needing an update.
- Design-reference guidance now maps multiple images to individual screens and states, checks visible details against actual Unity captures, and asks focused questions about material ambiguity after inspecting the references and project assets. Preserving an existing prefab is not a reason to retain visual mismatches; approximations, unresolved differences, and unverified screens must be disclosed rather than reported as a complete match.

### Validation
- Skill upgrade regression coverage verifies that all six supported client targets update the UI skill while leaving the unchanged workflow skill current and clearing the skills-update notice.
- All 438 plugin EditMode cases passed: 421 in batch mode and the remaining 17 Recent Activity UI cases in the interactive FunplayMcp Editor. Generated skill documents and Cursor rule metadata were also validated.

### Pull requests and issues
- No GitHub pull requests were merged or issues closed by this release. These improvements address direct user feedback about Sprite borders and design-reference fidelity.

## [0.6.7] - 2026-09-07

### Added
- **Funplay > MCP Settings > Recent Activity** now includes a per-project **Expand all entries by default** preference. It is enabled by default for new and previously unconfigured projects, persists across Editor reloads (including an explicit off choice), and updates the open panel immediately without restarting MCP. Manually expanded or collapsed rows retain their state until the panel is reopened.

### Changed
- Built-in `unity-mcp-workflow` and `unity-ui-composition` Project Skills are now v1.0.4. Recording guidance covers the asynchronous `record_game_view` start/status/stop lifecycle, recording IDs, finalized local-file readiness, platform and Play Mode requirements, and interrupted or inaccessible clips. UI guidance distinguishes static screenshots from short recordings for transitions and interaction sequences, without treating recording as audio or performance validation. All supported skill targets, including Cursor rules, receive the guidance and existing installations are detected as needing a skills update.
- The MCP Server window's Recent Activity panel supports collapsing entries to one-line summaries by clicking their headers, and reopening them from either the header or summary. With **Expand all entries by default** disabled, history is collapsed and only the latest result expands automatically; manually expanded or collapsed rows keep their state as new entries arrive. Summaries resize with the panel's available width in both directions, and hovering either the header or summary consistently shows the same formatted, multi-line detail text.

- Collapsed summaries use the human-readable formatted result instead of raw JSON and retain text beyond the compact resource summary's 200-character limit, while keeping the existing 4,000-character display bound. Plain-text results use that same display budget.
- Detail controls and screenshot textures are created only when a row expands and released when it collapses, is cleared, or is evicted. The panel mirrors the activity log's bounded capacity, and queued callbacks cannot resurrect cleared rows or duplicate rows after a rebuild.

### Pull requests and issues
- Merged [PR #57](https://github.com/FunplayAI/funplay-unity-mcp/pull/57): collapsible Recent Activity, with a persistent expand-all preference, readable summaries, lazy detail loading, resource cleanup, and Editor UI regression tests.
- No GitHub issues were closed by this release.

### Contributors
- Thanks [@dehuaichendragonplus](https://github.com/dehuaichendragonplus) for PR #57.

## [0.6.6] - 2026-09-07

### Added
- `record_game_view` is a default-core tool for asynchronous, silent Game View MP4 recording on macOS and Windows Editors. Start a bounded recording, perform interactions, then poll status or stop early; the finalized local-file receipt includes the recording ID, dimensions, frame count, elapsed time, size, stop reason, and errors. Captures include overlay UI, preserve wall-clock frame timestamps, and use Unity's built-in encoder without a Recorder dependency. Exiting Play Mode or reloading scripts finalizes and releases recording resources, with the receipt retained across domain reloads.
- **Antigravity** is now a one-click client-config and Project Skills target. Configuration uses the workspace-local `.agents/mcp_config.json` with `mcpServers` / `serverUrl`, following the [current Antigravity MCP format](https://antigravity.google/docs/mcp/). MCP config, `.agents/skills/`, and the managed `AGENTS.md` block share the nearest Git root (or Unity project directory outside Git). Existing global entries are reported without being rewritten, and configuration never silently falls back to global scope.

### Fixed
- Endpoint matching and rename cleanup use the target's endpoint key, including Antigravity's `serverUrl`, so reconfiguring a renamed project retires its recorded previous entry without deleting other servers.
- Antigravity instruction paths and version checks agree with its workspace Skills location for nested Unity projects. Platform toggles preserve shared instructions and user-authored text; configuring another Unity project without Antigravity no longer deletes workspace Antigravity Skills. Another project's managed workspace guidance is protected from replacement.

### Pull requests and issues
- [PR #56](https://github.com/FunplayAI/funplay-unity-mcp/pull/56): Antigravity client configuration and Project Skills support, with workspace isolation and shared-instruction fixes.
- No GitHub issues were closed by these changes.

### Contributors
- Thanks [@dehuaichendragonplus](https://github.com/dehuaichendragonplus) for PR #56.

## [0.6.5] - 2026-09-03

### Added
- The Claude Code project-guidance block Funplay writes into `CLAUDE.md` now tells the agent to check whether an unreachable `funplay-*` MCP server entry actually matches this project's own before treating Funplay as broken. Claude Code's connection check surfaces every registered server on the machine regardless of which project a session was opened in, so once two Funplay-enabled projects have each been configured (0.6.3's project-scope fix), a session in one project will still see the other project's entry reported as "Failed to connect" whenever that project's Editor isn't open -- correct routing does not change what a session's health check displays. Nothing about scoping changes here: this plugin still has no way to prove another project's entry is safe to delete, so the fix is putting that explanation where an agent is most likely to read it before mistaking a different project's disconnected entry for its own.
- The MCP Server window now shows a compact Project Skills notice for the currently selected supported client when its skills have not been installed or its managed files are missing, conflicting, or out of date. The notice links directly to the Project Skills window and stays hidden for unsupported clients and fully up-to-date installations.

### Changed
- `unity-ui-composition` Project Skill v1.0.3 now reproduces explicitly designed text outlines, shadows, glows, face dilation, softness, and related effects through `TextMeshProUGUI` and TMP shader material controls when TMP is the project's established text system. It uses `outlineColor` and `outlineWidth` for simple outlines, prefers approved or deliberately scoped material presets for other effects, and avoids unintentionally restyling unrelated labels through a shared `fontSharedMaterial`.

### Pull requests and issues
- Merged [PR #55](https://github.com/FunplayAI/funplay-unity-mcp/pull/55): clarified generated Claude Code guidance so an offline `funplay-*` entry belonging to another Unity project is not mistaken for this project's MCP server failing.
- No GitHub issues were closed by this release.

### Contributors
- Thanks [@dehuaichendragonplus](https://github.com/dehuaichendragonplus) for PR #55.

## [0.6.4] - 2026-08-31

### Added
- **DeepSeek Harness** is now a first-class client for both the MCP client config panel and Project Skills. Its MCP entry is written as a clearly-delimited managed block into every existing DSH profile's `cordis.patch.yml` (`~/.dsh/profiles/<profile>/`), because DSH selects its composition per launch via `--profile` and exposes no single "active" profile to target from outside; a fresh install with no profile at all seeds the default `web` one. A newly created profile's patch file holds `[]` as its placeholder body -- a complete flow sequence acting as the document root -- so that placeholder is dropped rather than appended to: leaving it in front of a block sequence produces YAML that DSH refuses to parse, and it exits rather than starting with the rest of the patch layer ignored. The block wraps one loader-patch item — `id: mcp-<key>`, `name: '@deepseek-ai/dsh-mcp-client'`, `config: {serverName, transport: streamable-http, url}` — using the same project-scoped entry key and hash-collision rules as the other clients, so tools surface as `mcp__<key>__<tool>`. Everything outside the managed span is preserved byte-for-byte on reconfigure, deleting the block by hand uninstalls cleanly, a previously recorded key's stale block is retired on rename (a managed block under the preferred name that points at this editor's current URL counts as our own write receipt, so losing the machine-local recorded name cannot make the next Configure mistake our own entry for another project's and add a hash-suffixed second block beside it), and any hand-written `dsh-mcp-client` entry reusing our `serverName` outside the block is surfaced loudly instead of silently breaking DSH (duplicate `serverName` values make it reject the later instance at load). As a skills platform ("dsh"), `SKILL.md` bundles are written to `<gitRoot>/.dsh/skills/` — DSH resolves its own project root by walking up to the nearest `.git` before scanning that rank-100 root, so in this monorepo layout writing under the Unity project folder would be silently never discovered — while the shared `AGENTS.md` managed block (which DeepSeek Harness reads natively through its agent-instructions loader) now stays up whenever Codex, OpenCode or DSH is enabled, and its wording gained the `.dsh/skills/` bullet with the previous renderings kept in the legacy-migration variant list.
- **OpenCode** is now a first-class client for both the MCP client config panel and Project Skills. Its MCP entry is written to this repository's own `.opencode/opencode.json` (`{"type":"remote","url":...,"enabled":true}` under `mcp`) rather than the global `~/.config/opencode/opencode.json`: OpenCode merges every config location it finds and discovers the project file by walking upward from the directory the session started in, so a file at the repository root is reachable from anywhere inside the repo while a global entry would be visible to *every* OpenCode session on the machine — the same cross-project leak project-scoping the Claude Code entry fixes below. Project Skills write `SKILL.md` files to `.opencode/skills/` -- OpenCode documents both spellings for its project directories (`agent(s)`, `command(s)`, `plugin(s)`, `skill(s)`), and the plural is the form its own config example and skills paths use -- and share the `AGENTS.md` managed block with Codex, since both clients read that file natively: the block is written while either platform is enabled and removed only when both are disabled.

### Changed
- `unity-ui-composition` Project Skill v1.0.2 now inspects and follows each project's prevailing `UnityEngine.UI.Text` or `TextMeshProUGUI` convention, defaults new projects to `TextMeshProUGUI`, preserves existing text component types during unrelated UI work, prohibits adding `Outline`, `Shadow`, or similar mesh effects as unrequested decoration, makes authored prefabs the default for reusable user-facing UI, and retains the bind-before-enable lifecycle guidance only for exceptional runtime-created `TMP_InputField` controls.

### Fixed
- The client config panel no longer rewrites a JSON config file whose contents its writer cannot reproduce. The whole file is re-serialized from a strict-JSON parse, so a config carrying JSONC comments — legal in OpenCode's `opencode.json` and VS Code's `mcp.json`, both of which are read with real JSONC parsers — stopped the key scan at the comment and silently dropped every key past it (providers, models, keybinds, agents) on write, behind a "configuration written" dialog. Such a file, and any file that does not parse as a JSON object, is now left untouched with an error naming the entry to add by hand. The same guard covers the unattended startup migration below, which rewrites `~/.claude.json` the same way but cannot ask: it migrates nothing rather than truncate a commented file.
- `capture_scene_view` now accepts `include_ui` (default `true`) and composites active Screen Space Overlay canvases from the current Scene or Prefab Stage while preserving an opt-out for the previous camera-only capture. Canvas render mode, camera, and plane distance are restored exactly after capture, including exceptional paths, so taking a screenshot does not dirty or mutate the UI being inspected.

### Pull requests and issues
- Merged [PR #53](https://github.com/FunplayAI/funplay-unity-mcp/pull/53): added first-class OpenCode and DeepSeek Harness configuration and Project Skills support, including the JSONC rewrite safety guard.
- Fixed and closed [Issue #54](https://github.com/FunplayAI/funplay-unity-mcp/issues/54): `capture_scene_view` now captures Canvas UI by default and supports `include_ui=false`.

### Contributors
- Thanks [@dehuaichendragonplus](https://github.com/dehuaichendragonplus) for PR #53.
- Thanks [@solaceyyyy](https://github.com/solaceyyyy) for reporting Issue #54.

## [0.6.3] - 2026-08-27

### Added
- One-Click MCP Configuration now supports Kimi. Current Kimi Code installs receive a project-local `.kimi-code/mcp.json` entry so one Unity project's tools do not appear in unrelated Kimi sessions; machines detected with only the legacy Kimi CLI data directory continue to use `~/.kimi/mcp.json`.

### Changed
- Recent Activity now turns valid JSON responses into a bounded human-readable message/details view: standard protocol fields such as `success` are hidden, object keys become blue labels, values use distinct readable and status-aware colors, arrays become numbered items, and raw braces and quotes are omitted. Compact MCP resource summaries and plain-text responses remain unchanged, while complete legacy JSON rows are upgraded when the panel renders them.
- NuGet releases now use GitHub OIDC Trusted Publishing with a short-lived credential, and the GitHub Release carries the exact `.nupkg` consumed by that workflow, removing the long-lived API key from the normal release path.

### Fixed
- The Claude Code entry the client config panel writes now goes into that project's `projects["<path>"].mcpServers` section of `~/.claude.json` instead of the file's top level. Claude Code applies the top level to every session on the machine regardless of which project it was opened in, so once two Funplay-enabled projects had both been configured, whichever project's Unity Editor happened to be running would have its tools exposed in an unrelated project's session too — indistinguishable from that project's own entry since both use the `mcp__funplay-<slug>__*` namespace. Per-project naming (0.6.0) made a *call* to the wrong editor structurally impossible, but did not stop a *session* from seeing (and using) the wrong editor's tools in the first place; project-scoping the entry does. Other clients here (Cursor, VS Code, Trae, Kiro, Codex) have no equivalent scoping concept in their config file and are unaffected. The panel also now flags any `funplay`/`funplay-*` entry still sitting at the config's top level as a leftover to remove by hand, since those predate this fix and are not deleted automatically.
- A project already configured under the old top-level scheme no longer depends on someone reopening the Funplay panel and clicking Configure again to stop leaking: on editor startup, `RootScopeServices` now calls a one-time, session-gated migration that moves *this project's own* previously-recorded Claude Code entry (and only that entry — proven by the same "did we record writing this key" check `RemoveSupersededFunplayEntries` already uses, so another project's entry or a hand-repointed one is never touched) from the top level into its `projects["<path>"]` scope. It runs once per Editor process (not every domain reload — `~/.claude.json` can be multi-megabyte) and requires no action from the developer.
- The `projects["<path>"]` key used for the fixes above was, until now, this Unity project's own directory (`Path.GetDirectoryName(Application.dataPath)`) — wrong whenever the git repository root sits *above* the Unity project folder (a monorepo layout, where the Unity project lives in a subdirectory of the git repo rather than at its root). Verified against the official `claude mcp add --scope local` CLI: run from the Unity project directory in such a layout, it writes to `projects[gitRoot]`, not `projects[unityProjectPath]`. Writing to the Unity project path therefore silently wrote to a key Claude Code never reads for that session — the config and the running server both looked correct, but the tools never appeared in a real session. `GetProjectScopeKeyPath()` now walks upward from the Unity project directory looking for a `.git` entry and uses that ancestor instead, falling back to the Unity project path only when no `.git` is found. The self-heal migration was extended to also lift an entry stuck at this now-corrected-away key (in addition to the top-level case above), so an already-affected project fixes itself on its next Editor startup with no action required.
- The automatic Claude Code migration now preserves an entry already present in the correct destination, removes matching loopback leftovers from both obsolete scopes in one pass, refuses to replace malformed or foreign destination structures, and leaves invalid JSON, non-Funplay keys, and hand-repointed non-loopback entries untouched. It writes through a same-directory temporary file only when the source content is still unchanged, then atomically replaces the original, preventing an interrupted or concurrent update from corrupting `~/.claude.json`.

### Contributors
- Thanks @dehuaichendragonplus for identifying and implementing the Claude Code project-scope fix in #52.

## [0.6.2] - 2026-08-11

### Changed
- `unity-ui-composition` Project Skill v1.0.1 is now built in and installed for every configured AI platform instead of requiring an optional selection. Existing v0.6.1 manifests that list it as optional are normalized automatically.

### Fixed
- `capture_game_view` now requests Game View repaints and waits for fresh Editor frames before reading Unity's internal RenderTexture, preventing consecutive captures from returning a previously rendered frame.

## [0.6.1] - 2026-08-11

### Added
- Added the optional `unity-ui-composition` Project Skill for responsive portrait and landscape uGUI work, with component selection guidance, safe-area and aspect-ratio patterns, prefab-preserving edits, performance rules, validation matrices, and links to official Unity documentation.

### Changed
- Project Skills v1.0.3 now preserve existing UI and GameObject prefab hierarchies by default, modifying only the required objects, components, and serialized fields unless a full rebuild is explicitly requested.
- Codex and Claude generated `SKILL.md` files now keep version and platform details in the managed marker and Metadata section so their YAML frontmatter follows the standard Skill schema.

## [0.6.0] - 2026-08-10

### Added
- Two Unity editors opened on different projects can now both serve MCP. **Existing projects are unaffected by the upgrade**: a settings file written by an earlier version keeps its port, now recorded as an explicit pin, so nothing moves and no client config has to be rewritten. New projects (and any project that clicks **Use Per-Project Port**) derive their port from the project path (`FunplayProjectIdentity`, mapped into 20000-29999 — above the crowded 8000-9000 developer-tool band and below the ephemeral ranges the OS allocates from), so projects no longer all aim at one shared default port. Derivation is a pure function of the path, so a project keeps its port across restarts and a client config entry stays valid. If the resolved port turns out to be held by something else — another project whose derived port collided, or an unrelated process — the transport (and, in broker mode, the broker) moves to a free port near it, warns, and reports the port it actually bound. The fallback is never persisted to disk (the port is re-derived on every start and a stored fallback would outlive the conflict), but it is remembered in SessionState for the rest of the editor session: after a domain reload the transport skips the long teardown-retry window for a port it already knows is foreign-owned (instead of re-paying ~10s of MCP outage per recompile) and re-binds the same fallback port first, so a client connected to it survives reloads. In broker mode a broker already healthy on a fallback port is kept rather than restarted while the requested port stays occupied, so domain-reload survival is unaffected; "port is held" decisions use a bind probe rather than a connect probe, so a port reserved without accepting connections cannot be misread as free. Out-of-range ports (0 or > 65535) release the pin instead of being stored as unbindable values.
- Client config entries are now named per project after the **project directory** (`funplay-<folder>`, for example `funplay-love-town`) — not `Application.productName`, which is often left at Unity's default or set to non-ASCII text; entry names keep only ASCII letters and digits, because a client tool name is restricted to `[a-zA-Z0-9_-]` and a CJK product name produced tools a client rejects outright (a name with nothing usable left falls back to the project hash) instead of one shared `funplay` key, so configuring a second project no longer overwrites the first project's entry — and in clients that namespace tools by server it becomes structurally impossible to send a call to the wrong editor. Note that this renames the tools a client exposes (for example `mcp__funplay__*` → `mcp__funplay-love-town__*`) the next time the configuration is written. Each project records the entry name it wrote — per client target, so renaming a product cleans up every configured client, not just the first one re-run — and a later write retires only its own previous entry, never an entry another project owns. Both the JSON and TOML cleanups keep a previous entry whose URL was hand-repointed at a non-local host, TOML section headers only match at the start of a line (a commented-out header can no longer corrupt the file), and the legacy shared `funplay` entry is deliberately left alone — any project could have written it — and is instead reported in the client config panel so it can be removed by hand. Product names are truncated to keep client tool names inside their 64-character limit. Two projects that share a product name resolve to the same entry name, so the second one configured **adds a project hash automatically** — detected by finding that name already in the config without this project having recorded writing it — instead of silently replacing the first project's entry. Projects that do not collide keep the clean name (a hash would cost 7 of the 25 characters an entry name can spare, truncating names much harder and putting a hex suffix in every tool name), and the panel says when it added one. There is no setting to configure: the collision is detected, so nothing has to be predicted.
- The MCP Server window says where the port came from (pinned, derived, or a fallback bind) and keeps the port field on the port actually in play. **Pin Current Port** pins the port shown (typing it would commit no change event), **Use Per-Project Port** releases a pin, and clearing the field releases it too. The client config panel shows the entry name and URL it will write. While a fallback bind is active, one-click configuration is blocked: persisting the occupied stable port could route calls to the process that owns it, while persisting the transient fallback would leave a dead entry after restart. The panel directs the user to choose a stable free port first.

### Changed
- The **Server Port** setting now records whether a port was actually chosen. Upgrading an existing project records its current port as a pin (nothing moves, no re-configuration needed); a project with no settings file yet starts unpinned and derives its port. Typing a port pins it for that project, and a cleared field releases the pin instead of pinning the old shared default. Because upgraded projects stay pinned, two of them still contend for one port until one clicks **Use Per-Project Port** -- the port-conflict warning and the window's port hint both name that as the fix. Anything that needs to know which port a project is on must read `MCPServerService.Port`/`ResolvedPort` — both are computed live (from the running transport and the current resolution respectively), so they cannot go stale while the server is stopped and cannot keep advertising a dead fallback port after a stop; the stored setting is only the override.
- The post-domain-reload restart no longer writes the pre-reload port back into the settings file. Port resolution is deterministic, so the restart lands on the same port on its own; writing it back would persist a derived or fallback port as an explicit pin and could revert a port the user changed while the reload was in flight.

### Fixed
- A request that is in flight when Unity unloads the scripting domain is no longer reported as a server error. Disposing the editor-thread pump (`RootScopeServices` disposes the container on `beforeAssemblyReload`, and `MCPServerService` disposes it on stop) cancels queued work, so the awaiting request observed a `TaskCanceledException` and the catch-all logged `Error handling request: A task was canceled.` on ordinary recompiles and Play Mode transitions. Cancellation is now recognised as a shutdown/reload condition: it is logged through the plugin debug logger instead of `Debug.LogError`, and the client receives the retryable backend-unavailable response (`-32001`, `retryable: true`, `reason: unity_backend_reloading`) that the broker already returns for the same condition, instead of `-32603 Internal error`. Nothing in this path is cancellable per request (`HandleRequestAsync` is called with a default token and no tool raises `OperationCanceledException`), so no genuine failure is reclassified.
- LM Studio configuration now recognises the exact preferred entry and loopback URL created by its first-time deep link as ownership evidence, so a second Configure updates that entry instead of adding a hash-suffixed duplicate. Project identity also preserves path case on Unix-like platforms so distinct case-sensitive paths do not collapse to one port, and the generated MCP curl example now uses an executable `PORT=24312` assignment.

### Contributors
- Thanks @dehuaichendragonplus for the domain-reload cancellation fix in #49 and the per-project port and client configuration work in #50.

## [0.5.4] - 2026-07-27

### Added
- Added `set_prefab_property` and `set_prefab_properties` for field-level edits on regular and variant prefab assets without opening Prefab Mode. The tools require normalized `Assets/**/*.prefab` paths, reject ambiguous hierarchy/component matches unless an explicit index is supplied, write serialized fields only, save through `PrefabUtility`, synchronously reimport, and return persisted readback. Both tools are included in the default `core` profile.
- Added parameterized built-in MCP workflows for safe prefab edits, compilation checks, Play Mode recovery, serialized-reference wiring, and playable prototypes. Required and unknown arguments are validated by `prompts/get`, and prompts can best-effort embed relevant read-only Unity resources.
- Projects can register validated workflow prompts through root-level `mcp-prompts/*.md` files without forking the package. Malformed, duplicate, oversized, or reserved definitions are skipped with a visible warning; changes are loaded after an MCP server restart or Unity domain reload.
- The MCP `initialize` response now includes concise cross-client instructions for Unity serialization, object identity, compilation/reload recovery, console inspection, and screenshot transport behavior.

### Changed
- Broker protocol bumped to v3 (no client-facing wire change). A pre-v3 broker still running after a package upgrade now fails the new health probe and is replaced in place, so the stale-session sweep below takes effect immediately on upgrade rather than only after the next natural broker restart. `EnsureRunning` also waits for the port to be released after shutting down its own recorded broker, so a same-port in-place replacement (which a protocol bump triggers) completes in a single call instead of bailing as "port in use" while the just-closed socket lingers.

### Fixed
- The keepalive broker now sweeps stale attached sessions instead of remembering them forever. A crashed or force-killed editor never sends a detach, so its session lingered in the broker's attached-session set indefinitely and defeated the fast-fail gate for client requests: new requests were queued and held up to the 300s hold deadline instead of failing fast once the only backend was gone. Sessions now carry a last-seen timestamp (refreshed on attach and every pull) and are swept after a staleness window (default = the 300s hold deadline, so a domain-reload/compile gap never evicts a live-but-reloading session; overridable via `FUNPLAY_BROKER_SESSION_STALE_MS`). The sweep skips the session whose long-poll is currently parked (provably alive) and reconciles a swept session's in-flight work exactly like an explicit detach — failing still-queued requests only when no backend remains, so a dead session swept while a healthy one is connected leaves those requests for the healthy session.
- Prefab Mode save and close responses now warn when UGUI layout, TMP auto-size, or Spine components are present because edit-time derived state may be included in the full-graph save. Field-only changes can use the new asset-level setters to avoid Prefab Stage recomputation.
- MCP Server transport labels now show an in-progress state and refresh only after the service-owned settings restart settles. Transport, port, and broker-path changes no longer race a fixed two-frame refresh or start a second competing Stop/Start sequence from the window; rapid setting changes are coalesced, and disabling the server during a pending restart no longer starts it again.

### Contributors
- Thanks @dehuaichendragonplus for the stale broker-session recovery work in #47, the prefab asset-editing proposal and implementation in #45, the parameterized prompt architecture in #46, and the transport status refresh fix in #48.

## [0.5.3] - 2026-07-18

### Added
- Added additive scene lifecycle tools: `load_scene_additive`, `unload_scene`, `list_dirty_scenes`, and `save_all_scenes`. They validate project scene paths, avoid duplicate loads and save dialogs, protect dirty/last-loaded scenes, require explicit confirmation before saving multiple dirty scenes, reject ambiguous scene names, and return post-operation scene state.
- `execute_code` now returns structured CS0104/CS0433 ambiguity details. CS0104 calls can pass ordered `preferred_namespaces` to apply a type alias and retry once, with the original diagnostic line mapping preserved.
- Added bounded multi-target editing to `set_transform`, `set_active`, `set_component_property`, and `set_component_properties`. Batch selectors can resolve comma-separated identifiers or one find spec and return per-target results.

### Changed
- `get_scene_info`, `list_scenes`, `enter_play_mode`, and `exit_play_mode` now return structured state. Play Mode responses report domain-reload expectations from the project's actual Enter Play Mode options.
- All mutating batch tools, including component paste/add operations, now share the same target resolver and reject more than 100 targets before making changes.

### Fixed
- Camera inspection, domain-reload recovery, and simulated mouse clicks now return structured data. Click simulation reports the actual UI receiver, avoids duplicate Button invocation and UI-to-physics click-through, and safely handles callbacks that destroy their target.
- Scene lifecycle tools now compile on Unity 6.5 and expose the editor's strongly typed scene handles as stable numeric values in tool responses.
- Auto-detected purely numeric GameObject targets now try instance ID first and fall back to an exact object-name lookup, so objects named `2048`, `512`, and similar values remain reachable without weakening explicit `find_method=by_id` calls.
- Component property writes now return authoritative post-write values for serialized and reflection-backed members, including per-target `newValue`/`applied` data in batch responses. Mutating tools also reject conflicting target selectors, malformed boolean values, and empty property maps without modifying scene objects.
- Profiler sessions now start every persistent `ProfilerRecorder` instead of leaving them idle. Editor rendering counters use current Game View `UnityStats` values rather than misleading recorder zeroes, while unsupported, stopped, and warming-up states are reported explicitly; Unity 6.4+ marks only the removed Batches statistic unavailable.

### Contributors
- Thanks @dehuaichendragonplus for trustworthy Editor profiler counter reporting in #37, numeric target routing in #38, structured tool responses in #39, type-ambiguity diagnostics in #40, additive scene lifecycle work in #41, and multi-target editing and component write-back work in #42.

## [0.5.2] - 2026-07-16

### Fixed
- Restored compilation on Unity 6.5+ by routing the remaining Mesh and Prefab object IDs and broken-reference scans through Unity's 64-bit `EntityId` APIs. The compatibility boundary now correctly starts at Unity 6.4; Unity 2022.3 and Unity 6.3 continue to use the legacy APIs. (#43, #44)

### Contributors
- Thanks @JOY for the EntityId compatibility fix in #43.

## [0.5.1] - 2026-07-12

### Added
- The MCP Server window's **Tool Exposure** row now includes a settings button that opens the full Tool Exposure window with the active `core` or `full` profile pre-selected.
- `get_test_job` now reports `possiblyStuck`, the stalled phase, inactivity duration, and current test when Test Runner callbacks stop. Runner startup uses a 30-second threshold while a known running test gets 120 seconds to avoid premature warnings for normal long tests.
- `execute_code` gained a `skip_refresh` option that bypasses the pre-compile `AssetDatabase.Refresh` + wait-for-ready. Use it for read-only inspection snippets or during a live Play Mode session you must not disturb: the default refresh can trigger an import/domain reload (from your own or another actor's pending changes in a shared editor) that wipes Play Mode runtime state. When skipped, external file edits since the last compile are not picked up.
- Screenshot captures now auto-fall back to a file when the payload would exceed a safe transport size, instead of emitting an oversized base64 payload that reliably drops the client socket. The threshold is measured on the raw PNG (512 KB) so the ~1.33x base64 expansion still lands under the drop point; `capture_multiview`'s default (inline) path is covered too -- it spills all frames to files when their combined size is too large. The response carries the same `{ path, bytes, fell_back_to_file: true }` shape as an explicit `save_to_file`. Small captures are still returned inline; `save_to_file` remains an explicit override.
- Added dedicated capability tools for asset import settings, dependency/broken-reference inspection, mesh and material inspection, 2D/3D physics queries, particle preview control, project settings, Undo/Redo, component batch operations, lighting, and reflection-based PlayableDirector evaluation. Reverse dependency scans are bounded and yield between batches; mutating setters validate the whole request before writing.

### Changed
- Project Skills now manage only a delimited Funplay block inside shared `AGENTS.md` and `CLAUDE.md` files, preserving all hand-authored content outside it. Exact legacy generated files migrate automatically; edited legacy single-marker files are left unchanged with an explicit migration error instead of being overwritten.

### Fixed
- Built-in tools that accept a GameObject target now consistently resolve names, hierarchy paths, and instance IDs through `ObjectsHelper`, including inactive objects and additively loaded scenes. `get_console_logs` also supports an opt-in `include_stack_trace` argument with independently capped, normalized stack output.
- `MCPBrokerTransportTests` (8 of the package's 61 EditMode tests) hardcoded the broker source path as `Assets/unity-mcp/Editor/MCP/Server/Broker/keepalive-broker.cs.txt`, which only exists when this repo's own source is checked out directly under `Assets/` -- it always failed in any project that installs the package properly (embedded, git, or registry), since there the source lives under `Packages/<name>` or `Library/PackageCache/<name>@version`. Both the filesystem lookup (`ResolveBrokerSourcePath`, used by 7 tests via `CreateBrokerPaths`) and the `AssetDatabase` lookup (`BrokerSource_IsVisibleToAssetDatabaseForUnityPackageExport`) now resolve through `PackageInfo.FindForAssembly` first and only fall back to the old `Assets/unity-mcp` path when the assembly isn't part of a package (preserving this repo's own dev-checkout layout).
- Tool argument parsing no longer silently coerces a malformed value to `default(T)` / `Vector3.zero` and runs with it. A missing required value now returns `MISSING_PARAM`; a value that cannot be parsed into its parameter type (a non-numeric int, a two-component `'x,y'` passed where an `'x,y,z'` vector is expected, an out-of-range enum, etc.) returns `INVALID_PARAM` with the parameter name, provided value, and expected format. This applies to reflected and manually registered tools, and `set_transform` / `create_primitive` validate vectors before modifying the scene.
- Several `Profiler`/memory tools returned error/precondition conditions (`get_object_memory` with an empty target, `memory_list_snapshots` with no snapshots, `get_frame_timing` with no timing available, `frame_debugger_get_events` with no events) as bare human-readable strings on the success channel, so callers -- and the plugin's own `IsError()` check -- treated the failure as success. They now return structured `{ success: false, code }` errors.
- Every tool response is now uniformly parseable as `{ success, ... }`. Legacy tools that returned a bare human-readable string on success (while only errors were structured JSON) are wrapped in `{ success: true, message }` by the result serializer. Image data URIs and strings that are already a `{ success: ... }` envelope pass through untouched, so screenshots still render as images and error envelopes are never double-wrapped.

### Contributors
- Thanks @dehuaichendragonplus for the fixes and feature proposals behind this release (#30, #31, #32, #33, #34, #35, #36).

## [0.5.0] - 2026-07-07

### Added
- Project Skills now include explicit bundled skill versions in generated `AGENTS.md`, `CLAUDE.md`, Cursor rules, and the Funplay skill manifest, so users can tell when installed project guidance is stale.
- The Project Skills window now shows installed skill file status and exposes an `Upgrade Skills` action when Funplay-managed guidance files are behind the package version.
- `save_to_file` option on all screenshot tools (`capture_game_view`, `capture_scene_view`, `capture_simulator_view`, `capture_multiview`): writes the PNG to disk (default `Library/FunplayMcp/Screenshots/`, or a custom `output_path` that resolves inside the Unity project root) and returns the file path instead of base64 image data. High-resolution captures previously produced multi-megabyte base64 payloads that could break MCP transports; saving to a file and letting the client read it sidesteps the payload entirely.
- New `capture_editor_window` tool: screenshot any open EditorWindow (Inspector, Console, custom tool windows...) by title or type name. Captures directly from the window's internal GUIView render surface, so the window does not need to be unoccluded on screen.
- New `raycast_at_point` UI diagnostic tool: runs the live EventSystem's RaycastAll at a screen point and reports the full ordered hit chain (hierarchy path, raycast-receiving Graphic, raycastTarget flag, sorting info) plus the `IPointerClickHandler` that would actually receive a click there -- or the element silently swallowing the click when the topmost hit has no handler anywhere up its parent chain (the classic invisible-raycast-blocker bug). Coordinates can be pixels or normalized, with bottom-left or top-left origin; sizes are resolved against the real Game View render resolution rather than the editor window.
- Real Unity memory snapshot (.snap) tools -- the full-detail captures the Memory Profiler package opens for object-level reference-chain analysis, complementing the existing lightweight aggregate-counter snapshots (`memory_take_snapshot`): `memory_take_full_snapshot` captures via `Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot` (configurable CaptureFlags, async completion, written into the Memory Profiler package's snapshot folder), `memory_list_full_snapshots` lists them, and `memory_open_snapshot_in_profiler` loads one into the Memory Profiler window (com.unity.memoryprofiler package required for that last step only; capture itself is a core-engine API). Combine with `capture_editor_window('Memory Profiler')` to inspect the loaded analysis visually.
- Two headless structured-query tools for those same .snap files -- no window, no screenshot: `memory_query_top_objects` ranks native objects (Texture2D, Mesh, RenderTexture, etc.) by size with an optional type-name filter, and `memory_query_references` returns what references a given object or what it references (`referenced_by`/`references_to`), resolving the target by name or by the index `memory_query_top_objects` returned. Both load the snapshot via `SnapshotDataService.LoadWithoutLoadingToUI` (the package's crawler, without opening any UI) and reflect into the crawled `CachedSnapshot`'s native object table and connection graph.

### Changed
- Updated README tool inventory and install snippets for the expanded 128-tool surface.

### Contributors
- Thanks @dehuaichendragonplus for the screenshot/UI diagnostics and real memory snapshot PRs (#28, #29).

## [0.4.9] - 2026-07-03

### Added
- Added 13 Profiler tools (category `Profiler`): `profiler_start`/`profiler_stop`/`profiler_status` for session control; `get_frame_timing`/`get_counters` for CPU/GPU frame timing and persistent `ProfilerRecorder` counters; `get_object_memory` for per-asset/GameObject runtime memory footprint; `get_top_memory_objects` for ranking ALL loaded objects of a type by memory (the "which objects are consuming it" follow-up to a snapshot diff); `memory_take_snapshot`/`memory_list_snapshots`/`memory_compare_snapshots` for lightweight aggregate memory snapshots (not real `.snap` files); `frame_debugger_enable`/`frame_debugger_disable`/`frame_debugger_get_events` for driving the Frame Debugger via reflection. See [PROFILER_TOOLS.md](PROFILER_TOOLS.md) for the full reference, implementation notes, known limitations, and test report.
- Added prefab stage editing tools: `open_prefab_stage` opens a prefab asset in Prefab Mode for isolated editing (hierarchy/component tools and `execute_code` then operate on the prefab contents), `save_prefab_stage` persists edits back to the `.prefab` asset without closing, and `close_prefab_stage` returns to the main stage with an explicit save/discard choice. Closing clears the stage's dirty flag first so a blocking "save changes?" modal can never stall the MCP request.
- `get_console_logs` gained two optional parameters: `group_duplicates` collapses repeated identical messages into one "message (xN)" line (in a real project this compacted 100 cached entries down to 20 unique lines, keeping spammy Animator warnings from drowning out unique entries), and `filter_text` filters entries by a case-insensitive substring. Both apply to the cache and console read paths; default behavior is unchanged.
- Added ScriptableObject asset tools: `create_scriptable_object` creates a new asset of any ScriptableObject-derived type, `get_scriptable_object` reads all serialized properties (including `[SerializeField]` private fields), and `set_scriptable_object_properties` writes fields with a per-field success report and persists via `SaveAssetIfDirty`. Reuses the component property machinery (`ComponentSerializer` signatures widened from `Component` to `UnityEngine.Object`, source-compatible for existing callers).
- Added Animator runtime control tools: `get_animator_state` reads the current state (state name resolved from the controller when possible, including through AnimatorOverrideController) plus all parameters with current values; `set_animator_parameter` sets a parameter by name with automatic Float/Int/Bool/Trigger type detection; `play_animator_state` plays a named state and force-evaluates the animator once in Edit Mode so poses apply without entering Play Mode (useful for driving UI to a known state before a screenshot).
- Added Unity Test Runner integration with an async job pattern: `run_tests` starts an EditMode/PlayMode run (with optional test/category/assembly filters) and returns a job id immediately; `get_test_job` polls progress (completed/total) and final results (pass/fail/skip counts plus failure messages and truncated stack traces); `cancel_test_run` cancels a stuck run (requires com.unity.test-framework 1.3+, resolved by reflection and reported as unsupported on the 1.1.x that Unity 2022.3 bundles). Job state lives in SessionState and the results callback re-registers on every domain load, so PlayMode runs that reload the domain mid-run still report completion.
- Declared `capabilities.tools.listChanged` in the `initialize` response and implemented lazy `notifications/tools/list_changed` delivery: when the exposed tool set changes (Tool Exposure save, newly registered tools after a recompile), the next client request that accepts `text/event-stream` receives an SSE response carrying the notification before the JSON-RPC result, so MCP clients such as Claude Code refresh their tool list without a session restart. Supported on both the direct HTTP transport and broker mode (broker protocol v2 with Accept/Content-Type passthrough).

### Changed
- MCP Server panel UX improvements to the transport/broker controls:
  - The transport selector is now a "Transport Mode" dropdown (`Direct HTTP (default)` / `Broker Mode (Experimental)`) instead of a checkbox, so the two transports read as an explicit mutually-exclusive choice instead of an on/off flag.
  - The "Broker Mono Path" field now shows the real effect of the "leave empty to auto-detect" default instead of always rendering blank: when no override is set, the field displays the actually auto-detected Mono executable path (display-only — it does not persist as an override), and if auto-detection fails, the field stays empty and a red inline hint explains that broker mode needs the path set manually.

  Behavior, defaults, and the underlying settings are unchanged — both are presentation-only improvements.

### Fixed
- Broker manager now gracefully shuts down a stale broker process that no longer passes the health probe (typically a protocol-version mismatch after a package upgrade) instead of leaving it holding the port and failing the server with "Address already in use".
- A failure while handling a single broker-delivered request no longer terminates the broker poll loop (which previously left all subsequent requests queued forever).
- Fixed a broker process leak when the Server Port setting changes while broker mode is active: `MCPBrokerProcessManager.EnsureRunning` only shut down the previously recorded broker process when its recorded port matched the newly requested port, so changing the port left the old broker orphaned (and deleted its pid file, making it unrecoverable by any later cleanup) while a fresh broker started on the new port. The stale-broker shutdown now runs regardless of whether the port changed.
- The "Server Port" field now commits on Enter/blur rather than per keystroke, so the settings-change restart path runs once per committed value instead of once per typed digit. The restart scheduler also uses editor-update fallbacks alongside `delayCall` for both stop and start phases, so port changes made from tools or non-IMGUI callbacks cannot get stuck with a scheduled-but-never-run restart.
- Fixed `get_performance_snapshot` and `analyze_scene_complexity` under-reporting scene stats in multi-scene projects. Both tools sourced root GameObjects from `SceneManager.GetActiveScene()` only, silently excluding any additively loaded scenes (e.g. a bootstrap scene loading a content scene on top); they now walk every loaded scene via `SceneManager.sceneCount`/`GetSceneAt`, and the "Scene:" summary line is renamed "Scene(s):" to list every scene that was counted.
- Fixed `get_hierarchy` and `get_scene_info` silently omitting additively loaded scenes: both sourced content from `SceneManager.GetActiveScene()` only, so in multi-scene projects (e.g. a bootstrap scene additively loading a content scene) everything outside the active scene was invisible. Both tools now walk every loaded scene, label each as `(active)`/`(additive)`, and `get_hierarchy`'s `root_name` inactive-object search fallback also spans all loaded scenes.
- `get_console_logs` now truncates each emitted line to 300 characters (annotated with the remaining length). A single log entry containing a huge one-line payload (observed in the wild: an entire 280KB save-file JSON logged to the console) previously blew up the whole tool response.

### Contributors
- Thanks @dehuaichendragonplus for the feature and fix PRs behind this release (#17, #18, #19, #20, #21, #22, #23, #24, #25, #27).

## [0.4.8] - 2026-06-24

### Fixed
- Fixed vertically flipped Game View screenshots when reading Unity's already-rendered PlayModeView frame.
- Kept camera-rendered screenshots such as Scene View and fallback Game View captures in their native orientation.

## [0.4.7] - 2026-06-23

### Added
- Added a recommended `IFunplayCommand` template to generated project skills, including traceable `ctx.Log` usage and Undo-aware object modification helpers.
- Added generated skill guidance for Unity fake-null references: avoid `??=` when lazily resolving `UnityEngine.Object` references and use explicit `if (field == null)` checks instead.
- Added a GitHub Actions workflow for publishing the MCP Registry entry with GitHub OIDC after the NuGet package is indexed.

### Changed
- `execute_code` now automatically adds `using Funplay.Editor.Tools.Scripting;` when a full-class snippet implements an unqualified `IFunplayCommand`, while avoiding duplicate usings when the namespace is already present.

### Fixed
- Fixed the release helper's Unity EditMode test invocation so batchmode waits for Test Runner completion and writes the XML result instead of exiting immediately after import.
- Release unitypackage validation now also rejects `.github` paths so publishing automation files cannot leak into package exports.

## [0.4.6] - 2026-06-17

### Fixed
- Made external script refresh and compilation requests resilient when Unity Auto Refresh is disabled or a hot-reload plugin intercepts the normal refresh path. `request_recompile`, `wait_for_compilation(force_refresh)`, and `execute_code` now share a fallback refresh flow and return `REFRESH_DID_NOT_START_COMPILATION` instead of reporting stale compilation results as success when scripts still look uncompiled. (#15)

## [0.4.5] - 2026-06-17

### Added
- Added `capture_simulator_view` to capture Unity's Device Simulator screen, optionally select the Simulator device by name, and draw a Safe Area outline overlay while preserving the source aspect ratio when only one output dimension is provided.

### Fixed
- Fixed Device Simulator captures being vertically flipped.
- Removed the Game View fallback from Device Simulator captures so device switches no longer return a stale 16:9 Game View image when the Simulator preview texture is not ready.

## [0.4.4] - 2026-06-15

### Added
- Added an optional experimental Broker Mode for the MCP Server. When enabled, a tiny local broker process owns the HTTP port and keeps client requests alive while Unity reloads the scripting domain; direct in-process HTTP remains the default.
- Broker Mode now returns a retryable JSON-RPC error for new requests while the Unity backend is reloading or reconnecting, instead of letting short client timeouts expire silently.

### Fixed
- Improved `execute_code` unexpected failure diagnostics by unwrapping `TargetInvocationException` and returning the underlying exception type, message, and stack trace. (#14)

## [0.4.3] - 2026-06-06

### Changed
- Documented OpenUPM as an optional UPM registry install source for users who want Unity Package Manager to show registry-backed version history.
- Added optional release-script verification for OpenUPM indexing after new tags are published.

### Fixed
- Fixed `capture_game_view` returning black frames in URP/HDRP projects by reading the rendered Game View frame before falling back to `camera.Render()`. (#11, #12)

### Contributors
- Thanks @dehuaichendragonplus for the detailed URP/HDRP Game View capture report and patch.

## [0.4.2] - 2026-06-06

### Changed
- `execute_code` now compiles snippets through Unity's bundled Roslyn csc first while preserving the in-memory compilation/execution flow. This improves support for modern C# syntax such as target-typed `new()` and switch expressions without writing snippet files into the Unity project.
- Release packaging now explicitly rejects local IDE metadata and macOS `.DS_Store` files in addition to tests, local notes, token files, and host-project folders.

## [0.4.1] - 2026-06-03

### Changed
- Narrowed optional `execute_code` project namespace auto-injection to loaded assemblies under `Library/ScriptAssemblies`, reducing wrapper size and type-name ambiguity when the opt-in setting is enabled.

### Fixed
- Downgraded expected response-write failures after client disconnects or domain reloads so `socket has been shut down` no longer appears as a Unity Console error.
- Marked non-resumed tools interrupted by script recompilation as `Interrupted` in Recent Activity instead of showing a misleading green `OK`.

## [0.4.0] - 2026-06-02

### Changed
- `execute_code` no longer auto-injects project namespaces by default. The optional MCP Settings toggle now derives namespaces from loaded project assemblies instead of regex-scanning source files, avoiding source-only, conditional, or asmdef-isolated namespaces that can make every snippet fail with `COMPILATION_FAILED`. (#9)
- Moved `execute_code` safety controls out of the MCP Server window and into **Funplay > MCP Settings** alongside debug logging.

## [0.3.9] - 2026-06-01

### Added
- Added stricter default-on filesystem safety checks for `execute_code`, covering broad `System.IO` writes, raw file streams, absolute/user/system paths, and path traversal patterns while clearly documenting that this is not a full sandbox.
- Added a local release helper script for version bumping, Unity test/export flows, unitypackage pathname validation, release notes, checksums, and optional publishing.

### Changed
- Split the MCP Server window into smaller focused panels and moved related settings, tool exposure, project skills, and skills management classes out of the monolithic window file.
- Standardized tool error results on structured JSON envelopes with `success:false`, `code`, `error`, and optional `data`; legacy `Error:` text is no longer treated as an error signal.
- Disabled verbose plugin debug logging by default and kept high-volume request logs in the Recent Activity UI instead of the Unity Console.

### Fixed
- Filtered release unitypackages through an explicit asset list so local-only files, tests, ProjectSettings, Packages, Library, and token files cannot be included accidentally.
- Hardened release-script cleanup, non-publishing flows, and Unity export handling so a lingering batchmode process does not block package validation after a package has already been written.

## [0.3.8] - 2026-05-23

### Added
- Added a default-on `execute_code` safety checks toggle to the MCP Server window. Clients that omit the `safety_checks` argument now use this project-level default, while explicit tool arguments still override it.

### Fixed
- Reworked the MCP HTTP transport to use a directly owned loopback TCP listener and retry post-domain-reload binds, avoiding Windows/Unity 6 `Address already in use` recovery failures caused by stale listener state.
- Avoided Unity synchronization-context capture during transport bind retries so occupied-port recovery cannot stall the editor when callers synchronously wait on startup.
- Hardened editor-thread queued task cleanup during server disposal so pending work is cancelled cleanly across domain reloads.

## [0.3.7] - 2026-05-22

### Fixed
- Added a project-path-hash identity to MCP `initialize` responses so an existing Funplay listener can be verified as belonging to the same Unity project without exposing the raw local path.
- When HTTP binding finds the configured port already occupied, the transport now probes `initialize` and attaches only if both the Funplay server name and project identity match.
- Attached transports detach without closing the owning listener, while owned transports still stop and close their `HttpListener` normally.
- Probe timeouts and unrelated listeners are treated as probe failures, not as external cancellation.
- The MCP Server window now distinguishes an attached existing server from a listener owned by the current service.

## [0.3.6] - 2026-05-21

### Fixed
- Made MCP server start idempotent across concurrent window, settings, and domain-reload startup paths so repeated Start calls reuse the same in-flight startup instead of creating competing HTTP transports.
- Hardened HTTP transport cleanup during Unity reloads and Stop/Dispose races, including already-disposed `HttpListener` instances.
- Recognize Windows and Mono `HttpListener` address-in-use variants (`10048`, `183`, `Only one usage...`, and `another listener...`) during restart retry detection.
- Clean up partially initialized server transport, request handler, and resource provider state after failed or cancelled starts.

## [0.3.5] - 2026-05-21

### Fixed
- Updated LM Studio one-click configuration to use the official `lmstudio://add_mcp` flow and avoid creating guessed Windows `mcp.json` paths. Existing LM Studio config files are still updated when found.

## [0.3.4] - 2026-05-20

### Added
- Added LM Studio to the MCP Server window's one-click configuration targets. The generated config writes `funplay` to LM Studio's `mcp.json` using Cursor-compatible `mcpServers` JSON.
- Documented manual LM Studio setup paths for macOS/Linux and Windows.

## [0.3.3] - 2026-05-20

### Fixed
- Unitypackage-based updates now filter downloaded release packages before import and only allow paths under the installed `Assets/unity-mcp` root. This prevents accidental release artifacts from overwriting host-project `ProjectSettings`, `Packages`, or `Library` files during one-click updates.

## [0.3.2] - 2026-05-18

### Added
- `Funplay > MCP Server` window now shows the installed package version, polls GitHub for new releases every 6 hours, and surfaces a one-click update prompt when a newer version is available. Auto-check is skipped in Unity batch mode.

### Fixed
- Post-domain-reload server restart is now resilient to (a) the `[InitializeOnLoad]` vs `afterAssemblyReload` ordering race — the handler also kicks off a restart from its own static ctor if reload bookkeeping is pending, (b) `EditorApplication.isCompiling` still being true when the `delayCall` fires, (c) the service provider not yet being available, (d) duplicate scheduling. The restart now retries via `EditorApplication.update` until the editor is settled.
- `HttpMCPTransport.StartAsync` now retries up to 10 seconds (40 × 250 ms) when the port is briefly held by an unwinding listener after an AppDomain transition. Eliminates residual `Address already in use` failures that 0.3.1 did not fully cover for fast-reload scenarios.
- `DomainReloadHandler.CompletePendingFunction` defers the pending-function clear when the editor is mid-compile / mid-update / about to change Play Mode, instead of clearing immediately and racing the reload. 15-second fallback timeout prevents indefinite deferral.
- Root services and MCP server startup are now no-ops in Unity batch mode (`-batchmode`), so running batch jobs in parallel with a foreground Editor that already binds port 8765 no longer conflicts.
- `request_recompile` now returns a clear error when called while Unity is in Play Mode (Unity does not process script compilation or domain reloads while playing). Call `exit_play_mode` first, then retry.

### Changed
- `unity-mcp-workflow` skill (and the generated `AGENTS.md` / `CLAUDE.md` templates) now document two Play Mode lifecycle pitfalls: (1) after `enter_play_mode`, the HTTP server is briefly unreachable while Unity reloads the domain — poll `tools/list` / `get_reload_recovery_status` until it responds before issuing the next call; (2) `request_recompile` is rejected during Play Mode and must be preceded by `exit_play_mode`. Existing installs should regenerate Project Skills via `Funplay > Project Skills` to pick up the new content.

## [0.3.1] - 2026-05-17

### Fixed
- Compile errors on Unity 6000.4+ where `Object.GetInstanceID()` and `EditorUtility.InstanceIDToObject(int)` are deprecated ahead of becoming obsolete-as-error in Unity 6000.5. Object IDs handed to MCP clients now go through a new internal `ObjectIdHelper` that uses `GetEntityId` / `EditorUtility.EntityIdToObject` on Unity 6000.4+ and the legacy `InstanceID` API on older Unity. (#3)
- HTTP transport could fail to restart after a Unity domain reload with `通常每个套接字地址(协议/网络地址/端口)只允许使用一次。` / `Address already in use`. Root cause was a fire-and-forget `StopAsync` in `beforeAssemblyReload` — Unity unloaded the AppDomain before the listener actually released the port. `MCPServerService` now exposes a synchronous `StopSync` used by both `Dispose` and the domain-reload handler, and `RootScopeServices.Initialize` skips its auto-start during a post-reload restart so only one start path runs. (#1)

### Changed (potentially breaking for downstream clients)
- `instanceId`, `componentInstanceId`, and `fileID` fields in tool responses are now always JSON strings instead of numbers. On Unity 6000.4+ they are `EntityId` text; on older Unity they are decimal `InstanceID` strings. Clients that parsed these fields as integers must accept strings.

## [0.3.0] - 2026-05-06

### Added
- New foundation helpers under `Editor/Tools/Helpers/`: `ObjectsHelper` (unified by_id/by_name/by_path/by_tag/by_layer/by_component locator with searchInactive / searchInChildren / findAll, prefab-stage aware), `ComponentSerializer` (SerializedObject-based read/write that picks up `[SerializeField] private`, Object references via `{"fileID": instanceId}`, Vector/Quaternion/Color/Enum/Array), `TypeResolver` (TypeCache-backed O(1) component type lookup), `Response` (structured `{success, message, data}` / `{success, code, error, data}` envelope), `EditorReadyHelper` (refresh + wait for compilation), `GameObjectSerializer` (structured payloads with `instanceId` so agents can chain `by_id` calls).
- New `EditorState` tool provider: `get_editor_state`, `get_selection`, `set_selection`, `get_prefab_stage`, `get_active_tool`, `set_active_tool`, `get_windows`, `get_tags`, `add_tag`, `remove_tag`, `get_layers`, `add_layer`, `get_build_settings`.
- New `MenuItem` tool provider: `execute_menu_item`, `validate_menu_item` — drive any editor menu including third-party packages without writing dedicated wrappers.
- New `IFunplayCommand` + `ExecutionContext` API for `execute_code`. Snippets that implement `IFunplayCommand` get `ctx.RegisterObjectCreation` / `RegisterObjectModification` / `DestroyObject` (auto-Undo + tracked) and `ctx.Log` / `LogWarning` / `LogError` (returned in the response).
- `ComponentPropertyFunctions`: new `component_instance_id` parameter lets tools target a specific component when a GameObject has multiple of the same type.

### Changed
- All `GameObject` tools now resolve targets through `ObjectsHelper` and accept a new `find_method` parameter (defaults to auto-detect: id → path → name).
- `GameObject` and `ComponentProperty` tools now return structured JSON (`Response.Success(...)`) instead of free-form strings, with `instanceId` included so agents can chain `by_id` lookups reliably.
- `ComponentPropertyFunctions.SetComponentProperty(ies)` now writes through `SerializedObject`, so `[SerializeField] private` fields and Object references work; partial writes return per-field success.
- `execute_code` now calls `EditorReadyHelper.RefreshAndWaitForReady` before compiling, so external file edits are picked up automatically — no separate `request_recompile` needed in most flows.
- `FunctionInvokerController` now serializes non-string tool returns to JSON via Newtonsoft, so tools can return `Response.Success(...)` or any object.
- `unity-mcp-workflow` project skill rules updated to cover structured JSON returns, `instanceId` chaining, `find_method`, the new SerializedProperty-backed component setter, the IFunplayCommand template, editor-state tools, and `execute_menu_item` as the preferred fallback before `execute_code`. Generated `AGENTS.md` / `CLAUDE.md` templates updated to match. Existing installed skills must be regenerated via `Funplay > Project Skills` to pick up the new content.
- `core` profile expanded from 19 to 29 tools: added `get_editor_state`, `get_selection`, `set_selection`, `get_prefab_stage`, `find_game_objects`, `list_components`, `get_component_properties`, `set_component_property`, `set_component_properties`, `execute_menu_item`. Lower-frequency editor-state tools (tag/layer mutation, window listing, build settings, active-tool control, `validate_menu_item`) remain `full`-only.

### Breaking
- `GameObjectFunctions` parameter renames for clarity now that resolution is method-driven: `name` → `target` (delete/duplicate/rename/set_transform/set_active/add_component/set_tag_and_layer/get_game_object_info), `parent_name` → `parent`, `child_name` → `child`. The new `find_method` parameter is optional everywhere.

## [0.2.0] - 2026-04-30

### Changed
- Limited Project Skills to the verified default `unity-mcp-workflow` skill and removed unverified optional skills from the catalog.
- Moved Codex project skill installation from `.agents/skills/` to project-root `.codex/skills/`.
- Moved Claude project skill installation from `.claude/commands/` to project-root `.claude/skills/`.
- Renamed Project Skills to use the final feature name across UI and docs.
- Added a one-click `Configure + Skills` action for supported MCP clients.
- Added `Funplay > Tool Exposure` for editing which tools `core` and `full` expose.
- Grouped the Tool Exposure editor by tool category with per-category selection controls.
- Updated the default Unity MCP workflow skill to cover default `core`, default `full`, and customized tool exposure.
- Rendered screenshot tool results as image previews in Recent Activity.
- Added `Funplay > Plugin Settings` with a toggle for verbose plugin debug logging.
- Enabled plugin debug logging by default and expanded the default Unity MCP workflow skill with safer scene, prefab, and readback validation guidance.

## [0.1.10] - 2026-04-17

### Added
- Added `Funplay > Project Skills` as a dedicated window for project-level skills setup
- Added built-in and optional project skills management for supported AI clients, with per-platform generated file visibility
- Added persistence for the currently selected one-click configuration target so related tools stay aligned across sessions

### Changed
- Moved project skills management out of the MCP Server window into its own dedicated menu entry
- Improved the Project Skills window layout with clearer sections and installed-file visibility
- Removed automatic port fallback so the MCP server now starts only on the configured port
- Replaced Unity editor star-prompt emoji with plain text for better font compatibility across Unity versions

## [0.1.9] - 2026-04-16

### Fixed
- Fixed one-click MCP configuration paths on Windows by resolving the real user profile directory
- Fixed VS Code one-click configuration to use the platform-specific user config directory with a macOS fallback
- Ensured one-click MCP configuration writes the currently running server port after automatic port fallback

## [0.1.8] - 2026-04-15

### Changed
- Rebranded the open-source package and documentation from GameBooom to Funplay
- Moved the public Git repository to `FunplayAI/funplay-unity-mcp`
- Updated Unity menu paths to `Funplay/MCP Server` and `Funplay/Check for Updates`
- Reorganized the README quick start and one-click client configuration guidance

## [0.1.7] - 2026-04-10

### Changed
- Repurposed `request_recompile` into the default AI-facing sync flow for external file edits, compilation, and domain reload recovery
- Removed `sync_external_changes` from the exposed MCP tool list to avoid duplicate AI pathways
- Prevented MCP transport restarts from running on a background thread after settings changes
- Avoided redundant settings change notifications and UI initialization callbacks in the MCP Server window

## [0.1.6] - 2026-04-08

### Added
- Updated `request_recompile` to import external file edits and wait through compilation/domain reload recovery

### Changed
- Strengthened `request_recompile` tool guidance so AI clients treat it as the default follow-up after external file edits
- Improved `request_recompile` behavior to return an explicit compilation/reload message instead of failing ambiguously during domain reload
- Persist and report recovery results for external sync operations through `get_reload_recovery_status`

## [0.1.5] - 2026-04-01

### Added
- Performance analysis tools: `get_performance_snapshot` and `analyze_scene_complexity`

### Changed
- Core MCP tool profile now includes lightweight performance inspection by default

## [0.1.4] - 2026-04-01

### Added
- Built-in update checking from `Funplay/Check for Updates` with install-source aware behavior
- Automatic Git package refresh for Git-based installs
- Automatic latest `.unitypackage` download and import for asset-import installs

### Changed
- Game View screenshots now default to the current Game View render size instead of a fixed 512x512 capture
- Mouse click simulation now maps coordinates against the real Game View render size for more reliable UI and physics hits
- Package version resolution now prefers the actual installed package location so Git installs report the correct version
- Package metadata now points to the `FunplayAI/funplay-unity-mcp` repository and `0.1.4`

## [0.1.2] - 2026-03-30

### Added
- MCP prompts support with `prompts/list` and `prompts/get`
- Rich MCP resources with project context, scene/selection/error summaries, interaction history, and resource templates
- `execute_code` as the primary high-flexibility orchestration tool
- Input simulation tools for key press, key combo, mouse click, and mouse drag workflows
- Lightweight editor context builder and package version resolver for richer MCP context output

### Changed
- Default MCP tool exposure now uses a `core` profile to reduce tool-list noise, with optional `full` exposure in the MCP Server window
- Tools exposed by the open-source build now execute directly without an extra approval toggle
- Play Mode MCP requests no longer stall on the editor thread dispatch path
- MCP server info now reports the package version dynamically instead of a hard-coded version

## [0.1.1] - 2026-03-19

### Added
- Minimal MCP resources support with `resources/list`, `resources/read`, and project/scene resource endpoints
- Reload recovery reporting via `get_reload_recovery_status`
- Cached Unity console log access via `get_console_logs`

### Changed
- Bind and document the default local MCP endpoint as `http://127.0.0.1:8765/` for better Codex compatibility
- Auto-start the MCP server on editor load when it is enabled in settings
- Improve compilation tracking and persist interrupted tool execution across domain reloads

## [0.1.0] - 2026-03-12

### Added
- Initial release of Funplay MCP for Unity (Community Edition)
- MCP Server with HTTP JSON-RPC 2.0 transport
- 60+ built-in tool functions across 15 modules (scene, asset, script, UI, camera, animation, etc.)
- Reflection-based tool discovery with attribute annotations
- Custom tool support via `[ToolProvider]` attribute
- MCP Client for connecting to external MCP servers
- One-click MCP config generation for Claude Code, Cursor, VS Code, Trae, Kiro, and Codex
- Domain reload survival across Unity recompilations
- UPM package distribution via Git URL
