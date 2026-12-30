# Execution trust and verification

These additions preserve the 40-tool Core profile. Five management/diagnostic tools live in
Full by default, and existing custom exposure lists remain authoritative. Task observation
continues through `get_task`; no second status/polling system is introduced.

## Verify the project before writes

Generated configurations use a project-scoped URL:

```text
http://127.0.0.1:<port>/mcp/project/<project-path-sha256>/
```

Read `initialize.funplay.context` and independently compare `project_path` / `project_id`
with the intended project. Do not derive the intended identity from whichever server happened
to respond. The context also carries a process-session `instance_id`, a domain-reload
`editor_epoch` and `expected_context` (`project_id:instance_id`). Context prevents accidental
misrouting; it is not authentication or a security sandbox.

Old `/`, `/mcp` and `/mcp/` URLs still support reads/initialization. Mutations on those URLs
require the verified `expected_context` argument (or `params._meta.expected_context`).
Missing identity returns `PROJECT_CONTEXT_REQUIRED`; a wrong project returns
`PROJECT_CONTEXT_MISMATCH`; a stale process token returns `EDITOR_INSTANCE_CHANGED`.
None executes the tool. Reconfigure existing clients to the generated scoped URL, or retain
the token explicitly. Scoped URLs guard the project; pass the optional token too when a
specific process session must be pinned. The reload epoch changes across compilation while
the process-session token remains stable.

The MCP Server window checks the selected client's saved configuration and shows the connection
reminder inside the existing blue **Project Skills** notice card when its project entry still
uses an unbound address; no second banner is added. Connection and Skills messages share that
card with a single **Reconfigure MCP + Skills** action that updates the selected client's MCP
address and managed Project Skills using the existing combined configuration workflow. The card remains
visible until both concerns are resolved, including clients without Skills support.
For clients without generated Skills support, the same single action is explicitly labeled
**Reconfigure MCP** and updates only MCP; unreadable configs disable the action pending review.
Click the card's action, **Configure** or **Configure + Skills**, then reconnect/restart that client to
load the new endpoint. The notice clears after the saved entry is updated; a running client
may still hold its old connection until reconnected. Fresh configurations and unrelated
projects' entries do not trigger the notice. Historical shared entries are reported when
there is no current project entry; they are not deleted automatically. Unreadable configs
produce a review notice without preventing the rest of the window from loading. Inspection
never edits client files.

Both direct HTTP and Broker preserve scoped routing. Broker v6 upgrades replace older broker
processes through the existing managed upgrade mechanism. JSON result envelopes, MCP result
metadata and visual geometry include context so evidence can be attributed independently.

## Durable execution receipts and honest results

`execute_code` keeps its existing templates, safety settings and main-thread Unity execution.
Admission persists an execution receipt before scheduling code. Provide a unique `request_key`
for every logical operation; retain `data.task.task_id` (`execution:<id>`). Keyed starts wait
up to `wait_seconds` (default 2, range 0..30) and can return a short job's result in one call.
Unkeyed MCP starts return a receipt immediately. Waiting never moves user code off the Unity
thread. Execution status queries read cached DTO/journal state without queuing behind that thread.

Recover a missing start response without replaying:

```json
{"kind":"execution","request_key":"profile-prefab-edit-001","wait_seconds":20}
```

Identical retained keys return the same task; different code/effective settings/context
return `EXECUTION_REQUEST_KEY_CONFLICT`. Keys are hashed, not stored as plaintext. Source code
is not stored in the durable execution journal (the existing session history is separate).
After domain reload or process restart, queued/preparing jobs become `interrupted` with
`executed=false`; interrupted bodies become `outcome_unknown` with `executed=null`. Confirmed
return remains `execution_status=returned`, even when delivery was interrupted. None is resumed
automatically. A new process has a new context: use `get_task` for historical key lookup rather
than repeating the start. `replay_execute_code` is an explicitly new operation, not recovery.

Inspect `result_success`, `executed`, `execution_status`, `serialization_status` and native
errors independently. A successful status query is not a successful command. Supported Unity
value types have finite field-only JSON contracts (including nested arrays/dictionaries), and
Unity objects become small identity references, not traversed scene graphs. Cycles, non-finite
numbers, excessive depth (64) and output over 8 MiB produce explicit `RESULT_SERIALIZATION_FAILED`
or `RESULT_TOO_LARGE` envelopes with execution/recovery identity. They never fall back to a
successful `ToString()` response. A save can have succeeded before result delivery failed;
read back the actual asset/object state before deciding on another write.

