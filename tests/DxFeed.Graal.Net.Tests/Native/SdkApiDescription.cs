// <copyright file="SdkApiDescription.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Text.Json;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The machine-readable API description of the Graal Native SDK that the package is built against:
/// <c>Native/Data/dxfg-api.json</c>, written by <c>scripts/sdk_api_baseline.py</c>.
/// </summary>
internal sealed class SdkApiDescription
{
    private static readonly Lazy<SdkApiDescription> Instance = new(Load);

    private SdkApiDescription(JsonElement root)
    {
        SourceCommit = root.GetProperty("source_commit").GetString()!;
        SdkVersion = root.GetProperty("sdk_version").GetString()!;
        AdvancedRevision = root.GetProperty("advanced_revision").GetInt32();
        Features = root.GetProperty("features").EnumerateArray().Select(feature => feature.GetString()!).ToList();
        Functions = root.GetProperty("functions").EnumerateArray()
            .Select(function => new SdkFunction(
                function.GetProperty("name").GetString()!,
                function.GetProperty("tier").GetString()!,
                function.GetProperty("returns").GetString()!,
                function.GetProperty("parameters").EnumerateArray()
                    .Select(parameter => new SdkParameter(
                        parameter.GetProperty("type").GetString()!,
                        parameter.GetProperty("out").GetBoolean()))
                    .ToList()))
            .ToDictionary(function => function.Name, StringComparer.Ordinal);
        Types = root.GetProperty("types").EnumerateArray()
            .ToDictionary(type => type.GetProperty("name").GetString()!, type => type.Clone(), StringComparer.Ordinal);
    }

    /// <summary>Gets the description, read once.</summary>
    public static SdkApiDescription Current => Instance.Value;

    /// <summary>Gets the path of the description in the output directory of the tests.</summary>
    public static string FilePath =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Native", "Data", "dxfg-api.json");

    /// <summary>Gets the commit of the SDK repository the description is taken from.</summary>
    public string SourceCommit { get; }

    /// <summary>Gets the version of the SDK the description belongs to.</summary>
    public string SdkVersion { get; }

    /// <summary>Gets the advanced revision of the SDK.</summary>
    public int AdvancedRevision { get; }

    /// <summary>Gets the names of the features of the SDK.</summary>
    public IReadOnlyList<string> Features { get; }

    /// <summary>Gets the <c>dxfg_v4_*</c> functions and the deprecated functions the package still imports.</summary>
    public IReadOnlyDictionary<string, SdkFunction> Functions { get; }

    /// <summary>Gets the types: structs, enums, function pointers and aliases, as JSON.</summary>
    public IReadOnlyDictionary<string, JsonElement> Types { get; }

    private static SdkApiDescription Load()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
        return new SdkApiDescription(document.RootElement);
    }

    /// <summary>
    /// Follows the aliases (<c>typedef</c> of another named type) of a type name to the type they name.
    /// </summary>
    /// <param name="name">The name of a type.</param>
    /// <returns>The type, or <c>null</c> for a name the description does not define (a C type).</returns>
    public JsonElement? Resolve(string name)
    {
        while (Types.TryGetValue(name, out var type))
        {
            if (type.GetProperty("kind").GetString() != "alias")
            {
                return type;
            }

            name = type.GetProperty("type").GetString()!;
        }

        return null;
    }

    /// <summary>
    /// Gets the class of a C type as an argument, a return value or a field: its width and kind.
    /// </summary>
    /// <param name="cType">The C type, such as <c>const char *</c> or <c>dxfg_v4_event_clazz_t</c>.</param>
    /// <returns>The class.</returns>
    public NativeClass Classify(string cType)
    {
        var type = cType.Trim();
        if (type.Length > 0 && type[type.Length - 1] == '*')
        {
            return NativeClass.Pointer;
        }

        if (type.StartsWith("const ", StringComparison.Ordinal))
        {
            type = type.Substring("const ".Length).Trim();
        }

        switch (type)
        {
            case "void": return NativeClass.Void;
            case "int8_t" or "uint8_t" or "char": return NativeClass.Int8;
            case "int16_t" or "uint16_t": return NativeClass.Int16;
            case "int32_t" or "uint32_t" or "int" or "unsigned int": return NativeClass.Int32;
            case "int64_t" or "uint64_t": return NativeClass.Int64;
            case "float": return NativeClass.Float32;
            case "double": return NativeClass.Float64;
            case "size_t" or "intptr_t" or "uintptr_t": return NativeClass.Pointer;
        }

        var named = Resolve(type) ?? throw new InvalidOperationException($"Unknown C type: {cType}");
        return named.GetProperty("kind").GetString() switch
        {
            "enum" => NativeClass.Int32,
            "function_pointer" => NativeClass.Pointer,
            "struct" => NativeClass.Struct(named.GetProperty("name").GetString()!),
            var kind => throw new InvalidOperationException($"Unknown kind {kind} of the C type {cType}"),
        };
    }
}

/// <summary>A function of the SDK.</summary>
internal sealed class SdkFunction
{
    public SdkFunction(string name, string tier, string returns, IReadOnlyList<SdkParameter> parameters)
    {
        Name = name;
        Tier = tier;
        Returns = returns;
        Parameters = parameters;
    }

    public string Name { get; }

    /// <summary>Gets the tier: <c>stable</c> or <c>experimental</c>.</summary>
    public string Tier { get; }

    public string Returns { get; }

    public IReadOnlyList<SdkParameter> Parameters { get; }

    public override string ToString() =>
        $"{Returns} {Name}({string.Join(", ", Parameters.Select(parameter => parameter.ToString()))})";
}

/// <summary>A parameter of a function of the SDK.</summary>
internal sealed class SdkParameter
{
    public SdkParameter(string type, bool isOut)
    {
        Type = type;
        IsOut = isOut;
    }

    public string Type { get; }

    /// <summary>Gets a value indicating whether the function writes its result through the parameter.</summary>
    public bool IsOut { get; }

    public override string ToString() => IsOut ? $"out {Type}" : Type;
}

/// <summary>
/// The class of a native value: what a caller and a callee must agree on. Pointers of all types are one class,
/// scalars are compared by width and by integer versus floating point, a struct passed by value by its name.
/// </summary>
internal sealed class NativeClass : IEquatable<NativeClass>
{
    public static readonly NativeClass Void = new("void");
    public static readonly NativeClass Int8 = new("int8");
    public static readonly NativeClass Int16 = new("int16");
    public static readonly NativeClass Int32 = new("int32");
    public static readonly NativeClass Int64 = new("int64");
    public static readonly NativeClass Float32 = new("float");
    public static readonly NativeClass Float64 = new("double");
    public static readonly NativeClass Pointer = new("pointer");

    private readonly string _name;

    private NativeClass(string name) => _name = name;

    /// <summary>Gets a value indicating whether it is a struct passed by value.</summary>
    public bool IsStruct => _name.StartsWith("struct ", StringComparison.Ordinal);

    /// <summary>Gets a value indicating whether it is a floating-point scalar.</summary>
    public bool IsFloatingPoint => this == Float32 || this == Float64;

    public static NativeClass Struct(string name) => new($"struct {name}");

    public bool Equals(NativeClass? other) => other != null && _name == other._name;

    public override bool Equals(object? obj) => Equals(obj as NativeClass);

    public override int GetHashCode() => _name.GetHashCode();

    public override string ToString() => _name;
}
