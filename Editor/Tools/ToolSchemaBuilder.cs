// Copyright (C) Funplay. Licensed under MIT.
using System;
using System.Collections.Generic;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;
using System.Reflection;
using Funplay.Editor.Api.Models;

namespace Funplay.Editor.Tools
{
    /// <summary>
    /// Builds LLM tool definitions from reflected method metadata.
    /// Generates JSON Schema for parameters using [ToolParam] attributes.
    /// </summary>
    internal static class ToolSchemaBuilder
    {
        public static List<ToolDefinition> BuildAll()
        {
            var definitions = new List<ToolDefinition>();

            // Add reflection-discovered tools (skip disabled ones)
            foreach (var kvp in ToolRegistry.MethodCache)
            {
                if (!ToolRegistry.IsEnabled(kvp.Key))
                    continue;

                var def = BuildFromMethod(kvp.Key, kvp.Value);
                if (def != null)
                    definitions.Add(def);
            }

            // Add manually registered tools (skip disabled ones)
            foreach (var kvp in ToolRegistry.ManualTools)
            {
                if (!ToolRegistry.IsEnabled(kvp.Key))
                    continue;

                definitions.Add(kvp.Value.Definition);
            }

            return definitions;
        }

        public static ToolDefinition BuildFromMethod(string functionName, MethodInfo method)
        {
            var description = GetMethodDescription(method);
            var parameters = BuildParametersSchema(method);

            return new ToolDefinition
            {
                type = "function",
                function = new ToolFunctionDef
                {
                    name = functionName,
                    description = description,
                    parameters = parameters
                }
            };
        }

        private static string GetMethodDescription(MethodInfo method)
        {
            // Check for DescriptionAttribute first
            var descAttr = method.GetCustomAttribute<DescriptionAttribute>();
            if (descAttr != null)
                return descAttr.Description;

            // Generate from method name
            var name = method.Name;
            var provider = method.DeclaringType?.GetCustomAttribute<ToolProviderAttribute>();
            var category = provider?.Category ?? "";

            return $"{(string.IsNullOrEmpty(category) ? "" : category + ": ")}{InsertSpaces(name)}";
        }

        private static ToolParametersDef BuildParametersSchema(MethodInfo method)
        {
            var schema = new ToolParametersDef();

            var parameters = method.GetParameters();
            foreach (var param in parameters)
            {
                var toolParamAttr = param.GetCustomAttribute<ToolParamAttribute>();

                var propDef = BuildProperty(param.ParameterType);
                propDef.description = toolParamAttr?.Description ?? InsertSpaces(param.Name);

                var snakeName = ToolRegistry.ToSnakeCase(param.Name);
                schema.properties[snakeName] = propDef;

                // Determine if required
                bool isRequired = toolParamAttr?.Required ?? !param.HasDefaultValue;
                if (isRequired)
                {
                    schema.required.Add(snakeName);
                }
            }

            return schema;
        }

        private static ToolPropertyDef BuildProperty(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            var element = CollectionElementType(type);
            if (element != null)
                return new ToolPropertyDef { type = "array", items = BuildProperty(element) };
            return new ToolPropertyDef
            {
                type = ScalarSchemaType(type),
                @enum = type.IsEnum ? new List<string>(Enum.GetNames(type)) : null
            };
        }

        internal static Type CollectionElementType(Type type)
        {
            if (type.IsArray) return type.GetElementType();
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0] : null;
        }

        internal static string ScalarSchemaType(Type type)
        {
            if (type == typeof(string)) return "string";
            if (type.IsEnum) return "string";
            if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) ||
                type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte))
                return "integer";
            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal)) return "number";
            if (type == typeof(bool)) return "boolean";

            return "string"; // Default: treat as string (will be parsed by the function)
        }

        private static string InsertSpaces(string pascalCase)
        {
            if (string.IsNullOrEmpty(pascalCase)) return pascalCase;

            var result = new System.Text.StringBuilder();
            for (int i = 0; i < pascalCase.Length; i++)
            {
                if (i > 0 && char.IsUpper(pascalCase[i]) && char.IsLower(pascalCase[i - 1]))
                    result.Append(' ');
                result.Append(pascalCase[i]);
            }
            return result.ToString();
        }
    }
}