Results over 16 KiB return a reference to an immutable UTF-8 JSON snapshot, not a truncated
message. Use the same task with `result_format=items`, a JSON Pointer such as
`result_path=/data/returnValue/rows`, and `offset`/`limit` (1..500). Follow
`result_page.next_offset`; content pages are capped at 16 KiB. Oversized single items return
`RESULT_ITEM_TOO_LARGE`: choose a narrower pointer or `result_format=text`. Text reads use
UTF-16 code-unit offsets; follow `next_offset` to preserve surrogate pairs. They return exact
raw snapshot chunks with the original SHA256, not reformatted JSON. Check the same hash across
pages. Summary integrity status distinguishes verified bytes from a hash not checked in that
read; missing/changed payloads are not trusted or silently regenerated.

Snapshots live under `Library/FunplayMcp/Executions`, with a 32 MiB payload quota, 128 receipt
records and 24-hour result retention. Writes and explicit cleanup maintain retention; reads
never expire/delete files. Result retention is independent of retry protection.

### Rolling execution keys

The most recent 4,096 keyed admissions form a rolling window (16,384 for previously
expanded projects). It is normal for the window to be full. New keys advance it without
operator action. Duplicates, conflicting calls, unkeyed work and status reads do not rotate it.
Check **Funplay → MCP Settings → Execution Keys**, `get_tool_capabilities(query="execute_code")`
→ `runtime.key_capacity`, or a receipt with `include_diagnostics=true` for the mode, recent
occupancy (`used`, `limit`), cumulative rotations (`rolled`) and older bindings (`archived`).

- For a **new** operation concatenate `get_editor_state`'s `data.request_key_prefix` and a
  unique suffix (128 characters total max). For example, if the prefix is `fp1:7:`, use
  `fp1:7:profile-3d7c`. A recent execution receipt also supplies the current prefix.
  The `fp1:` namespace is reserved. Do not generate or hard-code the generation.
- Keep the **entire original key** and task ID. Never substitute a new prefix on retry.
  Retained bindings are checked before the current generation. Once a generation starts
  leaving the window it is closed to new admissions; old keys cannot silently become
  fresh operations. `EXECUTION_RECEIPT_EXPIRED` does not mean the original code never ran.
  Read back its effects before deciding whether any new work is necessary.
- Plain strings are supported, including pre-upgrade keys. Since their hash cannot reveal
  age, their exact bindings remain in a separate on-disk index that grows with use. Keys
  for unknown outcomes are also protected beyond the window. Use the generation prefix
  for automatic reclamation of ordinary expired keys.

Large or generation-aware journals use schema v2. A terminal v1 journal is read in place;
migration is automatic on a qualifying keyed admission. Key blocks are written and verified
before the journal references them. Keep `journal.json` and its `keys.*.json` files together;
older versions cannot interpret v2. A broken index closes admission. Restore verified files
rather than deleting history, switching to unkeyed retries or using `forget` to work around an error.

Explicit `execute_code(action=cancel, task_id=...)` can cancel before user code starts. It
cannot interrupt a synchronous call; `EXECUTION_NOT_INTERRUPTIBLE` never claims a stop or
rollback. `timeout_seconds` (5..900) is a cooperative preparation budget, not forced execution
cancellation; a synchronous body can finish late and reports `budget_exceeded`. Distinguish
this from `wait_seconds` and response deadlines: direct HTTP 60 seconds, broker hold/client
300 seconds, stdio wrapper default 120 seconds (configurable). Transport errors identify their
layer and state that underlying work was not cancelled and its outcome is unknown. Use the
task ID/original key or exact state readback, never a blind retry. Queue/refresh/compile/body/
serialization/persistence timings and UTF-8 payload bytes support diagnosis; ~345 KB alone
does not establish the cause of a timeout.

`execute_code(action=cleanup, task_id=...)` removes only a terminal owned unchanged result.
It never rolls back project edits or forgets retry protection. Changed cached files are
preserved with `cleanup_pending`. Full-only `action=forget, confirm_forget=true` deliberately
removes a specific binding; it cannot reopen a retired generation. It is operator
management, never automatic recovery.
`get_task` requires exposure of itself and the originating execution tool, including custom
lists; it cannot cancel/clean/forget through a read. Optional `include_diagnostics=true` on
execution/input returns bounded stage/type/sanitized method identities, not raw file paths,
arguments, source or stack text. Input receipts retain owned-device identity and separate
cleanup verification from event delivery/application acceptance.

