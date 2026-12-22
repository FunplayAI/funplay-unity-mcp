// Copyright (C) Funplay. Licensed under MIT.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Funplay.Editor.MCP.Server;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Funplay.Editor.Tests
{
    public sealed class ClientConfigBorrowingTests
    {
        private string sandbox;
        private static readonly string Url = "http://127.0.0.1:24312/mcp/project/" + new string('a', 64) + "/";

        [SetUp]
        public void SetUp()
        {
            sandbox = Path.Combine(Path.GetTempPath(), "FunplayClientConfig_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sandbox);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RoundTripLeavesUnrelatedTextNumbersUnicodeAndBomUntouched(bool jsonc)
        {
            var original = "\uFEFF{\r\n\t\"date\": \"2026-11-19\",\r\n\t\"emoji\": \"🍎中文\",\r\n" +
                "\t\"huge\": 123456789012345678901234567890,\r\n\t\"scientific\": 1.2500e+2,\r\n" +
                (jsonc ? "\t// keep exactly\r\n" : "") + "\t\"mcpServers\": {}\r\n}\r\n";
            var document = new MCPConfigJson(original, jsonc);
            var root = document.Object;
            Assert.AreEqual(JTokenType.String, root["date"].Type);
            root["mcpServers"]["funplay-own"] = new JObject { ["url"] = Url };
            var result = document.Update(root);
            StringAssert.StartsWith(original.Substring(0, original.IndexOf("{}", StringComparison.Ordinal)), result);
            Assert.AreEqual(Url, (string)new MCPConfigJson(result, jsonc).Object["mcpServers"]["funplay-own"]["url"]);
            Assert.AreEqual(result, new MCPConfigJson(result, jsonc).Update(new MCPConfigJson(result, jsonc).Object));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EveryPropertyRemovalAndAdditionCombinationProducesTheExactDesiredObject(bool jsonc)
        {
            for (var mask = 0; mask < 8; mask++)
            for (var add = 0; add < 2; add++)
            {
                var original = jsonc ? "{ /*before*/ \"a\":1, /*middle*/ \"b\":2, \"c\":3, /*after*/ }" :
                    "{\"a\":1,\"b\":2,\"c\":3}";
                var document = new MCPConfigJson(original, jsonc);
                var desired = document.Object;
                for (var i = 0; i < 3; i++) if ((mask & (1 << i)) != 0) desired.Remove(((char)('a' + i)).ToString());
                if (add != 0) desired["new"] = new JObject { ["nested"] = new JArray(true, "x") };
                var result = document.Update(desired);
                Assert.IsTrue(JToken.DeepEquals(desired, new MCPConfigJson(result, jsonc).Object), result);
                if (jsonc) foreach (var comment in new[] { "/*before*/", "/*middle*/", "/*after*/" })
                    StringAssert.Contains(comment, result);
            }
        }

        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("{\"a\":{\"x\":1,\"\\u0078\":2}}")]
        [TestCase("{} garbage")]
        [TestCase("{\"a\":1e}")]
        [TestCase("{\"a\":01}")]
        [TestCase("{\"a\":undefined}")]
        [TestCase("{\"a\":NaN}")]
        [TestCase("{\"a\":'x'}")]
        [TestCase("{\"a\":\"\\x41\"}")]
        [TestCase("{\"a\":\"line\nbreak\"}")]
        [TestCase("{\"a\":[1,,2]}")]
        [TestCase("{\"a\":1,,}")]
        [TestCase("{ /* never ends")]
        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("{\"a\":")]
        public void MalformedOrAmbiguousDocumentsAreRejectedBeforeWriting(string original)
        {
            var target = Target(jsonc: true);
            File.WriteAllText(target.ConfigPath, original);
            Assert.Throws<InvalidOperationException>(() => Write(target));
            Assert.AreEqual(original, File.ReadAllText(target.ConfigPath));
        }

        [TestCase("{ // comment\n \"a\":1 }")]
        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\":[1,]}")]
        public void StrictClientsRejectJsoncRatherThanNormalizingIt(string original)
        {
            Assert.Throws<InvalidOperationException>(() => new MCPConfigJson(original));
            Assert.DoesNotThrow(() => new MCPConfigJson(original, true));
        }

        [TestCase("// comment-only\n")]
        [TestCase("/* comment-only */")]
        [TestCase("")]
        public void EmptyJsoncDocumentsRetainTheirComments(string original)
        {
            var target = Target(jsonc: true);
            File.WriteAllText(target.ConfigPath, original);
            Write(target);
            StringAssert.StartsWith(original, File.ReadAllText(target.ConfigPath));
            Assert.AreEqual(Url, (string)new MCPConfigJson(File.ReadAllText(target.ConfigPath), true)
                .Object["mcpServers"]["funplay-own"]["url"]);
        }

        [Test]
        public void JsoncConfigurationPreservesCustomOptionsAndOnlyUpdatesTheOwnedEndpoint()
        {
            var target = Target(jsonc: true);
            var old = Url.Replace(":24312/", ":25144/");
            var original = "{\n  // keep providers\n  \"provider\": {\"n\":1.2500e+2},\n  \"mcpServers\": {\n" +
                "    \"funplay-own\": {\"url\":\"" + old + "\", /*keep token template*/ \"headers\":{\"Authorization\":\"${TOKEN}\"}, \"timeout\":42},\n" +
                "    \"other\": {\"command\":\"keep\"},\n  },\n}\n";
            File.WriteAllText(target.ConfigPath, original);
            Write(target);
            var result = File.ReadAllText(target.ConfigPath);
            Assert.AreEqual(original.Replace(old, Url), result);
            Write(target);
            Assert.AreEqual(result, File.ReadAllText(target.ConfigPath));
        }

        [TestCase("{\"url\":\"https://elsewhere.example/mcp\"}")]
        [TestCase("{\"url\":\"http://127.0.0.1:24312/mcp/project/other/\"}")]
        [TestCase("{\"enabled\":false}")]
        [TestCase("{\"command\":\"node\",\"url\":\"http://127.0.0.1:24312/mcp\"}")]
        [TestCase("{\"url\":\"http://127.0.0.1:24312/mcp\",\"disabled\":true}")]
        [TestCase("{\"url\":\"http://127.0.0.1:24312/mcp\",\"enabled\":\"false\"}")]
        [TestCase("17")]
        public void RepointedDisabledOrLocalEntriesNeedReview(string value)
        {
            var target = Target();
            var original = "{\"mcpServers\":{\"funplay-own\":" + value + "}}";
            File.WriteAllText(target.ConfigPath, original);
            Assert.Throws<InvalidOperationException>(() => Write(target));
            Assert.AreEqual(original, File.ReadAllText(target.ConfigPath));
        }

        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("false")]
        [TestCase("\"keep\"")]
        public void NonObjectServerContainersAreNeverReplaced(string container)
        {
            var target = Target();
            var original = "{\"mcpServers\":" + container + "}";
            File.WriteAllText(target.ConfigPath, original);
            Assert.Throws<InvalidOperationException>(() => Write(target));
            Assert.AreEqual(original, File.ReadAllText(target.ConfigPath));
        }

        [TestCase("sse")]
        [TestCase("stdio")]
        public void UrlOnlyClientsRemoveObsoleteTransportWithoutLosingOptions(string transport)
        {
            var target = Target();
            File.WriteAllText(target.ConfigPath, new JObject { ["mcpServers"] = new JObject {
                ["funplay-own"] = new JObject { ["url"] = Url, ["type"] = transport, ["timeout"] = 42 }
            }}.ToString());
            Write(target);
            var entry = new MCPConfigJson(File.ReadAllText(target.ConfigPath)).Object["mcpServers"]["funplay-own"];
            Assert.IsNull(entry["type"]);
            Assert.AreEqual(42, (int)entry["timeout"]);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConcurrentEditsAndNewFileRacesLeaveTheExternalContentIntact(bool initiallyExists)
        {
            var path = Path.Combine(sandbox, "mcp.json");
            var original = initiallyExists ? "{\"old\":1}" : null;
            if (initiallyExists) File.WriteAllText(path, original);
            Assert.Throws<InvalidOperationException>(() => MCPClientConfigFile.Write(path, original, "{}",
                () => File.WriteAllText(path, "{\"external\":true}")));
            Assert.AreEqual("{\"external\":true}", File.ReadAllText(path));
            Assert.IsEmpty(Directory.GetFiles(sandbox, "*.tmp"));
        }

        [Test]
        public void ReadOnlyConfigIsPreserved()
        {
            var target = Target();
            File.WriteAllText(target.ConfigPath, "{}");
            File.SetAttributes(target.ConfigPath, File.GetAttributes(target.ConfigPath) | FileAttributes.ReadOnly);
            try
            {
                Assert.Throws<InvalidOperationException>(() => Write(target));
                Assert.AreEqual("{}", File.ReadAllText(target.ConfigPath));
            }
            finally { File.SetAttributes(target.ConfigPath, FileAttributes.Normal); }
        }

        [Test]
        public void SymlinkedConfigIsNeverReplacedAndItsTargetIsUntouched()
        {
            if (Application.platform == RuntimePlatform.WindowsEditor) Assert.Ignore("Unix symlink fixture.");
            var actual = Path.Combine(sandbox, "actual.json");
            var target = Target();
            File.WriteAllText(actual, "{}");
            using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "/bin/ln", Arguments = "-s \"" + actual + "\" \"" + target.ConfigPath + "\"",
                UseShellExecute = false, CreateNoWindow = true
            }))
            {
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode);
            }
            Assert.Throws<InvalidOperationException>(() => Write(target));
            Assert.AreEqual("{}", File.ReadAllText(actual));
            Assert.IsTrue((File.GetAttributes(target.ConfigPath) & FileAttributes.ReparsePoint) != 0);
        }

        [Test]
        public void LargeConfigKeepsAllFieldsAndRejectsExcessiveDepthAndSize()
        {
            var text = "{\"values\":[" + string.Join(",", Enumerable.Range(0, 20000)) + "],\"mcpServers\":{}}";
            var document = new MCPConfigJson(text);
            var desired = document.Object;
            desired["mcpServers"]["funplay-own"] = new JObject { ["url"] = Url };
            StringAssert.StartsWith(text.Substring(0, text.Length - 3), document.Update(desired));
            Assert.Throws<InvalidOperationException>(() => new MCPConfigJson(new string(' ', MCPConfigJson.MaximumLength + 1)));
            var deep = "{\"a\":" + new string('[', 130) + "0" + new string(']', 130) + "}";
            Assert.Throws<InvalidOperationException>(() => new MCPConfigJson(deep));
        }

        [TestCase("{}", false)]
        [TestCase("{\"enabled\":false}", false)]
        [TestCase("{\"type\":\"sse\"}", false)]
        [TestCase("{\"command\":\"node\"}", false)]
        [TestCase("{\"timeout\":42}", true)]
        public void StatusInspectsTheActualEntryNotJustFileExistence(string options, bool expected)
        {
            var target = Target(jsonc: true);
            var entry = new MCPConfigJson(options).Object;
            if (options != "{}") entry["url"] = Url;
            File.WriteAllText(target.ConfigPath, new JObject { ["mcpServers"] = new JObject { ["funplay-own"] = entry } }.ToString());
            Assert.AreEqual(expected, FunplayMCPClientConfigPanel.IsTargetConfigured(target, "funplay-own", Url, sandbox));
        }

        [Test]
        public void ProjectDefaultJsonSettingsDoNotAffectClientConfiguration()
        {
            var defaults = JsonConvert.DefaultSettings;
            try
            {
                JsonConvert.DefaultSettings = () => throw new InvalidOperationException("must not consult project defaults");
                var target = Target();
                Write(target);
                Write(target);
                Assert.AreEqual(Url, (string)new MCPConfigJson(File.ReadAllText(target.ConfigPath))
                    .Object["mcpServers"]["funplay-own"]["url"]);
            }
            finally { JsonConvert.DefaultSettings = defaults; }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PiUsesOneWorkspaceForConfigAndSharedSkillsAndReusesItsNormalizedNamespace(bool worktree)
        {
            if (worktree) File.WriteAllText(Path.Combine(sandbox, ".git"), "gitdir: ../owned-worktree\n");
            else Directory.CreateDirectory(Path.Combine(sandbox, ".git"));
            var project = Path.Combine(sandbox, "Games", "Unity");
            Directory.CreateDirectory(project);
            var target = FunplayMCPClientConfigPanel.CreatePiTarget(project);
            Assert.AreEqual(Path.Combine(sandbox, ".pi", "mcp.json"), target.ConfigPath);
            Assert.AreEqual(Path.Combine(sandbox, ".agents", "skills"), ProjectSkillsManager.GetAdditionalSkillsRoot(project, "pi"));
            Directory.CreateDirectory(Path.GetDirectoryName(target.ConfigPath));
            File.WriteAllText(target.ConfigPath, "{\"mcpServers\":{\"funplay_own\":{\"url\":\"" + Url + "\",\"timeout\":42}}}");
            Write(target);
            var servers = new MCPConfigJson(File.ReadAllText(target.ConfigPath)).Object["mcpServers"] as JObject;
            Assert.AreEqual(1, servers.Count);
            Assert.AreEqual(42, (int)servers["funplay_own"]["timeout"]);
            Assert.AreEqual("pi", ProjectSkillsManager.GetPlatformIdForConfigTarget("Pi"));
        }

        [Test]
        public void PiRejectsAmbiguousNormalizedNames()
        {
            var target = Target();
            target.IsPi = true;
            var original = "{\"mcpServers\":{\"funplay_own\":{\"url\":\"" + Url + "\"},\"funplay-own\":{\"url\":\"" + Url + "\"}}}";
            File.WriteAllText(target.ConfigPath, original);
            Assert.Throws<InvalidOperationException>(() => Write(target));
            Assert.AreEqual(original, File.ReadAllText(target.ConfigPath));
        }

        [Test]
        public void PathsRespectTheClientScopeAndPlatformRatherThanDirectoryExistence()
        {
            Assert.AreEqual(Path.Combine(sandbox, "Library", "Application Support", "Code", "User", "mcp.json"),
                FunplayMCPClientConfigPanel.GetVSCodeConfigPath(sandbox, RuntimePlatform.OSXEditor, _ => null));
            Assert.AreEqual(Path.Combine(sandbox, "xdg", "Code", "User", "mcp.json"),
                FunplayMCPClientConfigPanel.GetVSCodeConfigPath(sandbox, RuntimePlatform.LinuxEditor,
                    key => key == "XDG_CONFIG_HOME" ? Path.Combine(sandbox, "xdg") : null));
            Assert.AreEqual(Path.Combine(sandbox, "portable", "user-data", "User", "mcp.json"),
                FunplayMCPClientConfigPanel.GetVSCodeConfigPath(sandbox, RuntimePlatform.OSXEditor,
                    key => key == "VSCODE_PORTABLE" ? Path.Combine(sandbox, "portable") : null));
            Assert.AreEqual(Path.Combine(sandbox, "custom", "Code", "User", "mcp.json"),
                FunplayMCPClientConfigPanel.GetVSCodeConfigPath(sandbox, RuntimePlatform.WindowsEditor,
                    key => key == "VSCODE_APPDATA" ? Path.Combine(sandbox, "custom") : null));
            Assert.AreEqual(Path.Combine(sandbox, "AppData", "Roaming", "Code", "User", "mcp.json"),
                FunplayMCPClientConfigPanel.GetVSCodeConfigPath(sandbox, RuntimePlatform.WindowsEditor, _ => null));
            Assert.AreEqual(Path.Combine(sandbox, ".trae", "mcp.json"), FunplayMCPClientConfigPanel.GetTraeConfigPath(sandbox));
            Assert.AreEqual(Path.Combine(sandbox, "codex-home", "config.toml"),
                FunplayMCPClientConfigPanel.GetCodexConfigPath("unused", Path.Combine(sandbox, "codex-home")));
        }

        [Test]
        public void SharedSkillsRemainUntilTheLastClientIsDisabled()
        {
            Directory.CreateDirectory(Path.Combine(sandbox, ".git"));
            ProjectSkillsManager.ApplyConfiguration(sandbox, new[] { "antigravity", "pi" }, Array.Empty<string>());
            var skill = Path.Combine(ProjectSkillsManager.GetAntigravitySkillsRoot(sandbox), "funplay-unity-ui-composition", "SKILL.md");
            Assert.IsTrue(File.Exists(skill));
            foreach (var platform in new[] { "antigravity", "pi" })
                Assert.IsFalse(ProjectSkillsManager.GetUpgradeStatus(sandbox, ProjectSkillsManager.LoadManifest(sandbox), platform).HasUpdates);
            ProjectSkillsManager.ApplyConfiguration(sandbox, new[] { "pi" }, Array.Empty<string>());
            Assert.IsTrue(File.Exists(skill));
            Assert.IsTrue(File.Exists(Path.Combine(sandbox, "AGENTS.md")));
            ProjectSkillsManager.ApplyConfiguration(sandbox, Array.Empty<string>(), Array.Empty<string>());
            Assert.IsFalse(File.Exists(skill));
        }

        [TestCase("Qoder CLI / App", ".qoder", "settings.json", "http")]
        [TestCase("Qoder IDE", ".qoder", "mcp.json", null)]
        [TestCase("Qoder CN IDE", ".qoder-cn", "mcp.json", null)]
        [TestCase("Qoder CN CLI", ".qoder-cn", "settings.json", "http")]
        [TestCase("WorkBuddy Code IDE 5+", ".codebuddy", "mcp.json", "streamableHttp")]
        [TestCase("CodeBuddy IDE 4.x", "game", ".mcp.json", "http")]
        [TestCase("Kiro", ".kiro/settings", "mcp.json", null)]
        public void OnlyTheChosenEditionIsConfigured(string name, string folder, string file, string type)
        {
            var targets = Editions();
            var target = targets.Single(t => t.Name == name);
            Assert.AreEqual(Path.Combine(sandbox, folder.Replace('/', Path.DirectorySeparatorChar), file), target.ConfigPath);
            Configure(target);
            var root = JObject.Parse(File.ReadAllText(target.ConfigPath));
            var expected = new JObject { ["url"] = Url };
            if (type != null) expected["type"] = type;
            Assert.IsTrue(JToken.DeepEquals(expected, root["mcpServers"]["funplay-own"]));
            CollectionAssert.AreEquivalent(new[] { target.ConfigPath }, Directory.GetFiles(sandbox, "*", SearchOption.AllDirectories));
            foreach (var item in targets.Where(t => !t.IsLMStudio && !t.IsDeepSeekHarness))
                Assert.AreEqual(item.Name == name, Configured(item), item.Name);
        }

        [Test]
        public void ConfigDirectoryOverridesDoNotRedirectSiblingEditions()
        {
            var targets = Editions(key => key.EndsWith("_CONFIG_DIR", StringComparison.Ordinal) || key == "COPILOT_HOME"
                ? Path.Combine(sandbox, key) : null).ToDictionary(t => t.Name);
            void Check(string name, string directory, string file) =>
                Assert.AreEqual(Path.Combine(sandbox, directory, file), targets[name].ConfigPath);
            Check("Qoder CLI / App", "QODER_CONFIG_DIR", "settings.json");
            Check("Qoder CN CLI", "QODERCN_CONFIG_DIR", "settings.json");
            Check("Qoder IDE", ".qoder", "mcp.json");
            Check("Qoder CN IDE", ".qoder-cn", "mcp.json");
            Check("GitHub Copilot", "COPILOT_HOME", "mcp-config.json");
            Check("Claude Code", "CLAUDE_CONFIG_DIR", ".claude.json");
            Assert.IsTrue(targets["Claude Code"].UseProjectScope);
            Assert.IsEmpty(Directory.GetFiles(sandbox, "*", SearchOption.AllDirectories));
        }

        [TestCase(RuntimePlatform.LinuxEditor)]
        [TestCase(RuntimePlatform.OSXEditor)]
        [TestCase(RuntimePlatform.WindowsEditor)]
        public void VsCodeAndInsidersKeepSeparateProfilesAndJsonc(RuntimePlatform platform)
        {
            var targets = Editions(platform: platform);
            var stable = targets.Single(t => t.Name == "VS Code");
            var insiders = targets.Single(t => t.Name == "VS Code Insiders");
            Assert.AreNotEqual(stable.ConfigPath, insiders.ConfigPath);
            Assert.AreEqual(stable.ConfigPath.Replace(Path.Combine("Code", "User"), Path.Combine("Code - Insiders", "User")), insiders.ConfigPath);
            Directory.CreateDirectory(Path.GetDirectoryName(insiders.ConfigPath));
            File.WriteAllText(insiders.ConfigPath, "{// keep\n\"servers\":{},}");
            Configure(insiders);
            var text = File.ReadAllText(insiders.ConfigPath);
            StringAssert.Contains("// keep", text);
            Assert.AreEqual(Url, (string)new MCPConfigJson(text, true).Object["servers"]["funplay-own"]["url"]);
            Assert.IsTrue(Configured(insiders));
            Assert.IsFalse(File.Exists(stable.ConfigPath));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void CopilotNeverBroadensAnExistingAllowlist(bool empty, bool rename)
        {
            var target = Editions().Single(t => t.Name == "GitHub Copilot");
            Assert.AreEqual(Path.Combine(sandbox, ".copilot", "mcp-config.json"), target.ConfigPath);
            Configure(target);
            var root = JObject.Parse(File.ReadAllText(target.ConfigPath));
            var entry = root["mcpServers"]["funplay-own"];
            Assert.AreEqual("http", (string)entry["type"]);
            Assert.IsTrue(JToken.DeepEquals(new JArray("*"), entry["tools"]));
            entry["tools"] = empty ? new JArray() : new JArray("get_scene_info");
            entry["headers"] = new JObject { ["X-Project"] = "keep" };
            File.WriteAllText(target.ConfigPath, root.ToString());
            var next = rename ? "funplay-new" : "funplay-own";
            FunplayMCPClientConfigPanel.WriteJsonConfiguration(target, next, "funplay-own",
                FunplayMCPClientConfigPanel.CreateHttpEntry(target, Url));
            var servers = JObject.Parse(File.ReadAllText(target.ConfigPath))["mcpServers"];
            Assert.AreEqual(1, servers.Count());
            Assert.IsTrue(JToken.DeepEquals(entry, servers[next]), servers.ToString());
        }

        private FunplayMCPClientConfigPanel.MCPConfigTarget[] Editions(Func<string, string> environment = null,
            RuntimePlatform platform = RuntimePlatform.OSXEditor)
        {
            var project = Path.Combine(sandbox, "game");
            Directory.CreateDirectory(project);
            return FunplayMCPClientConfigPanel.CreateTargets(sandbox, project, platform, environment ?? (_ => null));
        }

        private static bool Configured(FunplayMCPClientConfigPanel.MCPConfigTarget target) =>
            FunplayMCPClientConfigPanel.IsTargetConfigured(target, "funplay-own", Url, null);

        private static void Configure(FunplayMCPClientConfigPanel.MCPConfigTarget target) =>
            FunplayMCPClientConfigPanel.WriteJsonConfiguration(target, "funplay-own", null,
                FunplayMCPClientConfigPanel.CreateHttpEntry(target, Url));

        [TestCase("Kimi", "transport", "http", true)]
        [TestCase("Kimi", "transport", "sse", false)]
        [TestCase("Kiro", "type", "http", true)]
        [TestCase("WorkBuddy Code IDE 5+", "type", null, true)]
        [TestCase("WorkBuddy Code IDE 5+", "type", "sse", false)]
        [TestCase("Qoder CN CLI", "type", "streamable-http", true)]
        public void TransportStatusAndRepairRespectTheClient(string name, string field, string value, bool configured)
        {
            var target = Editions().Single(t => t.Name == name);
            var entry = new JObject { ["url"] = Url, ["headers"] = new JObject { ["X-Project"] = "keep" } };
            if (value != null) entry[field] = value;
            Directory.CreateDirectory(Path.GetDirectoryName(target.ConfigPath));
            File.WriteAllText(target.ConfigPath,
                new JObject { ["mcpServers"] = new JObject { ["funplay-own"] = entry } }.ToString());
            Assert.AreEqual(configured, Configured(target));
            Assert.IsTrue(FunplayMCPClientConfigPanel.IsTargetConfigured(target, "funplay-own", Url, sandbox, checkTransport: false));
            Configure(target);
            var updated = JObject.Parse(File.ReadAllText(target.ConfigPath))["mcpServers"]["funplay-own"];
            Assert.AreEqual("keep", (string)updated["headers"]["X-Project"]);
            Assert.IsTrue(Configured(target));
            if (name == "Kimi" && value == "sse") Assert.IsNull(updated["transport"]);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TraeCliUsesTheWorkspaceAndUpdatesOnlyItsActiveUrl(bool nested)
        {
            if (nested) Directory.CreateDirectory(Path.Combine(sandbox, ".git"));
            var targets = Editions();
            var target = targets.Single(t => t.Name == "TRAE CLI 2");
            var ide = targets.Single(t => t.Name == "Trae");
            var project = Path.Combine(sandbox, "game");
            Assert.AreEqual(Path.Combine(nested ? sandbox : project, ".trae", "traecli.toml"), target.ConfigPath);
            Assert.AreEqual(Path.Combine(project, ".trae", "mcp.json"), ide.ConfigPath);
            FunplayMCPClientConfigPanel.WriteTomlConfiguration(target, "funplay-own", null, Url);
            Assert.AreEqual("[mcp_servers.funplay-own]\nurl = \"" + Url + "\"\n", File.ReadAllText(target.ConfigPath));
            var before = "[mcp_servers]\r\n# keep\r\n[mcp_servers.other]\r\ncommand = 'keep'\r\n  [mcp_servers.'funplay-own'] # keep\r\n" +
                "  url = '" + Url + "' # keep\r\ntimeout = 123\r\n  [mcp_servers.funplay-own.headers]\r\nexample = 'keep'\r\n";
            File.WriteAllText(target.ConfigPath, before);
            Assert.IsTrue(Configured(target));
            var next = Url.Replace(":24312/", ":25144/");
            for (var i = 0; i < 2; ++i)
                FunplayMCPClientConfigPanel.WriteTomlConfiguration(target, "funplay-own", "funplay-own", next);
            Assert.AreEqual(before.Replace(Url, next), File.ReadAllText(target.ConfigPath));
            Assert.IsFalse(File.Exists(ide.ConfigPath));
            Assert.IsFalse(Configured(target));
        }

        [TestCase("command = 'local'")]
        [TestCase("enabled = false")]
        [TestCase("url = 'duplicate'")]
        [TestCase("[mcp_servers.\"funplay-own\"]")]
        [TestCase("note = '''multiline'''")]
        public void TraeCliKeepsAmbiguousDisabledAndLocalEntriesIntact(string extra)
        {
            var target = Editions().Single(t => t.Name == "TRAE CLI 2");
            Directory.CreateDirectory(Path.GetDirectoryName(target.ConfigPath));
            var original = "[mcp_servers.funplay-own]\nurl = '" + Url + "'\n" + extra + "\n";
            File.WriteAllText(target.ConfigPath, original);
            Assert.Throws<InvalidOperationException>(() =>
                FunplayMCPClientConfigPanel.WriteTomlConfiguration(target, "funplay-own", null, Url));
            Assert.AreEqual(original, File.ReadAllText(target.ConfigPath));
        }

        private FunplayMCPClientConfigPanel.MCPConfigTarget Target(bool jsonc = false) =>
            new FunplayMCPClientConfigPanel.MCPConfigTarget { Name = "test", ConfigPath = Path.Combine(sandbox, "mcp.json"), IsJsonc = jsonc };

        private static void Write(FunplayMCPClientConfigPanel.MCPConfigTarget target) =>
            FunplayMCPClientConfigPanel.WriteJsonConfiguration(target, "funplay-own", "funplay-own",
                new Dictionary<string, object> { ["url"] = Url });
    }
}
