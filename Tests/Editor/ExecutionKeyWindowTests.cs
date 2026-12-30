// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.State;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Funplay.Editor.Tests
{
    public sealed class ExecutionKeyWindowTests
    {
        private const int Limit = ExecutionJobStore.DefaultKeyLimit;
        private static readonly string Signature = ExecutionJobStore.Hash("one operation");
        private readonly ProjectExecutionContext context = new ProjectExecutionContext {
            project_id = new string('a', 64), instance_id = "window-session", project_path = "/owned/fixture", editor_epoch = "epoch"
        };
        private string root;
        private string Journal => Path.Combine(root, "journal.json");
        private ExecutionJobStore store;

        [SetUp] public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "FunplayWindow_" + Guid.NewGuid().ToString("N"));
            Restart();
        }
        [TearDown] public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }

        private void Restart()
        {
            store = new ExecutionJobStore(root);
            Assert.IsNull(store.Error, store.JournalDiagnostic?.ToString());
        }

        private ExecutionJobRecord Start(string key)
        {
            var error = store.Admit(Signature, key, "execute_code", 300, context, out var job, out _);
            Assert.IsNull(error, error?.ToString());
            return job;
        }

        private JObject Refused(string key, string code = "EXECUTION_RECEIPT_EXPIRED")
        {
            var error = store.Admit(Signature, key, "execute_code", 300, context, out var job, out _);
            Assert.IsNull(job);
            Assert.IsNotNull(error);
            var response = ExecutionJson.Object(error);
            Assert.AreEqual(code, (string)response["code"]);
            return response;
        }

        // Populate the near-boundary fixture without doing 4,096 file flushes.
        // Actual admissions, lifecycle changes, reload and recovery use the store.
        private ExecutionJournal Seed(int count = Limit, Func<int, bool> scoped = null)
        {
            var value = new ExecutionJournal();
            for (int i = 0; i < count; i++)
            {
                bool managed = scoped == null || scoped(i);
                string key = (managed ? ExecutionKeyWindow.Prefix(value) : "") + "op-" + i;
                ExecutionKeyWindow.Append(value, new ExecutionKeyRecord {
                    key_hash = ExecutionJobStore.Hash(key), request_hash = Signature,
                    job_id = Guid.NewGuid().ToString("N"), generation = managed ? value.key_window?.generation ?? 1 : 0,
                    instance_id = context.instance_id, source_tool = "execute_code"
                });
            }
            Save(value);
            return value;
        }

        private void Save(ExecutionJournal value)
        {
            value.key_window?.Stage(root, value, true);
            File.WriteAllText(Journal, ExecutionJson.Serialize(value));
            Restart();
        }

        [Test] public void FirstRolloverRejectsLateKeysButRetainedKeysStillResolveWithOldPrefix()
        {
            Seed();
            var prefix = store.RequestKeyPrefix;
            Assert.AreEqual("fp1:1:", prefix);
            var crossing = Start(prefix + "crossing");
            Assert.AreEqual("fp1:2:", store.RequestKeyPrefix);
            Assert.AreEqual("fp1:2:", (string)store.Read(crossing.job_id, null)["data"]["request_key_prefix"]);
            Assert.AreEqual(0, (int)store.KeyCapacity["archived"]);
            Assert.AreEqual(1, (int)store.KeyCapacity["rolled"]);
            Assert.AreEqual(crossing.job_id, Start(prefix + "crossing").job_id);
            Assert.IsNull(store.Cancel(crossing.job_id));
            Restart();
            var bytes = File.ReadAllBytes(Journal);
            Assert.AreEqual(crossing.job_id, Start(prefix + "crossing").job_id);
            Assert.AreEqual(crossing.job_id, store.Find(null, prefix + "crossing").job_id);
            Assert.IsFalse((bool)Refused(prefix + "op-0")["data"]["retry_safe"]);
            Refused(prefix + "not-seen");
            Assert.AreEqual("EXECUTION_RECEIPT_EXPIRED", (string)store.Read(null, prefix + "op-0")["code"]);
            Assert.AreEqual("EXECUTION_NOT_FOUND", (string)store.Read(null, store.RequestKeyPrefix + "new")["code"]);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(Journal));
            Assert.AreNotEqual(crossing.job_id, Start(store.RequestKeyPrefix + "op-0").job_id);
        }

        [Test] public void MultipleGenerationsStayBoundedAndLateRetriesRemainExpiredAcrossReload()
        {
            var value = Seed(Limit * 3);
            Assert.AreEqual(Limit, (int)store.KeyCapacity["used"]);
            Assert.AreEqual(2 * Limit, (int)store.KeyCapacity["rolled"]);
            Assert.AreEqual(0, (int)store.KeyCapacity["archived"]);
            Assert.AreEqual(Limit / ExecutionKeyWindow.PageSize, value.key_window.blocks.Count);
            var before = store.RequestKeyPrefix;
            Refused("fp1:1:op-0");
            Refused("fp1:2:op-5000");
            var now = Start(before + "last");
            Assert.IsNull(store.Cancel(now.job_id));
            Restart();
            Refused("fp1:1:op-0");
            Assert.AreEqual(now.job_id, Start(before + "last").job_id);
        }

        [Test] public void ClosingBlockPrunesOnlyManagedKeysAndReclaimsOnlyOwnedFiles()
        {
            var seeded = Seed(Limit + ExecutionKeyWindow.PageSize - 1, i => i != 4);
            string oldPath = ExecutionKeyWindow.BlockPath(root, seeded.key_window.blocks.First().sha256);
            Assert.IsTrue(File.Exists(oldPath));
            var unowned = Path.Combine(root, "keys." + new string('f', 64) + ".json");
            File.WriteAllText(unowned, "user-owned data");
            var job = Start(store.RequestKeyPrefix + "new");
            Assert.IsFalse(File.Exists(oldPath));
            Assert.AreEqual("user-owned data", File.ReadAllText(unowned));
            Assert.AreEqual(1, (int)store.KeyCapacity["archived"]);
            Assert.IsNull(store.Cancel(job.job_id));
            Restart();
            Refused("fp1:1:op-0");
            Refused("op-4");
            Assert.AreEqual("execute_code", store.Owner(null, "op-4"));
            Assert.AreEqual(1, (int)store.KeyCapacity["archived"]);
            var id = ((string)Refused("op-4")["data"]["task_id"]).Substring(10);
            Assert.IsTrue((bool)ExecutionJson.Object(store.Forget(id, true))["success"]);
            Restart();
            Assert.AreEqual(0, (int)store.KeyCapacity["archived"]);
            Assert.IsNotNull(Start("op-4"));
        }

        [Test] public void MigratingLegacyUnknownOutcomePreservesItsEvidenceWithoutReplayingIt()
        {
            var value = new ExecutionJournal();
            var key = new ExecutionKeyRecord {
                job_id = Guid.NewGuid().ToString("N"), key_hash = ExecutionJobStore.Hash("prior"),
                instance_id = context.instance_id, source_tool = "execute_code", request_hash = Signature
            };
            value.keys.Add(key);
            value.jobs.Add(new ExecutionJobRecord {
                job_id = key.job_id, request_hash = key.request_hash, key_hash = key.key_hash,
                source_tool = key.source_tool, timeout_seconds = 300, context = context,
                status = "outcome_unknown", phase = "recovered_without_replay", executed = null
            });
            Save(value);
            Assert.AreEqual(1, (int)JObject.Parse(File.ReadAllText(Journal))["schema_version"]);
            var job = Start(store.RequestKeyPrefix + "migrate");
            Assert.IsNull(store.Cancel(job.job_id));
            var migrated = JObject.Parse(File.ReadAllText(Journal));
            Assert.AreEqual(2, (int)migrated["schema_version"]);
            Assert.IsTrue((bool)migrated["keys"][0]["outcome_unknown"]);
            Restart();
            var original = Start("prior");
            Assert.AreEqual(key.job_id, original.job_id);
            Assert.AreEqual("outcome_unknown", original.status);
            Assert.IsNull(store.ActiveId);
        }

        [Test] public void InterruptedBodyRemainsProtectedWhenItsReceiptAndWholeBlockExpire()
        {
            var value = Seed();
            var key = value.key_window.blocks[0].Entries[0];
            value.jobs.Add(new ExecutionJobRecord {
                job_id = key.job_id, request_hash = key.request_hash, key_hash = key.key_hash,
                source_tool = key.source_tool, timeout_seconds = 300, context = context,
                status = "running", phase = "executing", executed = null
            });
            Save(value); // Opening the store must classify the interrupted body.
            var unknown = store.Find(key.job_id);
            Assert.AreEqual("outcome_unknown", unknown.status);
            Assert.IsNull(unknown.executed);
            Assert.AreEqual(key.job_id, Start("fp1:1:op-0").job_id);
            for (int i = 0; i < ExecutionKeyWindow.PageSize; i++)
            {
                var next = Start(store.RequestKeyPrefix + "next-" + i);
                Assert.IsNull(store.Cancel(next.job_id));
            }
            Restart();
            Assert.IsNull(store.Find(key.job_id));
            var expired = Refused("fp1:1:op-0");
            Assert.AreEqual("execution:" + key.job_id, (string)expired["data"]["task_id"]);
            Assert.IsTrue((bool)expired["data"]["outcome_unknown"]);
            Assert.IsTrue((bool)store.Read(key.job_id, null)["data"]["outcome_unknown"]);
            Assert.AreEqual(1, (int)store.KeyCapacity["archived"]);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DamagedBlockNeverBecomesAnEmptyIndexAndRecoveryRequiresOriginalBytes(bool missing)
        {
            var value = Seed(Limit + ExecutionKeyWindow.PageSize, i => false);
            var path = ExecutionKeyWindow.BlockPath(root, value.key_window.blocks.First().sha256);
            var bytes = File.ReadAllBytes(path);
            var before = File.ReadAllBytes(Journal);
            if (missing) File.Delete(path);
            else File.AppendAllText(path, " ");
            Refused("while-open", "EXECUTION_JOURNAL_UNAVAILABLE");
            Assert.IsNull(store.ActiveId);
            Assert.IsFalse((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Journal));
            store = new ExecutionJobStore(root);
            Assert.AreEqual(missing ? "KEY_BLOCK_MISSING" : "KEY_BLOCK_CHANGED", (string)store.JournalDiagnostic["integrity_reason"]);
            Refused("op-0", "EXECUTION_JOURNAL_UNAVAILABLE");
            Refused("fresh", "EXECUTION_JOURNAL_UNAVAILABLE");
            Assert.IsFalse((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Journal));
            File.WriteAllBytes(path, bytes);
            Assert.IsTrue((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            Refused("op-0");
            Assert.IsNotNull(Start("fresh"));
        }

        [TestCase("block")]
        [TestCase("offset")]
        [TestCase("generation")]
        [TestCase("tail")]
        public void JournalWithMissingOrChangedIndexEvidenceCannotAdmit(string change)
        {
            Seed(Limit + 1, _ => false);
            var data = JObject.Parse(File.ReadAllText(Journal));
            var index = data["key_window"];
            switch (change)
            {
                case "block": index["blocks"][0].Remove(); break;
                case "offset": index["blocks"][0]["retired"] = 2; break;
                case "generation": index["generation"] = 2; break;
                case "tail": data["keys"][0].Remove(); break;
            }
            var changed = data.ToString();
            File.WriteAllText(Journal, changed);
            store = new ExecutionJobStore(root);
            Refused("op-0", "EXECUTION_JOURNAL_UNAVAILABLE");
            Assert.AreEqual("KEY_WINDOW_INVALID", (string)store.JournalDiagnostic["integrity_reason"]);
            Assert.AreEqual(changed, File.ReadAllText(Journal));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RecoveryAcrossARolloverDoesNotResurrectOrDoubleCountOldBindings(bool diskNewer)
        {
            Seed();
            var before = File.ReadAllBytes(Journal);
            var older = new ExecutionJobStore(root);
            var job = Start("fp1:1:cross");
            Assert.IsNull(store.Cancel(job.job_id));
            var current = store.RequestKeyPrefix;
            Assert.AreNotEqual("fp1:1:", current);
            if (diskNewer) store = older;
            else File.WriteAllBytes(Journal, before);
            Refused(null, "EXECUTION_JOURNAL_UNAVAILABLE");
            var result = ExecutionJson.Object(store.RecoverJournal());
            Assert.IsTrue((bool)result["success"], result.ToString());
            Assert.AreEqual(0, (int)result["data"]["commands_replayed"]);
            Restart();
            Assert.AreEqual(current, store.RequestKeyPrefix);
            Assert.IsNull(store.Owner(null, "fp1:1:op-0"));
            Assert.AreEqual("execute_code", store.Owner(null, "fp1:1:op-1"));
            Assert.AreEqual(1, (int)store.KeyCapacity["rolled"]);
            Assert.AreEqual(job.job_id, Start("fp1:1:cross").job_id);
            Refused("fp1:1:op-0");
            Refused("fp1:1:never-reopen");
            Assert.IsFalse(Start(current + "undelivered").executed);
        }

        [Test] public void ExplicitlyRemovingTheLastLiveBindingCannotResurrectItsOldGeneration()
        {
            var value = Seed(Limit + ExecutionKeyWindow.PageSize - 1);
            var last = value.key_window.blocks[0].Entries.Last();
            var result = ExecutionJson.Object(store.Forget(last.job_id, true));
            Assert.IsTrue((bool)result["success"]);
            Assert.IsFalse((bool)result["data"]["idempotency_protection_removed"]);
            Restart();
            Assert.AreEqual(0, (int)store.KeyCapacity["archived"]);
            Assert.AreEqual(Limit - 1, (int)store.KeyCapacity["used"]);
            Refused("fp1:1:op-255");
            Assert.IsNotNull(Start(store.RequestKeyPrefix + "next"));
        }

        [Test] public void FailedRolloverNeverPublishesTheAdmissionOrDeletesCommittedBlocks()
        {
            var value = Seed(Limit + ExecutionKeyWindow.PageSize - 1);
            string oldPath = ExecutionKeyWindow.BlockPath(root, value.key_window.blocks.First().sha256);
            var original = File.ReadAllBytes(Journal);
            bool fail = true;
            store = new ExecutionJobStore(root, replace: (temp, path) =>
            {
                if (fail) throw new IOException("Simulated disk full");
                File.Replace(temp, path, null);
            });
            string key = store.RequestKeyPrefix + "next";
            Refused(key, "EXECUTION_JOURNAL_UNAVAILABLE");
            Assert.IsNull(store.ActiveId);
            Assert.IsTrue(File.Exists(oldPath));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(Journal));
            Assert.IsNull(new ExecutionJobStore(root).Error);
            fail = false;
            Assert.IsTrue((bool)ExecutionJson.Object(store.RecoverJournal())["success"]);
            Assert.IsFalse(Start(key).executed);
            Assert.IsFalse(File.Exists(oldPath));
            Restart();
            Refused("fp1:1:op-0");
        }
    }
}
