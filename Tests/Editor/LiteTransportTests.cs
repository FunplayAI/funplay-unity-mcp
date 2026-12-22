// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.Services;
using Funplay.Editor.Settings;
using Funplay.Editor.State;
using Funplay.Editor.Threading;
using Funplay.Editor.Tools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Funplay.Editor.Tests
{
    public sealed class LiteTransportTests : IApplicationPaths
    {
        public string ProjectPath { get; private set; }
        public string AssetsPath => Path.Combine(ProjectPath, "Assets");
        public string DataPath => AssetsPath;
        public string TempPath => Path.Combine(ProjectPath, "Temp");
        public string PersistentDataPath => Path.Combine(ProjectPath, "Persistent");
        private SettingsController settings;
        private MCPToolExporter exporter;
        private MCPRequestHandler handler;
        private MCPResourceProvider resources;
        private ImmediateThread thread;
        private MCPInteractionLog log;

        [SetUp] public void Setup()
        {
            ProjectPath = Path.Combine(Path.GetTempPath(), "LiteTransport-" + Guid.NewGuid().ToString("N"));
            settings = new SettingsController(this) { MCPToolExportProfile = "lite" };
            thread = new ImmediateThread();
            log = new MCPInteractionLog();
            exporter = new MCPToolExporter(settings);
            resources = new MCPResourceProvider(null, this, log);
            var bridge = new MCPExecutionBridge(thread, settings, new StateController(), new FunctionInvokerController(), log);
            handler = new MCPRequestHandler(exporter, bridge, resources, new MCPPromptProvider("Lite", ProjectPath, null, exporter),
                "Unity", "1", MCPProjectContext.Current.project_id);
        }

        [TearDown] public void Cleanup()
        {
            resources?.Dispose();
            if (Directory.Exists(ProjectPath)) Directory.Delete(ProjectPath, true);
        }

        private static MCPRequest Call(string name, Map input) => new MCPRequest {
            Id = 3, Method = "tools/call", Params = new Map { ["name"] = name, ["arguments"] = input }
        };
        private JObject Read(MCPRequest req)
        {
            var reply = handler.HandleRequestAsync(req, default).GetAwaiter().GetResult();
            Assert.IsNull(reply.Error, reply.Error?.Message);
            return JObject.Parse((string)JObject.FromObject(reply.Result)["content"][0]["text"]);
        }
        private JObject Search(string query) => Read(Call("search_tools", new Map { ["query"] = query }));
        private static MCPRequest Wrap(string name, Map input) =>
            Call("call_tool", new Map { ["name"] = name, ["arguments"] = input });

        [Test] public void LiteIsSmallerAndOnlyReturnsAllowedSchemas()
        {
            var visible = exporter.ExportTools();
            CollectionAssert.AreEquivalent(new[] { "search_tools", "call_tool", "get_editor_state" },
                visible.Select(t => t["name"]));
            Assert.IsFalse((bool)((Map)visible.Single(t => (string)t["name"] == "call_tool")["annotations"])["readOnlyHint"]);
            var lite = MCPToolExporter.EstimateDefinitionTokens(visible);
            var core = MCPToolExporter.EstimateDefinitionTokens(exporter.ExportTargetTools());
            TestContext.Out.WriteLine($"Lite {lite} / Core {core} estimated tokens");
            Assert.Less(lite, core);
            var exact = Search("execute_code");
            Assert.AreEqual(1, (int)exact["total"]);
            var found = exact["tools"][0];
            Assert.IsFalse((bool)found["readOnlyHint"]);
            Assert.IsNull(found["inputSchema"]["properties"]["expected_context"]);
            Assert.AreEqual("capture_scene_view", (string)Search("场景截图")["tools"][0]["name"]);
            Assert.AreEqual("get_task", (string)Search("get_task")["tools"][0]["name"]);
            Assert.LessOrEqual(Search("get")["tools"].Count(), 3);
            settings.MCPCoreTools = Array.Empty<string>();
            Assert.AreEqual(2, exporter.ExportTools().Count);
            Assert.AreEqual(0, (int)Search("get_task")["total"]);
            Assert.AreEqual("TOOL_NOT_EXPOSED", (string)Read(Wrap("get_task", new Map()))["code"]);
        }

        [TestCase("search_tools")]
        [TestCase("call_tool")]
        [TestCase("delete_game_object")]
        [TestCase("unknown")]
        public void CannotReachHiddenOrRecursiveTools(string name)
        {
            Assert.AreEqual("TOOL_NOT_EXPOSED", (string)Read(Wrap(name, new Map()))["code"]);
            Assert.AreEqual("TOOL_NOT_EXPOSED", (string)Read(Call("get_scene_info", new Map()))["code"]);
            Assert.AreEqual(0, thread.Queued);
        }

        [TestCase("[]")]
        [TestCase("{")]
        [TestCase("{\"query\":true}")]
        [TestCase("{\"query\":\"ok\",\"query\":\"other\"}")]
        [TestCase("{\"expected_context\":\"nested\"}")]
        [TestCase("{\"unknown\":1}")]
        public void InvalidInputsNeverReachUnity(string json)
        {
            var args = new Map { ["name"] = "get_tool_capabilities", ["argumentsJson"] = json };
            Assert.AreEqual("INVALID_PARAM", (string)Read(Call("call_tool", args))["code"]);
            Assert.AreEqual(0, thread.Queued);
        }

        [Test] public void InvalidLimitsAndAmbiguousInputsFailBeforeDispatch()
        {
            foreach (object limit in new object[] { 0, 1.5, "2", 6, double.NaN })
                Assert.AreEqual("INVALID_PARAM", (string)Read(Call("search_tools", new Map { ["query"] = "get", ["limit"] = limit }))["code"]);
            Assert.AreEqual("INVALID_PARAM", (string)Search("  ")["code"]);
            Assert.AreEqual("INVALID_PARAM", (string)Search(new string('x',129))["code"]);
            var both = new Map { ["name"] = "get_scene_info", ["arguments"] = new Map(), ["argumentsJson"] = "{}" };
            Assert.AreEqual("INVALID_PARAM", (string)Read(Call("call_tool", both))["code"]);
            Assert.AreEqual(0, thread.Queued);
        }

        [Test] public void FastPathsKeepTransportContextAndExecutionRules()
        {
            var args = new Map { ["name"] = "execute_code", ["argumentsJson"] = "{\"action\":\"recover_journal\"}" };
            Assert.AreEqual("PROJECT_CONTEXT_REQUIRED", (string)Read(Call("call_tool", args))["code"]);
            args["expected_context"] = MCPProjectContext.Current.expected_context;
            Assert.AreEqual("EXECUTION_JOURNAL_RECOVERY_REQUIRES_FULL", (string)Read(Call("call_tool", args))["code"]);
            var req = Wrap("execute_code", new Map { ["request_key"] = "r", ["code"] = "return 1;" });
            req.TransportProjectId = MCPProjectContext.Current.project_id;
            req.IsBrokerRedelivery = true;
            Assert.IsNull(handler.ResolveLiteCall(ref req));
            Assert.IsTrue(MCPServerService.IsDurableExecutionRequest(req));
            Assert.IsTrue(req.IsBrokerRedelivery);
            Assert.AreEqual("r", ((Map)req.Params["arguments"])["request_key"]);
            Assert.AreEqual(MCPProjectContext.Current.project_id, req.TransportProjectId);
            var task = Wrap("get_task", new Map { ["task_id"] = "execution:" + Guid.NewGuid().ToString("N"), ["wait_seconds"] = 0d });
            Assert.IsNull(handler.ResolveLiteCall(ref task));
            Assert.IsTrue(MCPServerService.IsBoundedStatusRequest(task));
            Assert.IsFalse((bool)Read(task)["success"]);
            Assert.AreEqual(0, thread.Queued);
        }

        [Test] public void DispatchUsesActualToolAndPreservesActivityAndContext()
        {
            var request = Call("call_tool", new Map { ["name"] = "get_editor_state", ["argumentsJson"] = "{}" });
            var reply = Read(request);
            Assert.IsTrue((bool)reply["success"], reply.ToString());
            Assert.AreEqual("get_editor_state", log.GetEntries().Single().ToolName);
            Assert.IsNotNull(reply["context"]);
            settings.MCPToolExportProfile = "core";
            Assert.IsFalse(exporter.ExportTools().Any(t => MCPLiteTools.IsWrapper((string)t["name"])));
        }

        [Test] public void ResolvedTargetsStillRespectRevocationAndEditorIdentity()
        {
            var request = Wrap("execute_code", new Map { ["action"] = "recover_journal" });
            Assert.IsNull(handler.ResolveLiteCall(ref request));
            settings.MCPCoreTools = new[] { "get_task" };
            Assert.AreEqual("TOOL_NOT_EXPOSED", (string)Read(request)["code"]);
            settings.MCPToolExportProfile = "full";
            Assert.AreEqual("TOOL_NOT_EXPOSED", (string)Read(request)["code"]);

            settings.MCPToolExportProfile = "lite";
            var wrong = Wrap("get_task", new Map());
            wrong.TransportProjectId = "not-the-current-project";
            var result = handler.HandleRequestAsync(wrong, default).GetAwaiter().GetResult();
            Assert.AreEqual("PROJECT_CONTEXT_MISMATCH", result.Error.Message);
            Assert.AreEqual(0, thread.Queued);
        }

        [Test] public void EachListedTargetAcceptsItsAdvertisedNameAndHasMatchingSchemas()
        {
            foreach (var target in exporter.ExportTargetTools())
            {
                string name = (string)target["name"];
                var direct = exporter.FindLiteTarget(name);
                Assert.NotNull(direct, name);
                Assert.IsTrue(JToken.DeepEquals(JToken.FromObject(target), JToken.FromObject(direct)), name);
                var search = Search(name);
                Assert.AreEqual(name, (string)search["tools"][0]["name"]);
                Assert.AreEqual(1, (int)search["total"]);
            }
        }

        private sealed class ImmediateThread : IEditorThreadHelper
        {
            internal int Queued;
            public bool IsMainThread => true;
            public Task ExecuteOnEditorThreadAsync(Action action) { action(); return Task.CompletedTask; }
            public Task<T> ExecuteOnEditorThreadAsync<T>(Func<T> func) { Queued++; return Task.FromResult(func()); }
            public Task<T> ExecuteAsyncOnEditorThreadAsync<T>(Func<Task<T>> func) { Queued++; return func(); }
            public void Dispose() { }
        }
    }
}
