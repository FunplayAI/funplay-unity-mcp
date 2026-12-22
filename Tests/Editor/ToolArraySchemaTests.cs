// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Funplay.Editor.Api.Models;
using Funplay.Editor.MCP.Server;
using Funplay.Editor.Services;
using Funplay.Editor.Settings;
using Funplay.Editor.Tools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Funplay.Editor.Tests
{
    public sealed class ToolArraySchemaTests
    {
        public enum Choice { Alpha, Beta }

        // Deliberately not a ToolProvider: this fixture must not add tools to real projects.
        public static void Sample(List<int[]> numbers, string[] labels, Choice[] choices, bool[] flags,
            List<double> weights, string json = null) { }

        [TestCase("core")]
        [TestCase("full")]
        [TestCase("lite")]
        public void ExportIncludesTypedItemsForReflectedAndLegacyDefinitions(string profile)
        {
            var name = "test_collection_" + Guid.NewGuid().ToString("N");
            var paths = new Paths(name);
            var definition = ToolSchemaBuilder.BuildFromMethod(name, typeof(ToolArraySchemaTests).GetMethod(nameof(Sample)));
            definition.function.parameters.properties.Add("legacy", new ToolPropertyDef { type = "array" });
            ToolRegistry.Register(name, definition, args => args["labels"]);
            try
            {
                var settings = new SettingsController(paths) {
                    MCPToolExportProfile = profile, MCPCoreTools = new[] { name }, MCPFullTools = new[] { name }
                };
                var exporter = new MCPToolExporter(settings);
                var tool = profile == "lite" ? exporter.FindLiteTarget(name) : exporter.ExportTools().Single();
                Assert.IsNotNull(tool);
                var schema = JObject.Parse(SimpleJsonHelper.Serialize(tool))["inputSchema"];
                var props = schema["properties"];
                Assert.AreEqual("array", (string)props["numbers"]["items"]["type"]);
                Assert.AreEqual("integer", (string)props["numbers"]["items"]["items"]["type"]);
                Assert.AreEqual("string", (string)props["labels"]["items"]["type"]);
                Assert.AreEqual("string", (string)props["legacy"]["items"]["type"]);
                Assert.AreEqual("string", (string)props["choices"]["items"]["type"]);
                CollectionAssert.AreEqual(new[] { "Alpha", "Beta" }, props["choices"]["items"]["enum"].Values<string>());
                Assert.AreEqual("boolean", (string)props["flags"]["items"]["type"]);
                Assert.AreEqual("number", (string)props["weights"]["items"]["type"]);
                Assert.AreEqual("string", (string)props["json"]["type"]);
                Assert.IsNull(props["json"]["items"]);
                CollectionAssert.DoesNotContain(schema["required"].Values<string>().ToArray(), "json");
            }
            finally
            {
                ToolRegistry.Unregister(name);
                if (Directory.Exists(paths.ProjectPath)) Directory.Delete(paths.ProjectPath, true);
            }
        }

        [Test]
        public void NestedToolArgumentsRoundTripWithoutTreatingLiteralBracketsAsJsonBoundaries()
        {
            var labels = new[] { "a]b}c", "a[{", "quote \" and \\", "\"", "2026-01-01T00:00:00Z", "中文", "" };
            var args = new Dictionary<string, object> {
                ["labels"] = labels, ["numbers"] = new[] { new[] { 1, 2 }, Array.Empty<int>() },
                ["json"] = "[\"x\"]", ["choice"] = new[] { "Alpha", "Beta" }
            };
            var outer = new Dictionary<string, object> { ["arguments"] = args, ["after"] = true };
            var decoded = (Dictionary<string, object>)SimpleJsonHelper.Deserialize(SimpleJsonHelper.Serialize(outer));
            Assert.AreEqual(true, decoded["after"]);
            var inner = (Dictionary<string, object>)decoded["arguments"];
            var invoker = new FunctionInvokerController();
            var actual = (string[])invoker.ConvertValue(SimpleJsonHelper.Serialize(inner["labels"]), typeof(string[]));
            CollectionAssert.AreEqual(labels, actual);
            var numbers = (List<int[]>)invoker.ConvertValue(SimpleJsonHelper.Serialize(inner["numbers"]), typeof(List<int[]>));
            CollectionAssert.AreEqual(new[] { 1, 2 }, numbers[0]);
            Assert.IsEmpty(numbers[1]);
            CollectionAssert.AreEqual(new[] { Choice.Alpha, Choice.Beta },
                (Choice[])invoker.ConvertValue(SimpleJsonHelper.Serialize(inner["choice"]), typeof(Choice[])));
            Assert.AreEqual(args["json"], invoker.ConvertValue((string)inner["json"], typeof(string)));
            CollectionAssert.AreEqual(new int?[] { null, 5 }, (List<int?>)invoker.ConvertValue("[null,5]", typeof(List<int?>)));
        }

        [TestCase("42", typeof(int[]))]
        [TestCase("[1,true]", typeof(int[]))]
        [TestCase("[1.5]", typeof(int[]))]
        [TestCase("[\"false\"]", typeof(List<bool>))]
        [TestCase("[null]", typeof(double[]))]
        [TestCase("[{}]", typeof(string[]))]
        [TestCase("[\"Other\"]", typeof(Choice[]))]
        [TestCase("[[1],2]", typeof(List<int[]>))]
        [TestCase("[1][2]", typeof(int[]))]
        public void InvalidElementsAreRejectedInsteadOfCoerced(string json, Type target)
        {
            Assert.Catch(() => new FunctionInvokerController().ConvertValue(json, target));
        }

        private sealed class Paths : IApplicationPaths
        {
            internal Paths(string name) { ProjectPath = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), name)).FullName; }
            public string ProjectPath { get; }
            public string AssetsPath => Path.Combine(ProjectPath, "Assets");
            public string DataPath => AssetsPath;
            public string TempPath => Path.Combine(ProjectPath, "Temp");
            public string PersistentDataPath => Path.Combine(ProjectPath, "User");
        }
    }
}
