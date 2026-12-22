// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Funplay.Editor.Tools;
using Funplay.Editor.Tools.Helpers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Funplay.Editor.MCP.Server
{
    // Transport adapters only: never registered as tools or added to a project's allowlist.
    internal static class MCPLiteTools
    {
        internal const string SearchName = "search_tools", CallName = "call_tool", StateName = "get_editor_state";
        private const string Context = MCPProjectContext.ExpectedArgument;
        internal const string Guidance = "In Lite, use search_tools(query) for enabled Unity targets and their schemas. " +
            "Only listed tools can be called directly. For other enabled targets use call_tool(name, arguments) " +
            "or argumentsJson instead of arguments. Keep expected_context on call_tool, not inside arguments. " +
            "Review the actual target and inputs before approval; never blanket-approve call_tool.";
        internal static bool IsWrapper(string name) =>
            string.Equals(name, SearchName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, CallName, StringComparison.OrdinalIgnoreCase);

        internal static List<Map> PublicTools(MCPToolExporter exporter)
        {
            var tools = new List<Map>();
            var state = exporter.FindLiteTarget(StateName);
            if (state != null) tools.Add(state);
            tools.Add(Wrapper(SearchName, "Find enabled Unity tools and their inputs by exact name or keywords (e.g. scene, 预制体).",
                "query", new Map {
                    ["query"] = new Map { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 128 },
                    ["limit"] = new Map { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 5, ["default"] = 3 }
                }, true));
            tools.Add(Wrapper(CallName, "Run one enabled Unity tool. Check its name and arguments before approval: may edit the project or run code.",
                "name", new Map {
                    ["name"] = new Map { ["type"] = "string", ["description"] = "Exact target from search_tools." },
                    ["arguments"] = new Map { ["type"] = "object", ["description"] = "Target inputs; defaults to {}." },
                    ["argumentsJson"] = new Map { ["type"] = "string", ["description"] = "JSON object string instead of arguments." },
                    [Context] = new Map { ["type"] = "string", ["description"] = "Verified project:Editor identity, outside target inputs. Required for unscoped writes." }
                }, false));
            return tools;
        }

        private static Map Wrapper(string name, string description, string required, Map properties, bool readOnly) =>
            new Map {
                ["name"] = name, ["description"] = description,
                ["inputSchema"] = new Map { ["type"] = "object", ["properties"] = properties,
                    ["required"] = new[] { required }, ["additionalProperties"] = false },
                ["annotations"] = new Map { ["readOnlyHint"] = readOnly, ["destructiveHint"] = !readOnly,
                    ["idempotentHint"] = readOnly, ["openWorldHint"] = !readOnly }
            };

        private static readonly Dictionary<string, string> Keywords = new Dictionary<string, string> {
            ["场景"]="scene", ["截图"]="capture", ["录屏"]="record", ["游戏"]="game", ["视图"]="view",
            ["层级"]="hierarchy", ["预制体"]="prefab", ["对象"]="object", ["物体"]="object", ["组件"]="component",
            ["属性"]="property", ["图片"]="sprite", ["精灵"]="sprite", ["点击"]="click", ["拖动"]="drag",
            ["拖拽"]="drag", ["滚动"]="scroll", ["鼠标"]="mouse", ["键盘"]="key", ["查找"]="find",
            ["日志"]="log", ["执行"]="execute", ["代码"]="code", ["编译"]="compilation", ["检查"]="audit",
            ["错误"]="error", ["项目"]="project", ["资源"]="asset", ["创建"]="create", ["编辑器"]="editor",
            ["任务"]="task", ["设置"]="set", ["选择"]="selection", ["状态"]="state", ["界面"]="ui"
        };

        internal static string Search(MCPToolExporter exporter, Map args, string route)
        {
            if (!exporter.IsLite) return Unavailable();
            if (!args.TryGetValue("query", out var q) || !(q is string query) || string.IsNullOrWhiteSpace(query) ||
                query.Length > 128 || args.Keys.Any(k => k != "query" && k != "limit" && k != Context))
                return Invalid("Expected a non-empty query (max 128 characters) and optional limit.");
            var limit = 3;
            if (args.TryGetValue("limit", out var raw))
            {
                if (!Number(raw, out double n) || n < 1 || n > 5 || n != Math.Truncate(n))
                    return Invalid("limit must be an integer from 1 to 5.");
                limit = (int)n;
            }
            if (args.TryGetValue(Context, out var expected) && !(expected is string))
                return Invalid("Invalid expected_context.");
            var error = MCPProjectContext.Validate(MCPProjectContext.Current, route, expected as string, false);
            if (error != null) return ToolResultFormatter.Error(error);

            string text = query.Trim().ToLowerInvariant();
            var tools = exporter.ExportTargetTools();
            var exact = tools.FirstOrDefault(t => (string)t["name"] == text);
            foreach (var pair in Keywords) text = text.Replace(pair.Key, " " + pair.Value + " ");
            var terms = text.Split(new[] { ' ', '_', '-', ',', '，', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Distinct().ToArray();
            var matches = exact != null ? new[] { exact } : tools
                .Select(t => new { tool = t, score = Rank(t, terms) }).Where(t => t.score > 0)
                .OrderByDescending(t => t.score).ThenBy(t => (string)t.tool["name"], StringComparer.Ordinal)
                .Select(t => t.tool).ToArray();
            var selected = matches.Take(limit).ToList();
            foreach (var tool in selected)
            {
                var fields = (Map)((Map)tool["inputSchema"])["properties"];
                tool["readOnlyHint"] = !fields.Remove(Context);
            }
            return SimpleJsonHelper.Serialize(new Map { ["success"] = true, ["total"] = matches.Length, ["tools"] = selected });
        }

        private static int Rank(Map tool, string[] terms)
        {
            var name = (string)tool["name"];
            var tokens = name.Split('_');
            var description = (string)tool["description"] ?? "";
            int score = 0;
            foreach (var term in terms)
            {
                if (tokens.Contains(term)) score += 8;
                else if (name.Contains(term)) score += 5;
                else if (description.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score++;
                else return 0;
            }
            return score;
        }

        internal static string Unavailable() => ToolResultFormatter.Error("TOOL_NOT_EXPOSED",
            new { hint = "Use search_tools, then call_tool with an enabled target. Refresh tools/list if the profile changed." });

        private static string Invalid(string hint) =>
            ToolResultFormatter.Error("INVALID_PARAM", new { hint, executed = false });

        internal static string Bind(MCPToolExporter exporter, Map outer, out string name, out Map input)
        {
            name = null;
            input = null;
            if (outer == null || !outer.TryGetValue("name", out var raw) || !(raw is string target) ||
                outer.Keys.Any(k => k != "name" && k != "arguments" && k != "argumentsJson" && k != Context))
                return Invalid("Provide a name and put target parameters inside arguments.");
            var definition = exporter.FindLiteTarget(target);
            if (definition == null) return Unavailable();
            if (!TryReadInput(outer, out var values))
                return Invalid("Use either arguments (object) or argumentsJson (JSON object string), not both.");
            if (values.ContainsKey(Context)) return Invalid("Put expected_context on call_tool, outside target arguments.");

            var schema = (Map)definition["inputSchema"];
            var properties = (Map)schema["properties"];
            if (schema.TryGetValue("required", out var required))
                foreach (var key in (IEnumerable<string>)required)
                    if (!values.ContainsKey(key)) return Invalid("Missing target argument: " + key);
            foreach (var pair in values)
                if (!properties.TryGetValue(pair.Key, out var field) || !ValidType(pair.Value, (Map)field))
                    return Invalid("Invalid target argument: " + pair.Key + ". Check search_tools for its schema.");
            if (outer.TryGetValue(Context, out var expected))
            {
                if (!(expected is string)) return Invalid("Invalid expected_context.");
                values[Context] = expected;
            }
            input = values;
            name = target;
            return null;
        }

        internal static bool TryReadInput(Map outer, out Map input)
        {
            input = null;
            if (outer.TryGetValue("argumentsJson", out var json))
            {
                if (outer.ContainsKey("arguments") || !(json is string text)) return false;
                try
                {
                    using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
                    var obj = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (reader.Read()) return false;
                    input = (Map)Unwrap(obj);
                }
                catch (JsonException) { return false; }
                catch (ArgumentException) { return false; }
                return true;
            }
            if (!outer.TryGetValue("arguments", out var supplied)) input = new Map();
            else if (supplied is Map args) input = new Map(args);
            return input != null;
        }

        private static object Unwrap(JToken token)
        {
            if (token is JObject obj) return obj.Properties().ToDictionary(p => p.Name, p => Unwrap(p.Value));
            if (token is JArray array) return array.Select(Unwrap).ToList();
            if (token is JValue value) return value.Value;
            throw new JsonException("Unsupported JSON input.");
        }

        private static bool Number(object value, out double number)
        {
            number = 0;
            if (!(value is int || value is long || value is float || value is double || value is decimal)) return false;
            number = Convert.ToDouble(value);
            return !double.IsNaN(number) && !double.IsInfinity(number);
        }

        private static bool ValidType(object value, Map field)
        {
            switch (field["type"])
            {
                case "integer": return Number(value, out var n) && Math.Truncate(n) == n;
                case "number": return Number(value, out _);
                case "boolean": return value is bool;
                case "object": return value is Map;
                case "string": return value is string s &&
                    (!field.TryGetValue("enum", out var options) || ((IEnumerable<string>)options).Contains(s));
                case "array":
                    if (!(value is IList list) || !field.TryGetValue("items", out var items) || !(items is Map item)) return false;
                    foreach (var element in list) if (!ValidType(element, item)) return false;
                    return true;
                default: return false;
            }
        }
    }
}
