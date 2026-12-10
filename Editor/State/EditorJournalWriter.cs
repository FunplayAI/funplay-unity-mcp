// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Diagnostics;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Funplay.Editor.State
{
    internal sealed class EditorJournalWriter
    {
        public int process_id;
        public long? process_start_ms;
        public string editor_session, editor_epoch;
        public bool is_asset_import_worker;

        // Both callers exclude import workers before acquiring the writer identity.
        internal static EditorJournalWriter Capture(string session, string epoch)
        {
            var writer = new EditorJournalWriter { editor_session = session, editor_epoch = epoch };
            using (var process = Process.GetCurrentProcess())
            {
                writer.process_id = process.Id;
                try
                {
                    var start = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds();
                    if (start > 0) writer.process_start_ms = start;
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException ||
                    ex is NotSupportedException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
                { /* Keep the PID and Editor identifiers even if the OS start time is unavailable. */ }
            }
            return writer;
        }

        // Writer metadata read from disk is advisory, not authority to recover or overwrite.
        // Never echo arbitrary strings from an old, malformed, or externally edited journal.
        internal static EditorJournalWriter ReadOptional(JToken token)
        {
            if (!(token is JObject value) || !PositiveInteger(value["process_id"], out long pid) || pid > int.MaxValue)
                return null;
            return new EditorJournalWriter
            {
                process_id = (int)pid,
                process_start_ms = PositiveInteger(value["process_start_ms"], out long start) ? start : (long?)null,
                editor_session = ReadId(value["editor_session"]),
                editor_epoch = ReadId(value["editor_epoch"]),
                is_asset_import_worker = value["is_asset_import_worker"]?.Type == JTokenType.Boolean &&
                    value.Value<bool>("is_asset_import_worker")
            };
        }

        private static bool PositiveInteger(JToken token, out long number)
        {
            number = 0;
            return token?.Type == JTokenType.Integer &&
                long.TryParse(token.ToString(Formatting.None), NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
                number > 0;
        }

        private static string ReadId(JToken token) => token?.Type == JTokenType.String &&
            Guid.TryParseExact((string)token, "N", out Guid id) ? id.ToString("N") : null;
    }
}
