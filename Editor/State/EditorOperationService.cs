// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.Tools.Helpers;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Funplay.Editor.State
{
    [InitializeOnLoad]
    internal static class EditorOperationService
    {
        private const string SessionKey = "Funplay.EditorOperation.Session";
        internal static readonly string JournalPath;
        private static readonly EditorOperationJournal Journal;
        private static readonly bool IsImportWorker;
        private static readonly EditorOperationWriter Writer;
        private static readonly List<EditorOperation> Operations;
        private static readonly EditorOperationCoordinator Coordinator;
        private static Task<EditorRefreshResult> refreshTask;
        private static string refreshError;
        private static bool recoveredRefresh;
        internal static string JournalError { get; private set; }
        private static JObject journalDiagnostic;
        internal static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
        internal static bool HasActive => Coordinator?.Active != null;
        internal static string ActiveId => Coordinator?.Active?.operation_id;

        static EditorOperationService()
        {
            // Unity runs InitializeOnLoad in asset import workers as well. They share the
            // project's Library but don't share the main Editor's SessionState. Refuse
            // ownership before touching the journal or registering any lifecycle callbacks.
            IsImportWorker = AssetDatabase.IsAssetImportWorkerProcess();
            if (IsImportWorker) return;
            var session = SessionState.GetString(SessionKey, "");
            if (string.IsNullOrEmpty(session)) { session = Guid.NewGuid().ToString("N"); SessionState.SetString(SessionKey, session); }
            Writer = CaptureWriter(session);
            JournalPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library/FunplayMcp/Operations/editor-operations.json");
            Journal = new EditorOperationJournal(JournalPath);
            Operations = new List<EditorOperation>();
            try
            {
                Operations = Journal.Load();
            }
            catch (Exception ex) { RecordJournalFailure("load_operation_journal", ex); }
            try { Coordinator = new EditorOperationCoordinator(Operations, session, Save, Now, Writer); }
            catch (Exception ex)
            {
                // The failed transition is already terminal in memory. Preserve its ID and
                // prior history for readers, and keep admission closed.
                RecordJournalFailure("recover_operation_journal", ex);
                Coordinator = new EditorOperationCoordinator(Operations, session, Save, Now, Writer);
            }
            recoveredRefresh = Coordinator.Active?.step == 2 && Coordinator.Active.refresh_assets;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += () => WithWritableJournal(() => Coordinator.Reload(Now));
            CompilationPipeline.assemblyCompilationFinished += (_, messages) => WithWritableJournal(() =>
                Coordinator.CompilerErrors(messages.Where(x => x.type == CompilerMessageType.Error)
                    .Select(x => $"{x.file}({x.line},{x.column}): {x.message}"), Now));
        }

        internal static object CurrentEditor()
        {
            var state = Snapshot();
            return new {
            is_compiling = state.is_compiling, is_updating = state.is_updating,
            is_playing = state.is_playing, is_changing_play_mode = state.is_changing_play_mode,
            compilation_failed = state.compilation_failed, refresh_pending = state.refresh_pending,
            refresh_error = state.refresh_error, ready = state.ready,
            readiness_scope = "editor_import_compile_mode_only", player = PlayerLoopWitness.Snapshot(),
            context = MCPProjectContext.Current
            };
        }
        internal static EditorOperationSnapshot Snapshot() => new EditorOperationSnapshot
        {
            is_compiling = EditorApplication.isCompiling, is_updating = EditorApplication.isUpdating,
            is_playing = EditorApplication.isPlaying,
            is_changing_play_mode = EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode,
            compilation_failed = EditorUtility.scriptCompilationFailed,
            refresh_pending = refreshTask != null && !refreshTask.IsCompleted,
            refresh_error = refreshError
        };
        internal static object Start(string target, bool refresh, int timeout, string key)
        {
            if (IsImportWorker) return ImportWorkerUnavailable();
            if (JournalError != null) return JournalUnavailable();
            try
            {
                // Idempotent lookup must work even while the original operation imports assets.
                var previous = !string.IsNullOrWhiteSpace(key) ? Operations.LastOrDefault(x => x.request_key == key) : null;
                if (previous == null && refreshTask != null && !refreshTask.IsCompleted && Coordinator.Active == null)
                    return Response.Error("REFRESH_STILL_RUNNING", new { current_editor = CurrentEditor() });
                var op = Coordinator.Start(target, refresh, timeout, key, Now);
                if (previous == null) { refreshTask = null; refreshError = null; recoveredRefresh = false; }
                return Receipt(op);
            }
            catch (Exception) when (JournalError != null) { return JournalUnavailable(); }
            catch (ArgumentException ex) { return Response.Error("INVALID_ARGUMENT", new { detail = ex.Message }); }
            catch (InvalidOperationException ex) { return Response.Error(ex.Message, new { active_operation_id = Coordinator.Active?.operation_id }); }
            catch (Exception ex) { return Response.Error("OPERATION_JOURNAL_UNAVAILABLE", new { detail = ex.Message }); }
        }
        internal static object Get(string id, string key)
        {
            if (IsImportWorker) return ImportWorkerUnavailable();
            if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(key)) return Response.Error("OPERATION_ID_OR_REQUEST_KEY_REQUIRED");
            var op = Operations.LastOrDefault(x => (string.IsNullOrEmpty(id) || x.operation_id == id) && (string.IsNullOrEmpty(key) || x.request_key == key));
            if (op != null) return Receipt(op);
            return JournalError == null ? Response.Error("OPERATION_NOT_FOUND", new { retained = 32 }) : JournalUnavailable();
        }
        internal static object List() => IsImportWorker ? ImportWorkerUnavailable() : Response.Success("Recent editor operations (newest first).", new
        { operations = Operations.AsEnumerable().Reverse().ToArray(), current_editor = CurrentEditor(), journal_path = JournalPath, journal_error = JournalError, journal_diagnostic = journalDiagnostic });
        internal static object Cancel(string id)
        {
            if (IsImportWorker) return ImportWorkerUnavailable();
            var op = Operations.LastOrDefault(x => x.operation_id == id);
            if (op == null) return Response.Error("OPERATION_NOT_FOUND");
            if (JournalError != null) return JournalUnavailable();
            try { Coordinator.Cancel(op, Now); }
            catch (Exception) when (JournalError != null) { return JournalUnavailable(); }
            return Receipt(op);
        }
        private static object Receipt(EditorOperation op) => Response.Success("Inspect operation.status; this envelope only acknowledges the query.", new
        { operation = op, current_editor = CurrentEditor(), journal_path = JournalPath, poll_after_ms = 1000, journal_error = JournalError, journal_diagnostic = journalDiagnostic });
        private static void Tick()
        {
            if (Coordinator.Active == null || JournalError != null) return;
            try
            {
                if (refreshTask != null && refreshTask.IsCompleted)
                {
                    if (refreshTask.IsFaulted) refreshError = refreshTask.Exception?.GetBaseException().Message;
                    else if (refreshTask.IsCanceled) refreshError = "Refresh was interrupted.";
                    else if (refreshTask.Result.ScriptChangesStillPending) refreshError = "Script changes are still pending; a refresh interceptor may be active.";
                    refreshTask = null;
                }
                if (recoveredRefresh && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                {
                    // Reload destroys Tasks. Reconcile imported code, without repeating the refresh side effect.
                    recoveredRefresh = false;
                    if (EditorRefreshHelper.CaptureScriptChangeState(true).HasPendingScriptChanges)
                        refreshError = "Scripts are still pending after reload. Start a new preparation after inspecting compilation errors.";
                }
                switch (Coordinator.Tick(Snapshot(), Now))
                {
                    case EditorOperationAction.ExitPlay: EditorApplication.isPlaying = false; break;
                    case EditorOperationAction.Refresh:
                        refreshError = null;
                        refreshTask = EditorRefreshHelper.RefreshAndRequestCompilationAsync();
                        break;
                    case EditorOperationAction.EnterPlay: EditorApplication.isPlaying = true; break;
                }
            }
            catch (Exception ex)
            {
                // A persistence failure already made the receipt terminal in memory.
                WithWritableJournal(() => Coordinator.Fail("EDITOR_OPERATION_FAILED", ex.Message, Now));
            }
        }

        private static void WithWritableJournal(Action action)
        {
            if (JournalError != null) return;
            try { action(); }
            catch (Exception) when (JournalError != null) { /* The receipt retains the storage failure. */ }
        }

        private static object JournalUnavailable() => Response.Error("OPERATION_JOURNAL_UNAVAILABLE",
            new { detail = JournalError, journal_path = JournalPath, journal_diagnostic = journalDiagnostic });

        private static object ImportWorkerUnavailable() => Response.Error("EDITOR_OPERATION_IMPORT_WORKER",
            new { is_asset_import_worker = true, journal_accessed = false });

        private static EditorOperationWriter CaptureWriter(string session)
        {
            var writer = new EditorOperationWriter { editor_session = session, editor_epoch = MCPProjectContext.Current.editor_epoch };
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
            {
                writer.process_id = process.Id;
                try
                {
                    var start = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds();
                    if (start > 0) writer.process_start_ms = start;
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException ||
                    ex is NotSupportedException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
                { /* SessionState still identifies a continuous Editor session. */ }
            }
            return writer;
        }

        private static void RecordJournalFailure(string stage, Exception error)
        {
            JournalError = "Editor operation journal unavailable (" + error.GetType().Name + ").";
            journalDiagnostic = OperationDiagnostic.Capture(stage, error);
            journalDiagnostic.Remove("stack_methods");
            var reason = ExecutionAtomicFile.IntegrityReason(error is ExecutionStorageException storage ? storage.InnerException : error);
            if (reason != null) journalDiagnostic["integrity_reason"] = reason;
            journalDiagnostic["writer"] = ExecutionJson.Object(Writer);
        }

        private static void Save()
        {
            if (JournalError != null) throw new IOException(JournalError);
            try { Journal.Save(Operations); }
            catch (Exception ex) { RecordJournalFailure("save_operation_journal", ex); throw; }
        }
    }
}
