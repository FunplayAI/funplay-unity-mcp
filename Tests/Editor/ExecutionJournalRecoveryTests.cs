// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.IO;
using System.Linq;
using System.Text;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.State;
using Funplay.Editor.Tools.Helpers;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Funplay.Editor.Tests
{
    public sealed class ExecutionJournalRecoveryTests
    {
        private string root;
        private readonly ProjectExecutionContext context = new ProjectExecutionContext { project_id = new string('a', 64),
            instance_id = "owned-io-session", project_path = "/owned/fixture", editor_epoch = "epoch" };
        [SetUp] public void SetUp() => root = Path.Combine(Path.GetTempPath(), "FunplayJournalRecovery_" + Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }
        private ExecutionJobRecord Complete(ExecutionJobStore store, string key = "write-once")
        {
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("same"), key, "execute_code", 300, context, out var record, out _));
            var trace = new ScriptExecutionTrace { Id = record.job_id, Executed = true };
            store.Complete(record.job_id, ToolResultSerializer.Serialize(ExecutionResultEnvelope.Wrap(Response.Success("done", new { returnValue = 42 }), trace)), trace);
            return record;
        }
        private sealed class NativeIoError : IOException
        {
            internal NativeIoError(int code, int facility = unchecked((int)0x80070000))
                : base("PRIVATE /Users/private/locked-journal") { HResult = facility | code; }
        }
        private string JournalPath => Path.Combine(root, "journal.json");
        private static JObject Recover(ExecutionJobStore store) => ExecutionJson.Object(store.RecoverJournal());
        private static string IntegrityReason(JObject reply) => (string)reply["data"]["journal_diagnostic"]["integrity_reason"];
        private void LoseBaseline(ExecutionJobStore store, ExecutionJobRecord receipt)
        {
            Assert.Throws<InvalidDataException>(() => store.Update(receipt.job_id, x => x.persist_ms = 15));
            Assert.AreEqual("FILE_CHANGED", (string)store.JournalDiagnostic["integrity_reason"]);
        }

        private static EditorJournalWriter Writer(int pid) => new EditorJournalWriter
        {
            process_id = pid, process_start_ms = 1_796_823_000_000L + pid,
            editor_session = new string('b', 32), editor_epoch = new string('c', 32)
        };

        [Test]
        public void OldJournalIsReadUnchangedUntilNextVerifiedWriteStampsItsWriter()
        {
            var receipt = Complete(new ExecutionJobStore(root));
            string original = File.ReadAllText(JournalPath);
            Assert.IsNull(ExecutionJson.Parse(original)["last_writer"]);
            var writer = Writer(123);
            var store = new ExecutionJobStore(root, writer: writer);
            Assert.AreEqual(original, File.ReadAllText(JournalPath));
            Assert.IsNull(store.Read(receipt.job_id, null, diagnostics: true)["data"]["journal_last_writer"]);

            store.Update(receipt.job_id, job => job.persist_ms = 2);
            var saved = ExecutionJson.Parse(File.ReadAllText(JournalPath));
            Assert.AreEqual(1, (int)saved["schema_version"]);
            Assert.IsTrue(JToken.DeepEquals(ExecutionJson.Object(writer), saved["last_writer"]));
            Assert.IsNull(store.Read(receipt.job_id, null)["data"]["journal_last_writer"]);
            var loaded = new ExecutionJobStore(root, writer: Writer(456));
            var read = loaded.Read(receipt.job_id, null, diagnostics: true)["data"];
            Assert.IsTrue(JToken.DeepEquals(saved["last_writer"], read["journal_last_writer"]));
            Assert.AreEqual("sha256_verified", (string)read["result"]["integrity_status"]);
            Assert.AreEqual(2, (double)read["persist_ms"]);
        }

        [Test]
        public void ChangedJournalReportsBothWritersButStillRequiresExplicitCompatibleRecovery()
        {
            var localWriter = Writer(123);
            var store = new ExecutionJobStore(root, writer: localWriter);
            var first = Complete(store);
            var second = Complete(new ExecutionJobStore(root, writer: Writer(456)), "disk-only");
            string external = File.ReadAllText(JournalPath);
            Assert.AreEqual("EXECUTION_JOURNAL_UNAVAILABLE", (string)ExecutionJson.Object(store.Admit(
                ExecutionJobStore.Hash("local"), "admission-once", "execute_code", 300, context, out _, out _))["code"]);
            var diag = store.JournalDiagnostic;
            Assert.AreEqual("FILE_CHANGED", (string)diag["integrity_reason"]);
            Assert.AreEqual(123, (int)diag["writer"]["process_id"]);
            Assert.AreEqual(localWriter.process_start_ms.Value, (long)diag["last_confirmed_writer"]["process_start_ms"]);
            Assert.AreEqual(456, (int)diag["observed_last_writer"]["process_id"]);
            Assert.AreEqual(external, File.ReadAllText(JournalPath), "Observing a writer cannot authorize an overwrite.");

            var recovered = Recover(store);
            Assert.IsTrue((bool)recovered["success"], recovered.ToString());
            Assert.IsTrue((bool)recovered["data"]["adopted_external_journal"]);
            Assert.AreEqual(0, (int)recovered["data"]["commands_replayed"]);
            var saved = ExecutionJson.Parse(File.ReadAllText(JournalPath));
            Assert.AreEqual(123, (int)saved["last_writer"]["process_id"]);
            Assert.AreEqual(3, saved["keys"].Count());
            Assert.AreEqual(first.job_id, store.Find(null, "write-once").job_id);
            Assert.AreEqual(second.job_id, store.Find(null, "disk-only").job_id);
            Assert.IsFalse(store.Find(null, "admission-once").executed.Value);
        }

        [Test]
        public void AdvisoryWriterMetadataCannotExposeRawValuesOrInvalidateValidJobs()
        {
            var receipt = Complete(new ExecutionJobStore(root, writer: Writer(123)));
            var changed = ExecutionJson.Parse(File.ReadAllText(JournalPath));
            changed["last_writer"] = new JObject { ["process_id"] = 456, ["process_start_ms"] = "/PRIVATE/path",
                ["editor_session"] = "/PRIVATE/session", ["editor_epoch"] = new JObject(), ["details"] = "/PRIVATE/details" };
            string text = changed.ToString(Newtonsoft.Json.Formatting.None);
            File.WriteAllText(JournalPath, text);
            var loaded = new ExecutionJobStore(root, writer: Writer(789));
            Assert.IsNull(loaded.Error);
            var read = loaded.Read(receipt.job_id, null, diagnostics: true);
            var hint = read["data"]["journal_last_writer"];
            Assert.AreEqual(456, (int)hint["process_id"]);
            Assert.AreEqual(JTokenType.Null, hint["process_start_ms"].Type);
            StringAssert.DoesNotContain("PRIVATE", hint.ToString());
            Assert.AreEqual(receipt.job_id, loaded.Find(null, "write-once").job_id);
            Assert.AreEqual(text, File.ReadAllText(JournalPath));
        }

        [TestCase(32)] [TestCase(33)] [TestCase(1175)]
        public void KnownReplacementErrorsRetryOnlyTheAtomicWriteAndKeepTheOriginalUntilCommit(int nativeCode)
        {
            int replacements = 0; string original = null, firstTemporary = null;
            var store = new ExecutionJobStore(root, replace: (temp, target) => {
                if (original != null)
                {
                    Assert.AreEqual(original, File.ReadAllText(target));
                    Assert.IsTrue(File.Exists(temp));
                    firstTemporary = firstTemporary ?? temp;
                    Assert.AreEqual(firstTemporary, temp, "Retries must reuse the same replacement file.");
                    if (++replacements <= 2) throw new NativeIoError(nativeCode);
                }
                File.Replace(temp, target, null);
            });
            var record = Complete(store); original = File.ReadAllText(Path.Combine(root, "journal.json"));
            int updates = 0;
            store.Update(record.job_id, x => { updates++; x.persist_ms = 7; });
            Assert.IsNull(store.Error); Assert.AreEqual(3, replacements); Assert.AreEqual(1, updates);
            Assert.AreEqual(7, new ExecutionJobStore(root).Find(record.job_id).persist_ms);
            Assert.AreEqual(0, Directory.GetFiles(root, "*.tmp").Length);
            original = null;
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("following"), "following", "execute_code", 300, context, out var next, out _));
            Assert.AreEqual("queued", next.status, "A recovered write must not block the next request.");
        }
        [TestCase(32, 3)][TestCase(33, 3)][TestCase(1175, 3)][TestCase(5, 1)][TestCase(112, 1)]
        public void FailedAtomicWritePreservesHistoryAndExplicitRecoveryRetainsKeys(int nativeCode, int attempts)
        {
            bool fail = false; int actual = 0;
            var store = new ExecutionJobStore(root, replace: (temp, target) => { if (fail) { actual++; throw new NativeIoError(nativeCode); } File.Replace(temp, target, null); });
            var record = Complete(store); string path = Path.Combine(root, "journal.json"), original = File.ReadAllText(path);
            string result = File.ReadAllText(Path.Combine(root, record.job_id + ".result.json")); fail = true;
            var failure = Assert.Throws<ExecutionStorageException>(() => store.Update(record.job_id, x => x.phase = "serializing"));
            Assert.AreEqual(attempts, actual); Assert.AreEqual(original, File.ReadAllText(path));
            store.FailInMemory(record.job_id, new ScriptExecutionTrace { Id = record.job_id, Executed = true, Phase = "serializing" }, failure);
            var observed = store.Read(record.job_id, null, diagnostics: true);
            Assert.IsFalse((bool)observed["data"]["journal_available"]); Assert.IsTrue((bool)observed["data"]["executed"]);
            var detail = observed["data"]["journal_diagnostic"];
            Assert.AreEqual("replace_existing", (string)detail["io_operation"]); Assert.AreEqual("journal", (string)detail["file_role"]);
            Assert.AreEqual(nativeCode, (int)detail["native_error_code"]); Assert.AreEqual(attempts, (int)detail["io_attempts"]);
            StringAssert.DoesNotContain("PRIVATE", observed.ToString()); StringAssert.DoesNotContain("/Users/private", observed.ToString());
            Assert.AreEqual(original, File.ReadAllText(path), "A read must not perform recovery or another persistence attempt.");
            Assert.AreEqual("EXECUTION_JOURNAL_UNAVAILABLE", (string)ExecutionJson.Object(
                store.Admit(ExecutionJobStore.Hash("blocked"), "blocked", "execute_code", 300, context, out _, out _))["code"]);
            Assert.AreEqual(attempts, actual, "Admission must remain closed after exhausted retries.");
            Assert.IsFalse((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            fail = false; var recovered = ExecutionJson.Object(store.RecoverJournal()); Assert.IsTrue((bool)recovered["success"], recovered.ToString());
            Assert.AreEqual(0, (int)recovered["data"]["commands_replayed"]); Assert.AreEqual(1, (int)recovered["data"]["protected_keys"]);
            Assert.IsNull(store.Error); Assert.AreEqual(result, File.ReadAllText(Path.Combine(root, record.job_id + ".result.json")));
            store = new ExecutionJobStore(root); Assert.IsNull(store.Error);
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("same"), "write-once", "execute_code", 300, context, out var repeated, out bool existing));
            Assert.IsTrue(existing); Assert.AreEqual(record.job_id, repeated.job_id); Assert.IsTrue(repeated.executed.Value);
        }
        [Test] public void FailedAdmissionRecoveryPreservesTheNeverExecutedReceiptRatherThanRequeuingIt()
        {
            bool fail = false;
            var store = new ExecutionJobStore(root, replace: (temp, target) => { if (fail) throw new NativeIoError(5); File.Replace(temp, target, null); });
            Complete(store); fail = true;
            Assert.IsNotNull(store.Admit(ExecutionJobStore.Hash("new"), "new-key", "execute_code", 300, context, out _, out _));
            var rejected = store.Find(null, "new-key"); Assert.IsNotNull(rejected); Assert.IsFalse(rejected.executed.Value);
            fail = false; Assert.IsTrue((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("new"), "new-key", "execute_code", 300, context, out var repeated, out bool existing));
            Assert.IsTrue(existing); Assert.AreEqual(rejected.job_id, repeated.job_id); Assert.AreEqual("failed", repeated.status); Assert.IsNull(store.ActiveId);
        }

        [Test]
        public void RecoveryAdoptsAValidExternallyRewrittenJournalAndKeepsBothSidesKeys()
        {
            var store = new ExecutionJobStore(root);
            var common = Complete(store);
            var other = new ExecutionJobStore(root);
            var diskOnly = Complete(other, "disk-only");
            string path = Path.Combine(root, "journal.json"), diskBytes = File.ReadAllText(path);
            var hash = ExecutionJobStore.Hash("local");
            Assert.AreEqual("EXECUTION_JOURNAL_UNAVAILABLE", (string)ExecutionJson.Object(
                store.Admit(hash, "memory-only", "execute_code", 300, context, out _, out _))["code"]);
            var memoryOnly = store.Find(null, "memory-only");
            Assert.IsFalse(memoryOnly.executed.Value);
            Assert.AreEqual(diskBytes, File.ReadAllText(path));

            var recovered = ExecutionJson.Object(store.RecoverJournal());
            Assert.IsTrue((bool)recovered["success"], recovered.ToString());
            Assert.IsTrue((bool)recovered["data"]["adopted_external_journal"]);
            Assert.AreEqual(0, (int)recovered["data"]["commands_replayed"]);
            Assert.AreEqual(3, (int)recovered["data"]["protected_keys"]);
            Assert.IsNull(store.ActiveId); Assert.IsNull(store.Error);

            var fresh = new ExecutionJobStore(root);
            Assert.IsNull(fresh.Error);
            Assert.AreEqual(common.job_id, fresh.Find(null, "write-once").job_id);
            Assert.AreEqual(diskOnly.job_id, fresh.Find(null, "disk-only").job_id);
            Assert.AreEqual(42, (int)fresh.Read(diskOnly.job_id, null)["data"]["output"]["returnValue"]);
            Assert.IsNull(fresh.Admit(hash, "memory-only", "execute_code", 300, context, out var repeated, out bool existing));
            Assert.IsTrue(existing); Assert.AreEqual(memoryOnly.job_id, repeated.job_id);
            Assert.IsFalse(repeated.executed.Value); Assert.IsNull(fresh.ActiveId);
        }

        [TestCase(false)][TestCase(true)]
        public void RecoveryRetainsTheNewerCompatibleReceiptFromEitherSide(bool diskNewer)
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            Complete(other, "external");
            if (diskNewer)
            {
                other.Update(shared.job_id, x => x.persist_ms = 29);
                other.Update(shared.job_id, x => x.persist_ms = 30);
            }
            LoseBaseline(store, shared);
            Assert.IsTrue((bool)Recover(store)["success"]);
            Assert.AreEqual(diskNewer ? 30 : 15, new ExecutionJobStore(root).Find(shared.job_id).persist_ms);
        }

        [TestCase("queued", "interrupted", false)]
        [TestCase("executing", "outcome_unknown", null)]
        [TestCase("serializing", "outcome_unknown", true)]
        public void RecoveryClassifiesDiskOnlyUnfinishedReceiptsWithoutRescheduling(string phase, string expected, bool? executed)
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            var signature = ExecutionJobStore.Hash("abandoned");
            Assert.IsNull(other.Admit(signature, "abandoned", "execute_code", 300, context, out var abandoned, out _));
            if (phase != "queued")
                other.Update(abandoned.job_id, x =>
                {
                    x.status = "running"; x.phase = phase; x.executed = executed;
                    x.execution_status = executed == true ? "returned" : "running";
                });
            LoseBaseline(store, shared);

            Assert.IsTrue((bool)Recover(store)["success"]);
            Assert.IsNull(store.ActiveId);
            Assert.IsNull(store.Admit(signature, "abandoned", "execute_code", 300, context, out var receipt, out bool existing));
            Assert.IsTrue(existing); Assert.AreEqual(expected, receipt.status);
            Assert.AreEqual(abandoned.job_id, receipt.job_id); Assert.AreEqual(executed, receipt.executed);
            Assert.AreEqual("recovered_without_replay", receipt.phase);
            Assert.IsFalse(receipt.result_success);
            Assert.IsNull(new ExecutionJobStore(root).ActiveId);
        }

        [TestCase(false)][TestCase(true)]
        public void RecoveryRefusesConflictingKeyBindingsEvenForAnEvictedReceipt(bool tombstone)
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            other.Forget(shared.job_id, true);
            var conflict = Complete(other);
            Assert.AreNotEqual(shared.job_id, conflict.job_id);
            if (tombstone)
            {
                var json = JObject.Parse(File.ReadAllText(JournalPath));
                ((JArray)json["jobs"]).Clear(); File.WriteAllText(JournalPath, json.ToString());
                Assert.IsNull(new ExecutionJobStore(root).Error, "Tombstones with no receipt are valid journal history.");
            }
            LoseBaseline(store, shared); string before = File.ReadAllText(JournalPath);

            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]);
            Assert.AreEqual("KEY_BINDING_CONFLICT", IntegrityReason(refused));
            Assert.AreEqual(before, File.ReadAllText(JournalPath));
            Assert.AreEqual(shared.job_id, store.Find(null, "write-once").job_id);
            Assert.IsNotNull(store.Error);
            StringAssert.DoesNotContain("write-once", refused.ToString());
        }

        [TestCase("same_revision", "RECEIPT_REVISION_CONFLICT")]
        [TestCase("changed_identity", "RECEIPT_IDENTITY_CONFLICT")]
        [TestCase("lost_execution", "RECEIPT_EVIDENCE_CONFLICT")]
        [TestCase("lost_result", "RECEIPT_EVIDENCE_CONFLICT")]
        [TestCase("returned_to_queue", "RECEIPT_EVIDENCE_CONFLICT")]
        public void RecoveryRefusesReceiptsWithContradictoryEvidence(string change, string reason)
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var json = JObject.Parse(File.ReadAllText(JournalPath));
            var receipt = (JObject)json["jobs"][0];
            // LoseBaseline below advances the local revision once without saving.
            receipt["revision"] = (int)receipt["revision"] + (change == "same_revision" ? 1 : 2);
            switch (change)
            {
                case "same_revision": receipt["persist_ms"] = 99; break;
                case "changed_identity": receipt["context"]["project_id"] = new string('b', 64); break;
                case "lost_execution": receipt["executed"] = false; break;
                case "lost_result": receipt["result_sha256"] = JValue.CreateNull(); break;
                case "returned_to_queue": receipt["status"] = "queued"; break;
            }
            string newer = json.ToString();
            File.WriteAllText(JournalPath, newer);
            LoseBaseline(store, shared);

            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]); Assert.AreEqual(reason, IntegrityReason(refused));
            Assert.AreEqual(newer, File.ReadAllText(JournalPath));
            Assert.AreEqual("completed", store.Find(shared.job_id).status);
            Assert.IsTrue(store.Find(shared.job_id).executed.Value); Assert.IsNotNull(store.Error);
        }

        [Test]
        public void RecoveryKeepsItsOldSnapshotWhenDiskChangesAgainDuringReplacement()
        {
            bool race = false; int racedWrites = 0; string racingBytes = null;
            var store = new ExecutionJobStore(root, replace: (temporary, destination) =>
            {
                if (race)
                {
                    racedWrites++;
                    File.WriteAllText(destination, racingBytes);
                    throw new NativeIoError(1175);
                }
                File.Replace(temporary, destination, null);
            });
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            var incoming = Complete(other, "incoming");
            var subsequent = JObject.Parse(File.ReadAllText(JournalPath));
            subsequent["jobs"][1]["revision"] = (int)subsequent["jobs"][1]["revision"] + 1;
            subsequent["jobs"][1]["persist_ms"] = 40;
            racingBytes = subsequent.ToString();
            LoseBaseline(store, shared);
            race = true;

            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]); Assert.AreEqual("FILE_CHANGED", IntegrityReason(refused));
            Assert.AreEqual(racingBytes, File.ReadAllText(JournalPath));
            Assert.AreEqual(1, racedWrites); Assert.IsNull(store.Find(incoming.job_id)); Assert.IsNotNull(store.Error);
            Assert.AreEqual(15, store.Find(shared.job_id).persist_ms);
            race = false;
            Assert.IsTrue((bool)Recover(store)["success"]);
            Assert.AreEqual(40, store.Find(incoming.job_id).persist_ms);
        }

        [Test]
        public void RecoveryFailureAfterCommitDoesNotExposeCandidateAndCanBeVerifiedLater()
        {
            bool unconfirmed = false;
            var store = new ExecutionJobStore(root, replace: (temporary, destination) =>
            {
                File.Replace(temporary, destination, null);
                if (unconfirmed) throw new UnauthorizedAccessException("PRIVATE /private/location");
            });
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            var incoming = Complete(other, "incoming");
            LoseBaseline(store, shared);
            unconfirmed = true;
            var failed = Recover(store);
            Assert.IsFalse((bool)failed["success"]);
            Assert.IsNull(store.Find(incoming.job_id)); Assert.IsNotNull(store.Error);
            StringAssert.DoesNotContain("PRIVATE", failed.ToString());
            Assert.AreEqual(15, new ExecutionJobStore(root).Find(shared.job_id).persist_ms);

            unconfirmed = false;
            Assert.IsTrue((bool)Recover(store)["success"]);
            Assert.AreEqual(incoming.job_id, store.Find(null, "incoming").job_id);
        }

        [Test]
        public void RecoveryKeepsAnExactBackupOfAdoptedLegacyBytes()
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var other = new ExecutionJobStore(root);
            var incoming = Complete(other, "incoming");
            var json = JObject.Parse(File.ReadAllText(JournalPath));
            json["jobs"] = new JObject
            {
                ["$type"] = "System.Collections.Generic.List`1[[Funplay.Editor.State.ExecutionJobRecord, Funplay.Editor]], mscorlib",
                ["$values"] = json["jobs"].DeepClone()
            };
            File.WriteAllText(JournalPath, json.ToString(), new UTF8Encoding(true));
            byte[] legacy = File.ReadAllBytes(JournalPath);
            LoseBaseline(store, shared);

            Assert.IsTrue((bool)Recover(store)["success"]);
            Assert.IsInstanceOf<JArray>(JObject.Parse(File.ReadAllText(JournalPath))["jobs"]);
            CollectionAssert.AreEqual(legacy, File.ReadAllBytes(Path.Combine(root, store.LegacyBackup)));
            Assert.AreEqual(incoming.job_id, store.Find(null, "incoming").job_id);
        }

        [Test]
        public void RecoveryCapsReceiptMetadataWithoutDeletingSnapshotsOrTombstones()
        {
            var store = new ExecutionJobStore(root, () => 1);
            var oldest = Complete(store);
            var disk = new ExecutionJournal();
            var json = JObject.Parse(File.ReadAllText(JournalPath));
            for (int i = 0; i < ExecutionJobStore.MaxRecords; ++i)
            {
                var job = json["jobs"][0].ToObject<ExecutionJobRecord>(ExecutionJson.Serializer());
                job.job_id = Guid.NewGuid().ToString("N");
                job.key_hash = null; job.created_ms = 2 + i; job.result_sha256 = null; job.result_bytes = 0;
                disk.jobs.Add(job);
            }
            string resultPath = Path.Combine(root, oldest.job_id + ".result.json");
            var snapshot = File.ReadAllBytes(resultPath);
            File.WriteAllText(JournalPath, ExecutionJson.Serialize(disk));
            LoseBaseline(store, oldest);

            var recovered = Recover(store);
            Assert.IsTrue((bool)recovered["success"], recovered.ToString());
            Assert.AreEqual(ExecutionJobStore.MaxRecords, (int)recovered["data"]["records"]);
            Assert.AreEqual(1, (int)recovered["data"]["evicted_receipts"]);
            Assert.AreEqual(1, (int)recovered["data"]["protected_keys"]);
            CollectionAssert.AreEqual(snapshot, File.ReadAllBytes(resultPath));
            var fresh = new ExecutionJobStore(root);
            Assert.AreEqual("EXECUTION_RECEIPT_EXPIRED", (string)ExecutionJson.Object(
                fresh.Admit(ExecutionJobStore.Hash("same"), "write-once", "execute_code", 300, context, out _, out _))["code"]);
        }

        [Test]
        public void RecoveryRollsTheCombinedHistoryWithoutDiscardingOldKeys()
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var disk = new ExecutionJournal();
            for (int i = 0; i < ExecutionJobStore.DefaultKeyLimit; ++i)
                disk.keys.Add(new ExecutionKeyRecord { key_hash = ExecutionJobStore.Hash("external " + i),
                    request_hash = shared.request_hash, job_id = Guid.NewGuid().ToString("N"),
                    instance_id = context.instance_id, source_tool = "execute_code" });
            string original = ExecutionJson.Serialize(disk);
            File.WriteAllText(JournalPath, original); LoseBaseline(store, shared);

            var recovered = Recover(store);
            Assert.IsTrue((bool)recovered["success"], recovered.ToString());
            Assert.AreEqual(4097, (int)recovered["data"]["protected_keys"]);
            Assert.AreEqual(0, (int)recovered["data"]["commands_replayed"]);
            var restarted = new ExecutionJobStore(root);
            Assert.IsNull(restarted.Error);
            Assert.AreEqual(shared.job_id, restarted.Find(null, "write-once").job_id);
            Assert.AreEqual(4096, (int)restarted.KeyCapacity["used"]);
            Assert.AreEqual(1, (int)restarted.KeyCapacity["archived"]);
            Assert.AreEqual("EXECUTION_RECEIPT_EXPIRED", (string)restarted.Read(null, "external 0")["code"]);
        }

        [Test]
        public void RecoveryRefusesResultQuotaOverflowWithoutDeletingCachedBytes()
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            var disk = new ExecutionJournal();
            var completed = store.Find(shared.job_id);
            for (int i = 0; i < 4; i++)
            {
                var job = ExecutionJson.Copy(completed);
                job.job_id = Guid.NewGuid().ToString("N"); job.key_hash = null;
                job.result_bytes = ToolResultSerializer.MaxBytes;
                disk.jobs.Add(job);
            }
            string original = ExecutionJson.Serialize(disk);
            File.WriteAllText(JournalPath, original); LoseBaseline(store, shared);
            string resultPath = Path.Combine(root, shared.job_id + ".result.json");
            var bytes = File.ReadAllBytes(resultPath);

            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]); Assert.AreEqual("TRACKED_RESULT_CAPACITY", IntegrityReason(refused));
            Assert.AreEqual(original, File.ReadAllText(JournalPath));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(resultPath));
        }

        [Test]
        public void FailedForgetDoesNotRemoveProtectionFromSubsequentRecovery()
        {
            bool fail = false;
            var store = new ExecutionJobStore(root, replace: (temp, destination) =>
            {
                if (fail) throw new NativeIoError(5);
                File.Replace(temp, destination, null);
            });
            var shared = Complete(store); fail = true;
            Assert.Throws<ExecutionStorageException>(() => store.Forget(shared.job_id, true));
            Assert.AreEqual(shared.job_id, store.Find(null, "write-once").job_id);
            fail = false; Assert.IsTrue((bool)Recover(store)["success"]);
            var fresh = new ExecutionJobStore(root);
            Assert.AreEqual(shared.job_id, fresh.Find(null, "write-once").job_id);
        }

        [Test]
        public void RecoveryReportsAnOversizedFileWithAStableReason()
        {
            var store = new ExecutionJobStore(root);
            var shared = Complete(store);
            using (var file = new FileStream(JournalPath, FileMode.Open, FileAccess.Write))
                file.SetLength(ExecutionAtomicFile.MaxJournalBytes + 1L);
            Assert.Throws<InvalidDataException>(() => store.Update(shared.job_id, x => x.persist_ms = 1));
            Assert.AreEqual("FILE_SIZE_LIMIT", (string)store.JournalDiagnostic["integrity_reason"]);
            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]);
            Assert.AreEqual("FILE_SIZE_LIMIT", IntegrityReason(refused));
            Assert.AreEqual(ExecutionAtomicFile.MaxJournalBytes + 1L, new FileInfo(JournalPath).Length);
        }
        [TestCase(false)][TestCase(true)] public void RecoveryDoesNotOverwriteAnExternallyChangedOrDeletedJournal(bool delete)
        {
            bool fail = false;
            var store = new ExecutionJobStore(root, replace: (temp, target) => { if (fail) throw new NativeIoError(5); File.Replace(temp, target, null); });
            var record = Complete(store); fail = true;
            var failure = Assert.Throws<ExecutionStorageException>(() => store.Update(record.job_id, x => x.persist_ms = 7));
            store.FailInMemory(record.job_id, new ScriptExecutionTrace { Executed = true }, failure); fail = false;
            string path = Path.Combine(root, "journal.json"); if (delete) File.Delete(path); else File.AppendAllText(path, "changed externally");
            string expected = delete ? null : File.ReadAllText(path);
            var refused = Recover(store);
            Assert.IsFalse((bool)refused["success"]); Assert.IsNotNull(store.Error);
            if (delete) Assert.AreEqual("FILE_MISSING", IntegrityReason(refused));
            if (delete) Assert.IsFalse(File.Exists(path)); else Assert.AreEqual(expected, File.ReadAllText(path));
        }
        [Test] public void RecoveringAnUnreadableJournalNeverTurnsAMissingFileIntoAnEmptyHistory()
        {
            Directory.CreateDirectory(root); string path = Path.Combine(root, "journal.json"); File.WriteAllText(path, "{bad");
            var store = new ExecutionJobStore(root); Assert.IsNotNull(store.Error); File.Delete(path);
            Assert.IsFalse((bool)ExecutionJson.Object(store.RecoverJournal())["success"]); Assert.IsFalse(File.Exists(path));
        }
        [Test] public void RecoveryRefusesAnActiveExecutionInsteadOfAssumingItCanBeRestarted()
        {
            var store = new ExecutionJobStore(root);
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("same"), "active", "execute_code", 300, context, out var job, out _));
            Assert.AreEqual("EXECUTION_STILL_RUNNING", (string)ExecutionJson.Object(store.RecoverJournal())["code"]);
            Assert.AreEqual("queued", store.Find(job.job_id).status);
        }
        [Test] public void ReplacementThatCommittedBeforeThrowingCanBeRecoveredWithoutReplaying()
        {
            bool failAfterCommit = false;
            var store = new ExecutionJobStore(root, replace: (temp, target) => {
                File.Replace(temp, target, null);
                if (failAfterCommit) throw new UnauthorizedAccessException("Unverified replacement error");
            });
            Complete(store); failAfterCommit = true;
            Assert.IsNotNull(store.Admit(ExecutionJobStore.Hash("next"), "commit-then-error", "execute_code", 300, context, out _, out _));
            string id = store.Find(null, "commit-then-error").job_id;
            failAfterCommit = false; Assert.IsTrue((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            store = new ExecutionJobStore(root); Assert.IsNull(store.Error);
            Assert.IsNull(store.Admit(ExecutionJobStore.Hash("next"), "commit-then-error", "execute_code", 300, context, out var repeated, out bool existing));
            Assert.IsTrue(existing); Assert.AreEqual(id, repeated.job_id); Assert.IsFalse(repeated.executed.Value);
            Assert.AreEqual("failed", repeated.status); Assert.IsNull(store.ActiveId);
        }
        [Test]
        public void ConfirmedReplacementAfterIOExceptionKeepsAdmissionOpenAndDoesNotRepeatIt()
        {
            bool throwAfterCommit = false;
            int faultingReplacements = 0;
            var store = new ExecutionJobStore(root, replace: (temp, target) =>
            {
                File.Replace(temp, target, null);
                if (throwAfterCommit) { faultingReplacements++; throw new NativeIoError(1175); }
            });
            var completed = Complete(store);
            throwAfterCommit = true;
            var hash = ExecutionJobStore.Hash("next");
            Assert.IsNull(store.Admit(hash, "commit-then-error", "execute_code", 300, context,
                out var admitted, out bool existing));
            Assert.IsFalse(existing); Assert.IsNull(store.Error);
            Assert.IsNull(store.Admit(hash, "commit-then-error", "execute_code", 300, context,
                out var duplicate, out existing));
            Assert.IsTrue(existing); Assert.AreEqual(admitted.job_id, duplicate.job_id);
            Assert.AreEqual(1, faultingReplacements, "Verified persistence must not issue a second replacement.");
            var restarted = new ExecutionJobStore(root);
            Assert.AreEqual("completed", restarted.Find(completed.job_id).status);
            Assert.AreEqual("interrupted", restarted.Find(admitted.job_id).status);
            Assert.IsFalse(restarted.Find(admitted.job_id).executed.Value);
            Assert.IsNull(restarted.ActiveId);
        }

        [Test]
        public void Transient1175DuringFinalSaveKeepsTheExecutedResultAndKey()
        {
            var hash = ExecutionJobStore.Hash("normal command");
            int saveAttempts = 0;
            var store = new ExecutionJobStore(root, replace: (temporary, target) =>
            {
                if (Path.GetFileName(target) == "journal.json" &&
                    File.ReadAllText(temporary).Contains("\"status\":\"completed\"") && ++saveAttempts <= 2)
                {
                    StringAssert.Contains("\"phase\":\"persisting\"", File.ReadAllText(target));
                    throw new NativeIoError(1175);
                }
                File.Replace(temporary, target, null);
            });
            Assert.IsNull(store.Admit(hash, "result-once", "execute_code", 300, context, out var job, out _));
            var trace = new ScriptExecutionTrace { Id = job.job_id, Executed = true };
            string payload = ToolResultSerializer.Serialize(ExecutionResultEnvelope.Wrap(Response.Success("returned"), trace));
            store.Complete(job.job_id, payload, trace);
            Assert.AreEqual(3, saveAttempts);
            Assert.IsNull(store.Error);
            Assert.AreEqual(payload, File.ReadAllText(Path.Combine(root, job.job_id + ".result.json")));

            var resumed = new ExecutionJobStore(root);
            Assert.IsNull(resumed.Admit(hash, "result-once", "execute_code", 300, context, out var receipt, out bool existing));
            Assert.IsTrue(existing);
            Assert.AreEqual(job.job_id, receipt.job_id);
            Assert.AreEqual("completed", receipt.status);
            Assert.IsTrue(receipt.executed.Value);
            Assert.AreEqual(ExecutionJobStore.Hash(payload), receipt.result_sha256);
            Assert.IsNull(resumed.ActiveId);
        }

        [TestCase("destination_changed")]
        [TestCase("destination_missing")]
        [TestCase("temporary_changed")]
        [TestCase("temporary_missing")]
        [TestCase("intended_bytes_but_temporary_still_present")]
        public void RetryRequiresTheExactOriginalAndStagedBytes(string changed)
        {
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "journal.json");
            File.WriteAllText(path, "original");
            int attempts = 0;
            string staged = null;
            string expected = "original";
            var failure = Assert.Throws<ExecutionStorageException>(() => ExecutionAtomicFile.Write(path, "intended", "journal",
                ExecutionJobStore.Hash("original"), (temporary, target) =>
                {
                    attempts++;
                    staged = temporary;
                    switch (changed)
                    {
                        case "destination_changed": File.WriteAllText(target, expected = "external"); break;
                        case "destination_missing": File.Delete(target); expected = null; break;
                        case "temporary_changed": File.WriteAllText(temporary, "staged externally"); break;
                        case "temporary_missing": File.Delete(temporary); break;
                        default: File.Copy(temporary, target, true); expected = "intended"; break;
                    }
                    throw new NativeIoError(1175);
                }));
            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, failure.Attempts);
            Assert.IsInstanceOf<InvalidDataException>(failure.InnerException);
            Assert.AreEqual(expected, File.Exists(path) ? File.ReadAllText(path) : null);
            if (changed == "temporary_changed") Assert.AreEqual("staged externally", File.ReadAllText(staged));
            if (changed == "destination_missing") Assert.AreEqual("intended", File.ReadAllText(staged));
        }

        [TestCase(1176, true)]
        [TestCase(1177, false)]
        public void PartialReplacementErrorsAreNotRetriedAndRetainStagedEvidence(int nativeCode, bool oldNameRemoved)
        {
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "journal.json");
            File.WriteAllText(path, "original");
            var failure = Assert.Throws<ExecutionStorageException>(() => ExecutionAtomicFile.Write(path, "intended", "journal",
                ExecutionJobStore.Hash("original"), (temporary, target) =>
                {
                    if (oldNameRemoved) File.Delete(target); // Simulates the documented native state in this owned directory.
                    throw new NativeIoError(nativeCode);
                }));
            Assert.AreEqual(1, failure.Attempts);
            Assert.AreEqual(nativeCode, failure.HResult & 0xffff);
            Assert.AreEqual(!oldNameRemoved, File.Exists(path));
            Assert.AreEqual("intended", File.ReadAllText(Directory.GetFiles(root, "*.tmp").Single()));
        }

        [Test]
        public void A1175LowWordFromAnotherFacilityIsNotRetryable()
        {
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "journal.json");
            File.WriteAllText(path, "original");
            var failure = Assert.Throws<ExecutionStorageException>(() => ExecutionAtomicFile.Write(path, "intended", "journal",
                ExecutionJobStore.Hash("original"), (_, __) => throw new NativeIoError(1175, unchecked((int)0x80040000))));
            Assert.AreEqual(1, failure.Attempts);
            Assert.AreEqual(unchecked((int)0x80040497), failure.HResult);
            Assert.AreEqual("original", File.ReadAllText(path));
            Assert.IsEmpty(Directory.GetFiles(root, "*.tmp"));
        }
        [Test] public void AnUnreadableJournalCannotBeReplacedWithEmptyHistoryThroughRecovery()
        {
            Directory.CreateDirectory(root); string path = Path.Combine(root, "journal.json"); File.WriteAllText(path, "{bad");
            var store = new ExecutionJobStore(root); Assert.IsNotNull(store.Error);
            const string replacement = "{\"schema_version\":1,\"jobs\":[],\"keys\":[]}"; File.WriteAllText(path, replacement);
            Assert.IsFalse((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            Assert.AreEqual(replacement, File.ReadAllText(path)); Assert.IsNotNull(store.Error);
        }
    }
}
