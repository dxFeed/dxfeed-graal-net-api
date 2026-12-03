// <copyright file="JsonSchemaValidator.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// A validator for the small subset of JSON Schema that <c>nettest-summary.schema.json</c> uses: <c>type</c> (one
/// name or a list), <c>required</c>, <c>enum</c>, <c>const</c>, <c>minimum</c>, <c>maximum</c>, <c>minLength</c>,
/// <c>items</c>, <c>properties</c> and <c>additionalProperties</c> as a boolean. Any other keyword that carries a
/// constraint is an error, so that a schema that outgrows the subset does not pass unnoticed.
/// </summary>
internal static class JsonSchemaValidator
{
    private static readonly HashSet<string> Annotations = new() { "$schema", "$id", "title", "description" };

    private static readonly HashSet<string> Constraints = new()
    {
        "type", "required", "enum", "const", "minimum", "maximum", "minLength", "items", "properties",
        "additionalProperties",
    };

    /// <summary>
    /// Validates an instance against a schema.
    /// </summary>
    /// <returns>The violations, each with the path of the value; empty when the instance is valid.</returns>
    public static IReadOnlyList<string> Validate(JsonElement schema, JsonElement instance)
    {
        var errors = new List<string>();
        Check(schema, instance, "$", errors);
        return errors;
    }

    private static void Check(JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        foreach (var keyword in schema.EnumerateObject())
        {
            if (!Annotations.Contains(keyword.Name) && !Constraints.Contains(keyword.Name))
            {
                errors.Add($"{path}: the keyword '{keyword.Name}' is not supported by this validator");
            }
        }

        if (schema.TryGetProperty("type", out var type) && !TypeMatches(type, value))
        {
            errors.Add($"{path}: the type is {value.ValueKind}, expected {type}");
            return;
        }

        if (schema.TryGetProperty("enum", out var allowed) &&
            !allowed.EnumerateArray().Any(item => Same(item, value)))
        {
            errors.Add($"{path}: {value} is not one of {allowed}");
        }

        if (schema.TryGetProperty("const", out var constant) && !Same(constant, value))
        {
            errors.Add($"{path}: {value} is not {constant}");
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            if (schema.TryGetProperty("minimum", out var minimum) && value.GetDouble() < minimum.GetDouble())
            {
                errors.Add($"{path}: {value} is below {minimum}");
            }

            if (schema.TryGetProperty("maximum", out var maximum) && value.GetDouble() > maximum.GetDouble())
            {
                errors.Add($"{path}: {value} is above {maximum}");
            }
        }

        if (value.ValueKind == JsonValueKind.String && schema.TryGetProperty("minLength", out var minLength) &&
            value.GetString()!.Length < minLength.GetInt32())
        {
            errors.Add($"{path}: the string is shorter than {minLength}");
        }

        if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items))
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                Check(items, item, $"{path}[{index++}]", errors);
            }
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            CheckObject(schema, value, path, errors);
        }
    }

    private static void CheckObject(JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        if (schema.TryGetProperty("required", out var required))
        {
            foreach (var name in required.EnumerateArray())
            {
                if (!value.TryGetProperty(name.GetString()!, out _))
                {
                    errors.Add($"{path}: the required property '{name.GetString()}' is missing");
                }
            }
        }

        var hasProperties = schema.TryGetProperty("properties", out var properties);
        var closed = schema.TryGetProperty("additionalProperties", out var additional) &&
                     additional.ValueKind == JsonValueKind.False;
        foreach (var member in value.EnumerateObject())
        {
            if (hasProperties && properties.TryGetProperty(member.Name, out var memberSchema))
            {
                Check(memberSchema, member.Value, $"{path}.{member.Name}", errors);
            }
            else if (closed)
            {
                errors.Add($"{path}: the property '{member.Name}' is not allowed");
            }
        }
    }

    private static bool TypeMatches(JsonElement type, JsonElement value) =>
        type.ValueKind == JsonValueKind.Array
            ? type.EnumerateArray().Any(name => TypeMatches(name, value))
            : type.GetString() switch
            {
                "object" => value.ValueKind == JsonValueKind.Object,
                "array" => value.ValueKind == JsonValueKind.Array,
                "string" => value.ValueKind == JsonValueKind.String,
                "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "null" => value.ValueKind == JsonValueKind.Null,
                "number" => value.ValueKind == JsonValueKind.Number,
                "integer" => value.ValueKind == JsonValueKind.Number && IsIntegral(value),
                var other => throw new NotSupportedException($"The type '{other}' is not supported."),
            };

    private static bool IsIntegral(JsonElement number) =>
        number.TryGetInt64(out _) || Math.Abs(number.GetDouble() % 1) < double.Epsilon;

    private static bool Same(JsonElement expected, JsonElement actual)
    {
        if (expected.ValueKind != actual.ValueKind &&
            !(expected.ValueKind is JsonValueKind.True or JsonValueKind.False &&
              actual.ValueKind is JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        return expected.ValueKind switch
        {
            JsonValueKind.Number => expected.GetDouble() == actual.GetDouble(),
            JsonValueKind.String => expected.GetString() == actual.GetString(),
            JsonValueKind.True or JsonValueKind.False => expected.ValueKind == actual.ValueKind,
            JsonValueKind.Null => true,
            _ => expected.GetRawText() == actual.GetRawText(),
        };
    }
}

#endif
