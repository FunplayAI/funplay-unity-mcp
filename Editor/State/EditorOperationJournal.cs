// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Funplay.Editor.State
{
    // Use the same guarded file I/O as execution receipts without changing the
    // prepare_editor journal format or re-running any Editor operation.
    internal sealed class EditorOperationJournal
    {
        private readonly string path;
        private readonly Action<string, string> replaceFile;
        private string persistedHash;
        private bool loaded;

        internal EditorOperationJournal(string path, Action<string, string> replace = null)
        {
            this.path = Path.GetFullPath(path);
            replaceFile = replace;
        }

        internal List<EditorOperation> Load()
        {
            loaded = false;
            byte[] bytes;
            try { bytes = ExecutionAtomicFile.ReadIfPresent(path); }
            catch (DirectoryNotFoundException) { bytes = null; } // First load in a fresh project.
            var operations = new List<EditorOperation>();
            if (bytes != null)
            {
                using (var input = new MemoryStream(bytes))
                using (var reader = new StreamReader(input, detectEncodingFromByteOrderMarks: true))
                    operations = JsonConvert.DeserializeObject<List<EditorOperation>>(reader.ReadToEnd());
                if (!EditorOperationCoordinator.ValidJournal(operations))
                    throw ExecutionAtomicFile.InvalidData("OPERATION_JOURNAL_INVALID", "Invalid operation journal; no actions will be replayed.");
            }
            persistedHash = bytes == null ? null : ExecutionJobStore.HashBytes(bytes);
            loaded = true;
            return operations;
        }

        internal void Save(List<EditorOperation> operations)
        {
            if (!loaded) throw new InvalidDataException("Operation journal was not loaded successfully.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var text = JsonConvert.SerializeObject(operations, Formatting.Indented);
            ExecutionAtomicFile.Write(path, text, "editor_operation_journal", persistedHash, replaceFile);
            var writtenHash = ExecutionJobStore.Hash(text);
            try { ExecutionAtomicFile.Check(path, writtenHash); }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
            { throw new ExecutionStorageException("verify_written", "editor_operation_journal", 0, ex); }
            persistedHash = writtenHash;
        }
    }
}
