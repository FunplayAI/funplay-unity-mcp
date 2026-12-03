// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Funplay.Editor.State
{
    internal sealed class EditorOperation
    {
        public string operation_id, request_key, editor_session, target, status = "running", phase = "queued";
        public string created_at, updated_at, finished_at, error_code, message;
        public bool refresh_assets;
        public int timeout_seconds, step;
        public double created_seconds, deadline_seconds, settle_since;
        // Optional for schema compatibility with receipts written before process ownership
        // was recorded. The original owner never changes when a later Editor interrupts it.
        public int? editor_process_id;
        public long? editor_process_start_ms;
        public EditorOperationWriter last_writer;
        public bool journal_persisted = true;
        public List<string> compilation_errors = new List<string>();
        public List<EditorOperationEvent> history = new List<EditorOperationEvent>();
        [JsonIgnore] public bool Terminal => status != "running";
    }

    internal sealed class EditorOperationEvent
    {
        public string timestamp, phase, message;
    }

    internal sealed class EditorOperationWriter
    {
        public int process_id;
        public long? process_start_ms;
        public string editor_session, editor_epoch;
        public bool is_asset_import_worker;
    }

    internal sealed class EditorOperationSnapshot
    {
        public bool is_compiling, is_updating, is_playing, is_changing_play_mode, compilation_failed;
        public bool refresh_pending;
        public string refresh_error;
        public bool ready => !is_compiling && !is_updating && !is_changing_play_mode && !compilation_failed && !refresh_pending;
    }

    internal enum EditorOperationAction { None, ExitPlay, Refresh, EnterPlay }

    // A deterministic, Unity-independent state machine. Persist BEFORE returning an action to
    // the adapter. After a reload, inspect the requested effect; never replay a user code snippet.
    internal sealed class EditorOperationCoordinator
    {
        internal readonly List<EditorOperation> Operations;
        private readonly string session;
        private readonly EditorOperationWriter writer;
        private readonly Action persist;
        internal EditorOperation Active => Operations.LastOrDefault(x => !x.Terminal);

        internal static bool ValidJournal(List<EditorOperation> records) => records != null && records.Count <= 32 &&
            records.All(x => x != null && Guid.TryParseExact(x.operation_id, "N", out _) && !string.IsNullOrEmpty(x.editor_session) &&
                (x.target == "edit" || x.target == "play") && x.step >= 0 && x.step <= 3 &&
                x.timeout_seconds >= 5 && x.timeout_seconds <= 900 &&
                !double.IsNaN(x.deadline_seconds) && !double.IsInfinity(x.deadline_seconds) &&
                (!x.editor_process_id.HasValue || x.editor_process_id.Value > 0) &&
                (!x.editor_process_start_ms.HasValue || x.editor_process_id.HasValue && x.editor_process_start_ms.Value > 0) &&
                x.compilation_errors != null && x.history != null &&
                new[] { "running", "ready", "failed", "cancelled", "interrupted" }.Contains(x.status)) &&
            records.Select(x => x.operation_id).Distinct().Count() == records.Count && records.Count(x => !x.Terminal) <= 1;

        internal EditorOperationCoordinator(List<EditorOperation> operations, string session, Action persist, double now,
            EditorOperationWriter writer = null)
        {
            if (writer?.is_asset_import_worker == true)
                throw new InvalidOperationException("Asset import workers do not own editor operations.");
            Operations = operations ?? new List<EditorOperation>();
            this.session = session;
            this.persist = persist;
            this.writer = writer;
            foreach (var op in Operations.Where(x => !x.Terminal))
            {
                var interruption = InterruptedOwner(op);
                if (interruption != null)
                {
                    Finish(op, "interrupted", interruption, interruption == "EDITOR_RESTARTED"
                        ? "Editor process changed; no actions were replayed."
                        : "Editor process could not be verified; no actions were replayed.", now);
                    continue;
                }
                // A legacy receipt with the same reload-stable SessionState token can be
                // upgraded on its next write. PID + OS start time also survives token loss.
                if (writer?.process_id > 0)
                {
                    op.editor_process_id = writer.process_id;
                    op.editor_process_start_ms = writer.process_start_ms ?? op.editor_process_start_ms;
                }
                op.settle_since = 0;
            }
        }

        private string InterruptedOwner(EditorOperation op)
        {
            if (!op.editor_process_id.HasValue)
                return op.editor_session == session ? null : "EDITOR_RESTARTED"; // Legacy SessionState identity.
            if (writer?.process_id > 0 && op.editor_process_id != writer.process_id)
                return "EDITOR_RESTARTED";
            if (writer?.process_start_ms != null && op.editor_process_start_ms.HasValue)
                return op.editor_process_start_ms == writer.process_start_ms ? null : "EDITOR_RESTARTED";
            return op.editor_session == session ? null : "EDITOR_PROCESS_UNVERIFIED";
        }

        internal EditorOperation Start(string target, bool refresh, int timeout, string key, double now)
        {
            if (target != "edit" && target != "play") throw new ArgumentException("target must be edit or play.");
            if (timeout < 5 || timeout > 900) throw new ArgumentException("timeout_seconds must be 5..900.");
            if (key != null && key.Length > 128) throw new ArgumentException("request_key must be at most 128 characters.");
            if (!string.IsNullOrWhiteSpace(key))
            {
                var previous = Operations.LastOrDefault(x => x.request_key == key);
                if (previous != null)
                {
                    if (previous.target != target || previous.refresh_assets != refresh || previous.timeout_seconds != timeout)
                        throw new InvalidOperationException("IDEMPOTENCY_CONFLICT");
                    return previous;
                }
            }
            if (Active != null) throw new InvalidOperationException("EDITOR_OPERATION_IN_PROGRESS");
            var op = new EditorOperation
            {
                operation_id = Guid.NewGuid().ToString("N"), request_key = key, editor_session = session,
                editor_process_id = writer?.process_id > 0 ? writer.process_id : (int?)null,
                editor_process_start_ms = writer?.process_start_ms,
                target = target, refresh_assets = refresh, timeout_seconds = timeout,
                created_at = Timestamp(now), created_seconds = now, deadline_seconds = now + timeout
            };
            // Retain 32 receipts, including the active one. IDs outside this window are explicitly unknown.
            while (Operations.Count >= 32) Operations.RemoveAt(0);
            Operations.Add(op);
            Change(op, "queued", "Preparation accepted; not yet ready.", now);
            return op;
        }

        internal EditorOperationAction Tick(EditorOperationSnapshot s, double now)
        {
            var op = Active;
            if (op == null) return EditorOperationAction.None;
            if (now >= op.deadline_seconds)
            {
                Finish(op, "failed", "OPERATION_TIMEOUT", "Deadline exceeded. Native import/compilation is not cancelled; inspect current_editor before retrying.", now);
                return EditorOperationAction.None;
            }
            if (now - op.created_seconds < .25) return EditorOperationAction.None; // Let the receipt leave the server.
            if (s.is_compiling || s.is_updating || s.is_changing_play_mode)
            {
                op.settle_since = 0;
                Change(op, s.is_compiling ? "compiling" : s.is_updating ? "importing" : s.is_playing ? "exiting_play" : "entering_play", null, now);
                return EditorOperationAction.None;
            }
            switch (op.step)
            {
                case 0:
                    op.step = 1;
                    if (s.is_playing && (op.refresh_assets || op.target == "edit"))
                    {
                        Change(op, "exiting_play", "Exit requested; waiting for Edit Mode readback.", now, force: true);
                        return EditorOperationAction.ExitPlay;
                    }
                    Persist(op, now);
                    goto case 1;
                case 1:
                    if (s.is_playing && (op.refresh_assets || op.target == "edit")) return EditorOperationAction.None;
                    op.step = 2;
                    Change(op, op.refresh_assets ? "importing" : "verifying", null, now, force: true);
                    if (op.refresh_assets) return EditorOperationAction.Refresh;
                    goto case 2;
                case 2:
                    if (s.refresh_pending) return EditorOperationAction.None;
                    if (!string.IsNullOrEmpty(s.refresh_error))
                    {
                        Finish(op, "failed", "REFRESH_FAILED", s.refresh_error, now);
                        return EditorOperationAction.None;
                    }
                    if (s.compilation_failed || op.compilation_errors.Count > 0)
                    {
                        Finish(op, "failed", "COMPILATION_FAILED", "Resolve compiler errors before preparing the editor again.", now);
                        return EditorOperationAction.None;
                    }
                    if (op.settle_since == 0) op.settle_since = now;
                    if (now - op.settle_since < .75) return EditorOperationAction.None;
                    op.settle_since = 0;
                    op.step = 3;
                    if (op.target == "play" && !s.is_playing)
                    {
                        Change(op, "entering_play", "Play requested; waiting for Play Mode readback.", now, force: true);
                        return EditorOperationAction.EnterPlay;
                    }
                    Persist(op, now);
                    goto case 3;
                case 3:
                    if (s.compilation_failed)
                    {
                        Finish(op, "failed", "COMPILATION_FAILED", "Compilation failed during mode transition.", now);
                        return EditorOperationAction.None;
                    }
                    if (s.is_playing != (op.target == "play")) { op.settle_since = 0; return EditorOperationAction.None; }
                    if (op.settle_since == 0) op.settle_since = now;
                    Change(op, "verifying", "Waiting for stable editor state.", now);
                    if (now - op.settle_since >= .75)
                        Finish(op, "ready", null, "Requested mode verified; imports and compilation are idle.", now);
                    return EditorOperationAction.None;
                default: throw new InvalidOperationException("Invalid operation step.");
            }
        }

        internal void Cancel(EditorOperation op, double now)
        {
            if (!op.Terminal) Finish(op, "cancelled", null, "Future steps cancelled. Already-started Unity work is not rolled back.", now);
        }
        internal void Reload(double now)
        {
            if (Active != null) { Active.settle_since = 0; Change(Active, "reloading", "Journal saved; poll the same operation_id after reconnection.", now); }
        }
        internal void Fail(string code, string message, double now)
        {
            if (Active != null) Finish(Active, "failed", code, message, now);
        }
        internal void CompilerErrors(IEnumerable<string> errors, double now)
        {
            var op = Active;
            if (op == null) return;
            op.compilation_errors.AddRange(errors.Take(Math.Max(0, 100 - op.compilation_errors.Count)));
            op.updated_at = Timestamp(now);
            Persist(op, now);
        }
        private void Finish(EditorOperation op, string status, string code, string message, double now)
        {
            op.status = status; op.error_code = code; op.finished_at = Timestamp(now);
            Change(op, status, message, now);
        }
        private void Change(EditorOperation op, string phase, string message, double now, bool force = false)
        {
            // A status label can already have been observed while Unity was busy. Never
            // deduplicate the durable step transition that authorizes a native action.
            if (!force && !op.Terminal && op.phase == phase && op.history.Count > 0) return;
            op.phase = phase; op.message = message; op.updated_at = Timestamp(now);
            var entry = new EditorOperationEvent { phase = phase, message = message, timestamp = op.updated_at };
            op.history.Add(entry);
            Persist(op, now, entry);
        }

        private void Persist(EditorOperation op, double now, EditorOperationEvent unconfirmedEntry = null)
        {
            var previousWriter = op.last_writer;
            var trimmed = op.history.Count > 100 ? op.history[0] : null;
            if (trimmed != null) op.history.RemoveAt(0);
            op.last_writer = writer;
            op.journal_persisted = true;
            try { persist(); }
            catch
            {
                // The attempted transition is not durable. In particular, a failed start
                // must not leave a runnable receipt, and a failed final save isn't "ready"
                // even in the history. Current native Editor state remains independent.
                if (unconfirmedEntry != null) op.history.Remove(unconfirmedEntry);
                if (trimmed != null) op.history.Insert(0, trimmed);
                op.last_writer = previousWriter;
                op.journal_persisted = false;
                op.status = op.phase = "failed";
                op.error_code = "OPERATION_JOURNAL_UNAVAILABLE";
                op.message = "Operation state could not be persisted. No further steps will be dispatched.";
                op.updated_at = op.finished_at = Timestamp(now);
                op.history.Add(new EditorOperationEvent { phase = op.phase, message = op.message, timestamp = op.updated_at });
                if (op.history.Count > 100) op.history.RemoveAt(0);
                throw;
            }
        }
        private static string Timestamp(double seconds) => DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000)).ToString("O");
    }
}
