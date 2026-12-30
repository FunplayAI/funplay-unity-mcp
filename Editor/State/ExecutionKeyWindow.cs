// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Funplay.Editor.State
{
    // The journal is the sole commit point. Sealed blocks are immutable and only
    // become visible when the journal referencing their digests is replaced.
    // The small, mutable tail stays in ExecutionJournal.keys.
    [Serializable] internal sealed class ExecutionKeyWindow
    {
        internal const int PageSize = 256;
        internal const string Namespace = "fp1:";

        [JsonProperty(Required = Required.Always)] public long generation = 1;
        [JsonProperty(Required = Required.Always)] public long rolled;
        [JsonProperty(Required = Required.Always)] public List<Block> blocks = new List<Block>();
        [JsonProperty(Required = Required.Always)] public string index_sha256;
        // A new request must not scan the accumulated plain-key archive.
        private Dictionary<string, ExecutionKeyRecord> sealedKeys;

        [Serializable] internal sealed class Block
        {
            [JsonProperty(Required = Required.Always)] public string sha256;
            [JsonProperty(Required = Required.Always)] public int count;
            [JsonProperty(Required = Required.Always)] public int retired;
            [JsonIgnore] internal List<ExecutionKeyRecord> Entries;
            private long verifiedLength;
            private DateTime verifiedWriteUtc;

            internal bool Closed => retired == count;

            internal void CompactIfClosed()
            {
                if (!Closed || Entries.All(Pinned)) return;
                Change(Entries.Where(Pinned).ToList());
                retired = count;
            }

            internal void Verify(string root, bool force)
            {
                var path = BlockPath(root, sha256);
                var file = new FileInfo(path);
                if (!file.Exists)
                    throw ExecutionAtomicFile.InvalidData("KEY_BLOCK_MISSING", "A protected execution key block is missing.");
                // During the session decisions use the already validated in-memory
                // bindings. Check for changed files before admitting new work, but
                // never trust timestamps in place of content checks on reload/recovery.
                if (!force && verifiedLength == file.Length && verifiedWriteUtc == file.LastWriteTimeUtc) return;
                var bytes = ExecutionAtomicFile.Read(path);
                if (ExecutionJobStore.HashBytes(bytes) != sha256)
                    throw ExecutionAtomicFile.InvalidData("KEY_BLOCK_CHANGED", "Execution key block contents changed.");
                verifiedLength = bytes.Length;
                verifiedWriteUtc = file.LastWriteTimeUtc;
                if (Entries != null) return;
                var token = ExecutionJson.Parse(new UTF8Encoding(false, true).GetString(bytes));
                if (!(token["keys"] is JArray records) || records.Count != count) throw InvalidWindow();
                Entries = records.ToObject<List<ExecutionKeyRecord>>(ExecutionJson.Serializer());
            }
            internal void Change(List<ExecutionKeyRecord> entries)
            {
                sha256 = null;
                count = entries.Count;
                Entries = entries;
            }
        }

        internal static string Prefix(ExecutionJournal value) =>
            Namespace + (value.key_window?.generation ?? 1).ToString(CultureInfo.InvariantCulture) + ":";

        internal static bool Scoped(string key) => key != null && key.StartsWith(Namespace, StringComparison.Ordinal);

        internal static bool Current(ExecutionJournal value, string key)
        {
            string prefix = Prefix(value);
            return key.StartsWith(prefix, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(key.Substring(prefix.Length));
        }

        // Retire a generation before dropping its first binding. Known keys are
        // always checked first, so retries still work for all other live entries.
        // An unversioned hash has no such proof of age. Keep its exact binding,
        // and always retain evidence for executions with an uncertain outcome.
        internal static bool Pinned(ExecutionKeyRecord key) => key.generation == 0 || key.outcome_unknown;

        internal static int Used(ExecutionJournal value) =>
            value.keys.Count + (value.key_window?.blocks.Sum(b => b.count - b.retired) ?? 0);

        internal int ArchivedCount => blocks.Sum(b => b.Closed ? b.count : b.Entries.Take(b.retired).Count(Pinned));

        internal static ExecutionKeyRecord Find(ExecutionJournal value, string hash)
        {
            var tail = value.keys.FirstOrDefault(k => k.key_hash == hash);
            var window = value.key_window;
            if (tail != null || window == null) return tail;
            if (window.sealedKeys == null)
                window.sealedKeys = window.blocks.SelectMany(b => b.Entries
                    .Where((k, i) => i >= b.retired || Pinned(k))).ToDictionary(k => k.key_hash);
            return window.sealedKeys.TryGetValue(hash, out var found) ? found : null;
        }

        internal static IEnumerable<ExecutionKeyRecord> Retired(ExecutionJournal value)
        {
            if (value.key_window == null) yield break;
            foreach (var block in value.key_window.blocks)
            {
                if (block.retired == 0) break;
                for (int i = 0; i < block.retired; i++)
                    if (Pinned(block.Entries[i])) yield return block.Entries[i];
            }
        }

        internal static IEnumerable<ExecutionKeyRecord> Active(ExecutionJournal value)
        {
            if (value.key_window != null)
                foreach (var block in value.key_window.blocks)
                    for (int i = block.retired; i < block.count; i++)
                        yield return block.Entries[i];
            foreach (var key in value.keys) yield return key;
        }

        internal static IEnumerable<ExecutionKeyRecord> Protected(ExecutionJournal value) =>
            Active(value).Concat(Retired(value));

        internal static void Append(ExecutionJournal value, ExecutionKeyRecord key)
        {
            value.keys.Add(key);
            if (value.key_window == null && key.generation == 0 && value.keys.Count < PageSize) return;
            value.key_window = value.key_window ?? new ExecutionKeyWindow();
            value.schema_version = 2;
            value.key_window.Roll(value);
        }

        private void Roll(ExecutionJournal value)
        {
            Seal(value.keys, false);
            int excess = Used(value) - value.KeyLimit;
            if (excess <= 0) return;
            foreach (var block in blocks)
            {
                if (block.Closed) continue;
                while (excess > 0 && !block.Closed)
                {
                    var expired = block.Entries[block.retired++];
                    if (expired.generation == generation) generation = checked(generation + 1);
                    if (!Pinned(expired)) sealedKeys?.Remove(expired.key_hash);
                    rolled = checked(rolled + 1);
                    excess--;
                }
                block.CompactIfClosed();
                if (excess == 0) break;
            }
            blocks.RemoveAll(b => b.count == 0);
            if (excess > 0) throw new InvalidDataException("Cannot roll execution keys.");
        }

        private void Seal(List<ExecutionKeyRecord> tail, bool retired)
        {
            int offset = 0;
            while (offset + PageSize <= tail.Count || (retired && offset < tail.Count))
            {
                var page = new Block();
                page.Change(tail.GetRange(offset, Math.Min(PageSize, tail.Count - offset)));
                if (retired) page.retired = page.count;
                blocks.Add(page);
                if (sealedKeys != null)
                    foreach (var entry in page.Entries) sealedKeys.Add(entry.key_hash, entry);
                offset += page.count;
            }
            if (offset != 0) tail.RemoveRange(0, offset);
        }

        internal static void PinUnknown(ExecutionJournal value, string id)
        {
            var entry = value.keys.FirstOrDefault(x => x.job_id == id);
            if (entry != null) { entry.outcome_unknown = true; return; }
            if (value.key_window == null) return;
            foreach (var block in value.key_window.blocks)
            {
                entry = block.Entries.FirstOrDefault(x => x.job_id == id);
                if (entry == null) continue;
                if (!entry.outcome_unknown)
                {
                    entry.outcome_unknown = true;
                    block.sha256 = null;
                }
                return;
            }
        }

        internal static void Merge(ExecutionJournal value, ExecutionJournal local, ExecutionJournal disk,
            HashSet<string> retired)
        {
            if (disk.key_window == null && local.key_window == null && value.keys.Count < PageSize) return;
            value.schema_version = 2;
            var window = value.key_window = new ExecutionKeyWindow {
                generation = Math.Max(local.key_window?.generation ?? 1, disk.key_window?.generation ?? 1),
                rolled = Math.Max(local.key_window?.rolled ?? 0, disk.key_window?.rolled ?? 0)
            };
            foreach (var job in value.jobs.Where(j => j.status == "outcome_unknown"))
                PinUnknown(value, job.job_id);
            // A stale snapshot can still name the prefix that the other writer
            // already rolled out. Re-appending it would evict newer bindings
            // and charge those rotations twice. Never discard pinned evidence,
            // a retained receipt, or a key from an open generation.
            long shift = (disk.key_window?.rolled ?? 0) - (local.key_window?.rolled ?? 0);
            if (shift != 0)
            {
                var older = shift > 0 ? local : disk;
                var newer = shift > 0 ? disk : local;
                var stale = new HashSet<string>(Active(older)
                    .Take((int)Math.Min(older.KeyLimit, Math.Abs(shift))).Select(k => k.key_hash));
                stale.ExceptWith(Protected(newer).Select(k => k.key_hash));
                stale.ExceptWith(value.jobs.Select(j => j.key_hash));
                value.keys.RemoveAll(k => !Pinned(k) && k.generation < newer.key_window.generation &&
                    stale.Contains(k.key_hash));
            }
            var archive = value.keys.Where(k => retired.Contains(k.key_hash)).ToList();
            window.rolled = Math.Max(window.rolled, archive.Count);
            window.Seal(archive, true);
            value.keys.RemoveAll(k => retired.Contains(k.key_hash));
            window.Roll(value);
        }

        // Forget is the only operator action allowed to remove an exact binding.
        // Work on a copy so an unsuccessful durable write leaves the live view intact.
        internal static ExecutionJournal Without(ExecutionJournal source, string id)
        {
            var next = new ExecutionJournal {
                schema_version = source.schema_version, jobs = source.jobs, key_limit = source.key_limit,
                keys = source.keys.Where(x => x.job_id != id).ToList()
            };
            if (source.key_window != null)
            {
                var window = next.key_window = new ExecutionKeyWindow {
                    generation = source.key_window.generation, rolled = source.key_window.rolled
                };
                foreach (var page in source.key_window.blocks)
                {
                    int index = page.Entries.FindIndex(x => x.job_id == id);
                    if (index < 0) { window.blocks.Add(page); continue; }
                    if (page.count == 1) continue;
                    var replacement = new Block { retired = page.retired - (index < page.retired ? 1 : 0) };
                    replacement.Change(page.Entries.Where(x => x.job_id != id).ToList());
                    replacement.CompactIfClosed();
                    if (replacement.count > 0) window.blocks.Add(replacement);
                }
            }
            return next;
        }

        internal static string BlockPath(string root, string digest) => Path.Combine(root, "keys." + digest + ".json");

        // Cover the order and offsets as well as the page bytes. Otherwise a
        // well-formed but truncated manifest could admit old bare keys again.
        private string IndexDigest(ExecutionJournal journal) =>
            ExecutionJobStore.Hash(ExecutionJson.Serialize(new object[] {
                generation, rolled, journal.KeyLimit,
                blocks.Select(b => new object[] { b.sha256, b.count, b.retired }),
                journal.keys.Select(k => new object[] { k.key_hash, k.request_hash, k.job_id, k.source_tool,
                    k.instance_id, k.generation, k.outcome_unknown })
            }));

        internal void Load(string root, ExecutionJournal journal)
        {
            if (generation < 1 || rolled < 0 || generation - 1 > rolled || blocks == null ||
                blocks.Any(b => b == null) || index_sha256 != IndexDigest(journal))
                throw InvalidWindow();
            bool hot = false;
            foreach (var block in blocks)
            {
                if (!ExecutionJobStore.Digest(block.sha256) || block.count < 1 ||
                    block.count > PageSize || block.retired < 0 || block.retired > block.count ||
                    hot && block.retired != 0)
                    throw InvalidWindow();
                hot |= !block.Closed;
                block.Verify(root, true);
                if (block.Entries.Take(block.retired).Any(k => k == null || k.generation >= generation))
                    throw InvalidWindow();
            }
        }

        internal static InvalidDataException InvalidWindow() =>
            ExecutionAtomicFile.InvalidData("KEY_WINDOW_INVALID", "Invalid execution key window; nothing was replayed.");

        internal void CheckBeforeAdmission(string root)
        {
            foreach (var block in blocks) block.Verify(root, false);
        }

        internal void Stage(string root, ExecutionJournal journal, bool verifyAll)
        {
            foreach (var block in blocks)
            {
                if (block.sha256 != null)
                {
                    if (verifyAll) block.Verify(root, true);
                    continue;
                }
                var text = ExecutionJson.Serialize(new { keys = block.Entries });
                string digest = ExecutionJobStore.Hash(text);
                string path = BlockPath(root, digest);
                if (!File.Exists(path)) ExecutionAtomicFile.Write(path, text, "execution_keys", null);
                block.sha256 = digest;
                block.Verify(root, true);
            }
            index_sha256 = IndexDigest(journal);
        }
    }
}
