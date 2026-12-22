// Copyright (C) Funplay. Licensed under MIT.

using System;
using System.Collections.Generic;
using System.Text;
using Funplay.Editor.Tools;
using Funplay.Editor.Settings;

namespace Funplay.Editor.MCP.Server
{
    /// <summary>
    /// Exports Funplay tool definitions to MCP tool schema format.
    /// </summary>
    internal class MCPToolExporter
    {
        private readonly ISettingsController _settings;

        public MCPToolExporter(ISettingsController settings)
        {
            _settings = settings;
        }

        internal bool IsLite => MCPToolExportPolicy.Parse(_settings?.MCPToolExportProfile) == MCPToolExportProfile.Lite;

        public List<Dictionary<string, object>> ExportTools() =>
            IsLite ? MCPLiteTools.PublicTools(this) : ExportTargetTools();

        // Approximation only; client framing and model-specific tokenizers differ.
        internal static int EstimateDefinitionTokens(List<Dictionary<string, object>> tools) =>
            tools == null || tools.Count == 0 ? 0 : (Encoding.UTF8.GetByteCount(SimpleJsonHelper.Serialize(tools)) + 3) / 4;

        private bool Allows(string name, MCPToolExportProfile profile) =>
            !(profile == MCPToolExportProfile.Lite && MCPLiteTools.IsWrapper(name)) &&
            MCPToolExportPolicy.IsToolAllowed(name, profile,
                _settings?.MCPCoreToolsConfigured ?? false, _settings?.MCPCoreTools,
                _settings?.MCPFullToolsConfigured ?? false, _settings?.MCPFullTools);

        // Resolve one tool without exporting the entire catalog on the pooled task/receipt paths.
        internal Dictionary<string, object> FindLiteTarget(string name)
        {
            if (!IsLite || string.IsNullOrWhiteSpace(name) || !Allows(name, MCPToolExportProfile.Lite) ||
                !ToolRegistry.IsEnabled(name)) return null;
            var method = ToolRegistry.GetMethod(name);
            var definition = ToolRegistry.ManualTools.TryGetValue(name, out var manual) ? manual.Definition :
                method != null ? ToolSchemaBuilder.BuildFromMethod(ToolRegistry.ToSnakeCase(method.Name), method) : null;
            return definition?.function?.name == name ? ExportDefinition(definition, MCPToolExportProfile.Lite) : null;
        }

        internal List<Dictionary<string, object>> ExportTargetTools()
        {
            var mcpTools = new List<Dictionary<string, object>>();
            var tools = ToolSchemaBuilder.BuildAll();
            var profile = MCPToolExportPolicy.Parse(_settings?.MCPToolExportProfile);

            tools.Sort((left, right) =>
            {
                var leftRank = MCPToolExportPolicy.GetSortRank(left.function.name, profile);
                var rightRank = MCPToolExportPolicy.GetSortRank(right.function.name, profile);
                var compareRank = leftRank.CompareTo(rightRank);
                return compareRank != 0
                    ? compareRank
                    : string.Compare(left.function.name, right.function.name, StringComparison.OrdinalIgnoreCase);
            });

            PluginDebugLogger.Log($"[Funplay MCP Server] Exporting tools with profile '{MCPToolExportPolicy.ToSettingValue(profile)}'");

            foreach (var tool in tools)
            {
                if (!Allows(tool.function.name, profile))
                    continue;
                if (profile == MCPToolExportProfile.Lite && ToolRegistry.ManualTools.TryGetValue(tool.function.name, out var manual)
                    && manual.Definition != tool) continue;
                mcpTools.Add(ExportDefinition(tool, profile));
            }

            return mcpTools;
        }

        private Dictionary<string, object> ExportDefinition(Funplay.Editor.Api.Models.ToolDefinition tool,
            MCPToolExportProfile profile)
        {
            var mcpTool = new Dictionary<string, object>
            {
                ["name"] = tool.function.name,
                ["description"] = MCPToolExportPolicy.BuildDescriptionPrefix(tool.function.name, profile) + tool.function.description,
                ["inputSchema"] = ConvertParametersToJsonSchema(tool.function.parameters)
            };
            var method = ToolRegistry.GetMethod(tool.function.name);
            if (method == null || ToolRegistry.HasManualOverride(tool.function.name) || !ToolRegistry.IsReadOnly(method))
            {
                var schema = (Dictionary<string, object>)mcpTool["inputSchema"];
                var properties = (Dictionary<string, object>)schema["properties"];
                properties[MCPProjectContext.ExpectedArgument] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Verified project:Editor identity guard; required for writes through legacy unscoped URLs. Read context from the intended Editor first."
                };
            }
            return mcpTool;
        }

        private Dictionary<string, object> ConvertParametersToJsonSchema(
            Funplay.Editor.Api.Models.ToolParametersDef parameters)
        {
            var properties = new Dictionary<string, object>();

            foreach (var prop in parameters.properties)
                properties[prop.Key] = ConvertProperty(prop.Value);

            var schema = new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = properties
            };

            if (parameters.required != null && parameters.required.Count > 0)
                schema["required"] = parameters.required;

            return schema;
        }

        private static Dictionary<string, object> ConvertProperty(Funplay.Editor.Api.Models.ToolPropertyDef prop)
        {
            var schema = new Dictionary<string, object> { ["type"] = prop.type };
            if (prop.description != null) schema["description"] = prop.description;
            if (prop.@enum != null && prop.@enum.Count > 0) schema["enum"] = prop.@enum;
            if (!string.IsNullOrEmpty(prop.@default)) schema["default"] = prop.@default;
            // Some clients reject the entire tool list if any array lacks typed items.
            // Older manual registrations only specified "array"; keep their string-based API.
            if (prop.type == "array")
                schema["items"] = string.IsNullOrEmpty(prop.items?.type)
                    ? new Dictionary<string, object> { ["type"] = "string" }
                    : ConvertProperty(prop.items);
            return schema;
        }
    }
}