The journal is not a business transaction, arbitrary side-effect rollback, global actor lock,
security sandbox or exactly-once guarantee across storage loss/power failure. Do not delete
journal/Library files to bypass key protection. User code remains responsible for targeted
saves, Undo registration, business invariants and exception-safe owned-resource cleanup.

### Journal compatibility and storage recovery

See [#63 (journal format compatibility)](https://github.com/FunplayAI/funplay-unity-mcp/issues/63),
[#64 (Windows replacement errors)](https://github.com/FunplayAI/funplay-unity-mcp/issues/64)
and [#65 (reconciling compatible rewrites)](https://github.com/FunplayAI/funplay-unity-mcp/issues/65).

Journal writing, reading, DTO copying, request signatures and serialization-error envelopes
use independent Json.NET serializers, never the project's `JsonConvert.DefaultSettings`.
Do not change/remove a project's UnityConverters or global JSON settings as a workaround.
The reader accepts the old schema-v1 `jobs`/`keys` list wrappers containing only `$type` and
`$values`; the type names are never resolved or instantiated. Unsupported/ambiguous wrappers,
duplicate properties, missing containers, invalid records and mismatched retained keys fail
closed. Opaque recovery/business JSON is not recursively reinterpreted.

Reading a terminal legacy journal does not rewrite it. Before the first canonical save,
the validated original bytes are preserved as
`journal.legacy-list-wrappers.<original-sha256>.json` beside the journal. Results, IDs and
idempotency keys are retained; an existing different backup is not overwritten. An
interrupted legacy task is classified without replay, as for a plain journal.

`EXECUTION_JOURNAL_UNAVAILABLE` includes a `journal_diagnostic`: stage, exception type and,
for I/O failures, HRESULT plus a native error code only when encoded as a Win32 HRESULT.
Atomic writes additionally identify `file_role`, `io_operation` and `io_attempts`.
When present, `integrity_reason` distinguishes plugin-verified cases such as `FILE_CHANGED`,
`FILE_MISSING`, `FILE_SIZE_LIMIT` and a receipt/key conflict; a general integrity error does
not establish that a journal exceeded its size limit.
No raw exception message, private path, source code or unsanitized stack is returned.
`get_task(include_diagnostics=true)` can include retained bounded method identities. A phase
named `serializing` can also contain a journal write; it does not by itself prove failure to
serialize the business return value. Confirmed execution remains separate from delivery.

Starting in v0.8.0, Unity Asset Import Workers cannot open or recover the execution journal,
schedule execution, query receipts or register the execution lifecycle callbacks. An
accidental worker-side call returns `EXECUTION_IMPORT_WORKER` without touching the journal.
This matters even if the worker never receives an MCP request: merely constructing a store
runs abandoned-job recovery against the same project Library.

Both journal versions can contain an optional root `last_writer` stamp. It records the
writer's PID, process start time (UTC Unix milliseconds, if available), Editor session and
domain epoch. `get_task(kind=execution, include_diagnostics=true)` can report
`journal_last_writer`, the last snapshot this store loaded or verified. On persistence
failure, `journal_diagnostic.writer` identifies the attempted writer;
`last_confirmed_writer` is the baseline and `observed_last_writer` is advisory metadata, if
available, read after a detected file change. It is not proof of who made an external edit.
A missing or unusable stamp does not invalidate otherwise valid old history. The byte
checks and request-key protection still apply, and recovery never recreates a missing
result or replays a command.

Only the file operation can retry, never the command or Editor action. Exact Win32
sharing/lock violations (32/33) and an existing-file replacement's
`ERROR_UNABLE_TO_REMOVE_REPLACED` (1175, `0x80070497`) allow at most three total attempts
with 20/40 ms backoff. Both the expected destination and staged bytes must still match
before a retry. If replacement throws an I/O exception but consumed its temporary file,
readback of the exact intended destination bytes can confirm persistence without another
write. This does not establish that a Unity action ran or that data survived power loss.

Permission, disk-full, unknown I/O and Windows partial replacement failures (1176/1177)
are not retried. The latter can leave files under different names; any remaining staged
file is kept for review, never installed automatically. Reads use delete-sharing; there is
no delete-then-move fallback or automatic change to permissions. See Microsoft's
[ReplaceFileW return values](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew#return-value).
The specific Windows cause behind #63 was not established to be the same as #64.

`prepare_editor` uses the same guarded writer for its own bounded operation journal
(`Library/FunplayMcp/Operations/editor-operations.json`). Only the main Editor process
loads, recovers or writes it; Unity Asset Import Workers do not participate. A domain reload
within the same process resumes the original operation ID and persisted step. New receipts
identify the owning process by PID and OS start time when available; older receipts use
the existing reload-stable session token. A different process interrupts an unfinished
receipt as `EDITOR_RESTARTED` without dispatching further steps. If known ownership cannot
be verified, it stops with `EDITOR_PROCESS_UNVERIFIED`.

Poll the original ID/key after reconnecting. Check both `operation.journal_persisted`
and `operation.status`, then verify `current_editor.ready` and the requested mode. Native
Unity may have already transitioned even when saving that evidence fails. A failed write
or readback stops further dispatch without recording an unconfirmed `ready` event. The
retained `last_writer` and sanitized `journal_diagnostic.writer` identify the process,
start time (UTC Unix milliseconds), Editor session and domain epoch. The diagnostics
distinguish detected file changes from native replacement failures. See
[#66 (operation ownership through reload)](https://github.com/FunplayAI/funplay-unity-mcp/issues/66).
The execution-journal command below does not recover this separate preparation journal.

After resolving file access errors, or for a compatible journal rewrite, a deliberately
exposed Full operator can call:

```json
{"action":"recover_journal"}
```

This uses the existing mutating `execute_code` tool and verified project/context guard; omit
code, task_id and request_key. It refuses an active/pending execution, verifies retained
history, writes it atomically and clears the admission fault only after persistence readback.
It preserves in-memory failed-admission receipts/keys and recognizes an attempted atomic
replacement that committed before throwing. For a changed but valid file it validates a
bounded snapshot, unions both sets of keys and retains the newer compatible receipt for a
shared ID. Equal revisions with different contents, conflicting key bindings and loss of
execution or result evidence are refused. Disk-only unfinished receipts are classified
without replay; an ambiguous command outcome remains ambiguous. A successful merge reports
`adopted_external_journal=true`, `evicted_receipts` and `commands_replayed=0`.

After a merge, the oldest terminal receipt metadata may be evicted to stay within 128 records.
Recovery never deletes result files. A merged history that exceeds the recent window rolls
with the same retry protection. The 8 MiB journal limit and tracked result limit still
apply. Missing or invalid journals or referenced key blocks, another
detected rewrite during the guarded write, or unresolved I/O also remain blocked. A failed
recovery does not promote the candidate in memory. This is not a cross-process transaction
or a promise to undo a write that reached disk before an error.

Status reads never recover the journal, and restarting only HTTP does not reconstruct the
store. If recovery fails, retain both the files and the current in-memory receipts where
possible, and escalate the diagnostic. Do not use reload/restart to bypass a merge conflict,
loop recovery, clear history, forget keys or silently widen tool exposure.

## Readiness is layered

`current_editor.ready` retains its existing import/compile/mode meaning. It does not certify
SDK initialization, PlayerLoop progression, input handling or business behavior.

`get_editor_state` additionally reports a passive `player` witness: frame count, wall clock,
unscaled/game clocks, pause, focus, background execution, timeScale, scene and observer status.
The observer is a small owned PlayerLoop node after script Update. It is removed on Play exit,
reload and quit without replacing unrelated loop nodes. No status request changes focus,
pause, timeScale or background execution. Fewer than two samples is inconclusive; old samples
are stalled; `timeScale=0` with advancing frames is a paused scaled clock, not a stopped loop.
An installed-but-replaced observer is reported unavailable rather than reinserted by a read.

Recording `frame_count` remains the encoded capture count. `first_player_frame` /
`last_player_frame` are separate actual Update evidence and can remain unchanged while a clip
is successfully encoded. A clip, API success or frame progress alone does not establish
application acceptance. The distinction follows Unity's documented
[frameCount](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Time-frameCount.html)
and per-frame
[input-edge behavior](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Input.GetMouseButtonDown.html).

## Select an honest input route

`simulate_mouse_click` keeps its existing `auto` default for compatibility. `allow_fallback=false`
limits auto to EventSystem dispatch. Explicit `input_route` choices never silently fall back:

| Route | What is tested |
| --- | --- |
| `ui_eventsystem` | Raycast/top handler and synthetic pointer dispatch, not hardware polling |
| `direct_button` | Explicit left-click callback on the verified top uGUI Button; no simulated pointer sequence |
| `physics` | Camera raycast and synthetic physics click messages |
| `new_input_system` | Owned synthetic mouse consumed by actual Dynamic PlayerLoop updates |
| `legacy_polling` | Explicit unsupported error; no fake legacy injection |

For guarded clicks, match the intended GameObject to `raycast_at_point.data.click_receiver.object_id`
and pass that exact ID as `target_id` on a UI route. The receiver may be a parent of the
graphic. Inspect the same-frame `probe` and `mapping_valid`; never derive a new point by
scaling Screen to Canvas. A mismatched display, blocker or receiver cannot be bypassed by
direct callback or implicit fallback. Auto can try physics only on a verified empty hit chain
with fallback enabled. `pointer_click_dispatched` and `button_callback_invoked` distinguish
the two UI routes. Verify actual application state independently.

New Input System jobs require an unpaused Play Mode and Dynamic input update mode. They do not
change project input settings. `hold_frames` is 2..30 actual frames, with a 10-second wall-clock
deadline. Down, Held and Up samples retain frame/clock evidence. A private synthetic mouse is
removed on completion, cancellation, Play exit, reload or quit; physical devices are not
modified or removed. The result is a synthetic-device test, not hardware provenance or proof
that a project `PlayerInput` paired to another device accepted it. Read status through the
returned `input:<id>` task. Cleanup failures remain explicit, not successful completion.

### Continuous dragging and single-touch gestures

`simulate_mouse_drag` now uses the same owned input task service. Its existing coordinates,
button and screenshot mapping remain supported, but `duration` means **actual movement time**
(0.05..10 wall-clock seconds), not the number of events synchronously dispatched. The sequence
is Down → start hold → interpolated movement over actual PlayerLoop frames → target hold → Up.
`press_hold` and `end_hold` are 0..5 seconds each, defaulting to 0.1. At least separate Down,
Held and Up frames are required even when a hold is zero. Timing is unscaled, including when
`timeScale=0`; paused/stalled PlayerLoops cannot be replaced by repeated manual input updates.

The default `input_route=new_input_system` is strict. `pointer_device=mouse` uses the selected
left/right/middle button; `pointer_device=touch` injects one owned New Input System touch with
a non-zero touch ID (`button=left` only). Choose the device from the project's actual bindings:
a mouse is not a touch, and New Input System events do not inject legacy `UnityEngine.Input`
polling. `legacy_polling` returns `LEGACY_POLLING_INJECTION_UNSUPPORTED`; other routes are not
silently substituted. No EventSystem callback, business merge method or system mouse is called
as a fallback. `PlayerInput` pairing, custom touch libraries and legacy input may need their
own explicitly supported integration; task completion cannot establish that those accepted it.

Example using coordinates measured on a fresh Game View screenshot:

```json
{
  "start_x": 150, "start_y": 300, "end_x": 450, "end_y": 300,
  "coordinate_space": "image_pixels", "origin": "top_left", "capture_id": "<fresh-capture-id>",
  "duration": 0.6, "press_hold": 0.15, "end_hold": 0.1,
  "pointer_device": "mouse", "request_key": "merge-drag-001"
}
```

MCP briefly waits up to `wait_seconds` (default 2, valid 0..30), so short gestures normally
return their final receipt in one call; zero returns immediately. A running start result is
an acknowledgment, **not** a successful drop/merge. Read
`get_task(task_id="input:<id>")`, or recover a lost start response using
`get_task(kind="input", request_key="merge-drag-001")`; bounded waits and revision/backoff
work as for other tasks. A repeated key with identical arguments returns the retained receipt,
never replays the gesture; changed arguments return `INPUT_REQUEST_KEY_CONFLICT`. The most
recent 16 input receipts are retained for this Editor session; keys are not durable business
transactions or valid across Editor restarts. Read/cancel access follows the originating
click/drag tool, respecting custom exposure lists.

Cancel with `simulate_mouse_drag(action="cancel", task_id="input:<id>")` (coordinates can be
omitted), or enroll the gesture in `verification_scope` and end that scope. Normal completion
requires an observed target and a real release frame, followed by one more frame before device
removal so UI/touch and LateUpdate consumers can finish their release path. Cancel, pause, timeout, changed input
update mode, geometry change, Play exit, reload and quit clean up only the owned device.
The hard wall-clock deadline is the movement plus both holds plus five seconds. A failed or
cancelled gesture resets/removes its owned device to cancel its input actions and explicitly
does **not** claim an observed release frame. Cleanup failures block new input tasks until
explicitly retried; a status read never performs cleanup.

Game View focus and background input policies are not changed by the tool. If those disable
the device, the task fails with `INPUT_DEVICE_DISABLED_CHECK_GAME_VIEW_FOCUS_AND_BACKGROUND_POLICY`.
Receipts identify the original focus/background policies; inspect those and the player's actual
frame progress before retrying. `Application.runInBackground` alone does not override the
Input System's focus policy. Tests using an isolated temporary InputSettings clone do not
establish that a differently configured game's input backend will accept the gesture.

Receipts retain device identity, requested timing, phase timestamps, actual Down/Held/Up and
position samples with frame/wall/unscaled/game clocks. Samples are capped at 256 while keeping
phase milestones; `observed_frames` and `edge_samples_truncated` disclose longer runs. Compare
the resulting board/object state and fresh visual evidence separately. `application_accepted`
remains unknown: an injected gesture is not proof that two pieces really merged.

## Bounded verification scopes

Full exposes `verification_scope(action=start, timeout_seconds=60, allow_background=false)`
and `verification_scope(action=end, verification_id=...)`. Start requires stable Play Mode in
a saved authored scene; it never creates a fixture scene or injects business data. Scope
status is available through `get_task(task_id="verification:<id>")` only while that kind is
deliberately exposed.

Use a unique optional `request_key` on start. Repeating the same key and options returns the
existing receipt without acquiring another scope; conflicting options are rejected. A lost
start response can be recovered through `get_task(kind="verification", request_key=...)`.
Historical completed/interrupted scopes are not resumed by reusing their keys.

Pass `verification_id` on a recording, extraction or cross-frame input start to enroll it.
Only enrolled resource IDs can be stopped/cancelled by that scope. `allow_background=true`
explicitly allows a temporary `Application.runInBackground=true`; cleanup compares the actual
value with the assigned value before restoring the original. A later different user value
is preserved. A changed scene set is reported and never overwritten.

Expiration, Play exit/reload and quit trigger owned cleanup. `end` may report `cleanup_pending`
while an encoder is still finalizing or a resource failed to release. Read the result; retry
explicit `end` after the underlying job settles. A read-only status does not retry cleanup.
Active ownership is journaled in SessionState for domain-reload diagnosis. It does not resume
work or claim ownership in another Editor process. Business data, arbitrary callbacks,
network effects, scene edits and unrelated dirty state are outside its rollback guarantee.

The eight-entry extraction detail cache is independent of scope cleanup. Retain completed
receipts for later evidence. Before eviction, an owned terminal job leaves a compact
`settled_extractions` entry; ending the scope does not replay jobs or delete PNGs or video.
For a **legacy** scope already stuck in `cleanup_pending`, supply the original completed
extraction's `data` object as a JSON string to `verification_scope(action=recover_frames,
verification_id=..., completed_extraction_json=...)` for each missing ID. This checks the
same Editor, exclusive enrollment, decoder inactivity, frame indices and the SHA-256 of
each original PNG. Then call `end` separately. Missing, changed or unowned evidence is
not proof of settlement: preserve it and report the blocker.

## Selective serialized-reference transactions

`patch_serialized_reference` supports one persistent ObjectReference field on a normalized
`Assets/*.asset` or `.prefab`. Provide the selected serialized object's local file ID, exact
SerializedProperty path, current file SHA256, expected old GUID/fileID and a replacement asset
plus subasset local file ID (or omit replacement to set null).

The transaction requires idle Edit Mode, no dirty loaded objects from the target asset, no
open stage for that prefab, writable source and text serialization. It does not change the
project serialization mode. Assets are limited to 16 MiB. A conservative read-only inventory retains document IDs, PPtr
slot order/property prefixes and every GUID/fileID/type token, including unresolved references.
Ambiguous duplicate old PPtrs or unsupported formats are rejected, not guessed.

Unity creates a disposable copy. The original inventory must survive copying; a SerializedObject
edit, save, synchronous import and persisted readback must preserve every untouched slot on
the copy. The live hash/dirty precondition is rechecked, an exact byte backup is retained under
`Library/FunplayMcp/ReferenceBackups`, and only then is the live edit attempted. A failed live
comparison triggers exact-byte replacement through
[FileUtil.ReplaceFile](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/FileUtil.ReplaceFile.html)
and synchronous import, with a hash check afterwards. Inspect `rollback_verified`,
`cleanup_pending`, `restore_error` and `backup_path` on failure.

The exact owned preflight asset is removed afterwards. A failed preflight cleanup is returned
explicitly with `preflight_path`, `cleanup_pending` and `transaction_succeeded`; do not blindly
repeat the live edit merely because cleanup failed.

This is reference-slot protection, not a general serialization or business transaction.
Serialization callbacks can have side effects that byte recovery cannot undo, or rewrite the
restored file. Unsupported/reordered layouts deliberately fail closed. Existing general
setters retain their original behavior; use this transaction for unresolved-reference risk
rather than treating ordinary setter success as a preservation guarantee. Unity asset saves
use the documented targeted
[SaveAssetIfDirty](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AssetDatabase.SaveAssetIfDirty.html)
or prefab API, never a broad SaveAssets operation.

## Actual render-resource users

`inspect_render_bindings(target=<verified GameObject ID or prefab path>, recursive=true,
limit=100)` is read-only. It walks up to 5,000 transforms / 200 render components, 64 material
or texture slots per component and 32 loaded cameras, reporting incompleteness explicitly.
It follows configured shared materials, particle trail serialized material, shader, textures,
sprite/raw texture, source prefab/overrides, sorting, layers, Canvas/camera and masks.

It avoids `Renderer.material(s)` and `Graphic.materialForRendering`, which can instantiate or
derive materials. Unity documents shared bindings separately in
[sharedMaterials](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Renderer-sharedMaterials.html).
The graph is not a GPU draw-call trace: custom Graphic overrides, MaterialPropertyBlock,
replacement shaders and SRP renderer features require separate evidence. Pair the graph with
the real authored scene's captured render. `Shader.isSupported` alone is not visual acceptance.

## Decoding and continuation evidence

`extract_recording_frames` retains its existing native-decoder path and limits (16 timestamps,
1920-pixel dimensions, 120-second deadline). `decoder_backend` accepts `auto`, `unity`, `ffmpeg`.
Automatic external fallback occurs only with `allow_external_decoder=true`. Optional
`decoder_path` selects an existing absolute `ffmpeg` executable. Discovery never executes or
installs it; the start mutation explicitly opts into executable use. Process arguments are
fixed/escaped, without a shell, and input protocols are restricted to file/pipe.

Receipts include requested/actual presentation timestamps and deltas, source/PNG SHA256,
decoder executable path/hash/version and geometry. Sources are hash-checked again at completion;
frame reads reject changed PNGs. Cancellation/cleanup controls only owned processes/PNG paths
and never removes the original video. Extracted historical frames are not live click captures.

Full `save_verification_evidence(paths=<JSON file list>, checkpoint=<JSON>, configuration=<JSON>)`
captures bounded static resource inventories and continuation notes. Paths are explicit Assets,
ProjectSettings or package-manifest files. The fingerprint includes exact file/meta hashes,
AssetDatabase dependency hashes, Unity version, project identity and canonical configuration.
Missing-script, unresolved-GUID and unexamined values remain distinct; missing subasset IDs
are not inferred merely from GUID resolution. No saved scene is opened to calculate counts.

`read_verification_evidence` is a separate read-only capability. It rehashes current inputs,
returns `cache_valid=false` for invalidation and never resumes tasks or reuses cached runtime
observations as current. Supply changed task configuration explicitly. Checkpoints are
caller-authored historical notes, not independently certified acceptance. Always reread live
frames, input state and project-specific application predicates before accepting current behavior.

## Native-dialog exception

Prefer MCP for all covered Unity operations. When a confirmed native Unity modal blocks MCP
and MCP cannot handle it, computer use may handle only that modal. Explain the blocker first.
An unrequested save/discard/overwrite/install/authorization/security choice still needs user
direction. Return to MCP, independently recheck identity/state and read back the interrupted
operation; never replay an uncertain mutation. Disconnection alone does not establish a modal
or authorize bypassing custom exposure.
