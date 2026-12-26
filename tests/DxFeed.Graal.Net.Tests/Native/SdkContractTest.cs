// <copyright file="SdkContractTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Native;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Ipf;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the native imports, the callbacks and the event structs of the package against the API description of
/// the Graal Native SDK in <c>Native/Data/dxfg-api.json</c>, so that a bump of the SDK that changes a function
/// fails here instead of at the first call. Regenerate the file with <c>scripts/sdk_api_baseline.py</c> on every
/// bump of the <c>DxFeed.Graal.Native</c> package.
/// </summary>
[TestFixture]
public class SdkContractTest
{
    /// <summary>
    /// The imported functions of the <c>experimental</c> tier. A new one needs a decision on its gate
    /// (<see cref="FeatureNative.RequireExperimental"/>) before it joins this list.
    /// </summary>
    private static readonly string[] ImportedExperimental =
    {
        // Connection errors.
        "dxfg_v4_ConnectionError_release",
        "dxfg_v4_DXEndpoint_getLastConnectionError",
        // Event queue.
        "dxfg_v4_EventQueue_setReadySignal",
        // Message connectors.
        "dxfg_v4_DXEndpoint_addMessageConnectorListener",
        "dxfg_v4_DXEndpoint_removeMessageConnectorListener",
        "dxfg_v4_MessageConnectorListener_new",
        "dxfg_v4_MessageConnector_getLastError",
        // Tape writer.
        "dxfg_v4_qtp_find_record",
        "dxfg_v4_qtp_get_field_count",
        "dxfg_v4_qtp_get_field_name",
        "dxfg_v4_qtp_get_field_serial_type",
        "dxfg_v4_qtp_get_qd_version",
        "dxfg_v4_qtp_get_record_count",
        "dxfg_v4_qtp_get_record_name",
        "dxfg_v4_qtp_is_available",
        "dxfg_v4_qtp_writer_begin_record",
        "dxfg_v4_qtp_writer_close",
        "dxfg_v4_qtp_writer_end_batch",
        "dxfg_v4_qtp_writer_end_record",
        "dxfg_v4_qtp_writer_find_field",
        "dxfg_v4_qtp_writer_find_fields",
        "dxfg_v4_qtp_writer_get_error",
        "dxfg_v4_qtp_writer_open",
        "dxfg_v4_qtp_writer_release",
        "dxfg_v4_qtp_writer_set_double",
        "dxfg_v4_qtp_writer_set_int",
        "dxfg_v4_qtp_writer_set_long",
        "dxfg_v4_qtp_writer_set_string",
        "dxfg_v4_qtp_writer_set_wide_decimal",
        "dxfg_v4_qtp_writer_write_batch",
    };

    /// <summary>
    /// The features of the SDK that the package does not check, because it does not use them.
    /// </summary>
    private static readonly string[] UncheckedFeatures =
    {
        "feed_filter",
        "ipf_read_promise",
        "ipf_symbol_filter",
        "message_connector_control",
        "orcs_request_timeouts",
        "time_series_tx_model_event_peek",
    };

    /// <summary>
    /// The functions of the Graal isolate API (<c>graal_isolate.h</c>), which native-image generates and the API
    /// description leaves out.
    /// </summary>
    private static readonly Dictionary<string, SdkFunction> GraalFunctions = new SdkFunction[]
    {
        new("graal_create_isolate", "stable", "int", new SdkParameter[]
        {
            new("graal_create_isolate_params_t *", false),
            new("graal_isolate_t **", true),
            new("graal_isolatethread_t **", true),
        }),
        new("graal_attach_thread", "stable", "int", new SdkParameter[]
        {
            new("graal_isolate_t *", false),
            new("graal_isolatethread_t **", true),
        }),
        new("graal_get_current_thread", "stable", "graal_isolatethread_t *", new SdkParameter[]
        {
            new("graal_isolate_t *", false),
        }),
        new("graal_detach_thread", "stable", "int", new SdkParameter[]
        {
            new("graal_isolatethread_t *", false),
        }),
    }.ToDictionary(function => function.Name, StringComparer.Ordinal);

    /// <summary>
    /// The callbacks that an import takes as an untyped <see cref="Delegate"/>, by entry point.
    /// </summary>
    private static readonly Dictionary<string, Type> UntypedCallbacks = new(StringComparer.Ordinal)
    {
        ["dxfg_v4_Object_finalize"] = NestedType(typeof(JavaHandle), "OnFinalizeDelegateType"),
        ["dxfg_v4_PropertyChangeListener_new"] =
            NestedType(typeof(StateChangeListenerHandle), "OnStateChangesDelegateType"),
        ["dxfg_v4_InstrumentProfileUpdateListener_new"] =
            NestedType(typeof(InstrumentProfileUpdateListenerHandle), "OnUpdateDelegateType"),
    };

    /// <summary>
    /// The mirrors of the event structs whose name is not the name of the event code with <c>Native</c>.
    /// </summary>
    private static readonly Dictionary<EventCodeNative, string> EventStructMirrors = new()
    {
        // dxfg_daily_candle_t is dxfg_candle_t in a struct of its own.
        [EventCodeNative.DailyCandle] = "CandleNative",
    };

    /// <summary>
    /// The system libraries imported by <c>ThreadExitManager</c> and <c>IsolateThread</c>, which the contract leaves out.
    /// </summary>
    private static readonly string[] SystemLibraries =
    {
        "kernel32.dll",
        "libSystem.dylib",
        "libcoreclr.so",
        "libpthread.so",
        "libpthread.so.0",
        "__Internal",
    };

    private static SdkApiDescription Sdk => SdkApiDescription.Current;

    [Test]
    public void TheDescriptionIsTheOneOfTheLoadedLibrary() =>
        Assert.That(Sdk.SdkVersion, Is.EqualTo(SdkVersion.Get()),
            $"Regenerate {SdkApiDescription.FilePath} with scripts/sdk_api_baseline.py for the SDK in use");

    [Test]
    public void EveryImportIsFromTheSdkOrASystemLibrary()
    {
        var others = NativeImports.All
            .Select(import => (Import: import, Library: import.GetCustomAttribute<DllImportAttribute>()!.Value))
            .Where(pair => pair.Library != ImportInfo.DllName && !SystemLibraries.Contains(pair.Library))
            .Select(pair => $"{NativeImports.Describe(pair.Import)}: {pair.Library}")
            .ToList();

        Assert.That(others, Is.Empty, "Imports from a library that the contract test does not know");
    }

    [Test]
    public void EveryImportIsInTheSdk()
    {
        var missing = NativeImports.FromSdk
            .Where(import => Find(NativeImports.EntryPoint(import)) == null)
            .Select(import => $"{NativeImports.Describe(import)}: {NativeImports.EntryPoint(import)}")
            .ToList();

        Assert.That(missing, Is.Empty, $"Not in the Graal Native SDK {Sdk.SdkVersion}");
    }

    [Test]
    public void EveryImportHasTheSignatureOfTheSdk()
    {
        var mismatches = new List<string>();
        foreach (var import in NativeImports.FromSdk)
        {
            var function = Find(NativeImports.EntryPoint(import));
            if (function == null)
            {
                continue;
            }

            var problems = Compare(import, function).ToList();
            if (problems.Count > 0)
            {
                mismatches.Add($"{NativeImports.Describe(import)}: {string.Join("; ", problems)}; the SDK has {function}");
            }
        }

        Assert.That(mismatches, Is.Empty, $"Imports that differ from the Graal Native SDK {Sdk.SdkVersion}");
    }

    [Test]
    public void EveryCallbackHasTheSignatureOfItsFunctionPointer()
    {
        var mismatches = new List<string>();
        foreach (var (callback, typedef) in Callbacks())
        {
            var problems = CompareCallback(callback, typedef).ToList();
            if (problems.Count > 0)
            {
                mismatches.Add($"{callback.FullName!.Replace('+', '.')} as {typedef}: {string.Join("; ", problems)}");
            }
        }

        Assert.That(mismatches, Is.Empty, $"Callbacks that differ from the Graal Native SDK {Sdk.SdkVersion}");
    }

    [Test]
    public void EveryCallbackIsChecked()
    {
        var checkedCallbacks = new HashSet<Type>(Callbacks().Select(callback => callback.Callback));
        var notChecked = typeof(FeatureNative).Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<UnmanagedFunctionPointerAttribute>() != null)
            .Where(type => !checkedCallbacks.Contains(type))
            .Select(type => type.FullName)
            .ToList();

        Assert.That(notChecked, Is.Empty, "No import passes these callbacks as a function pointer of the SDK");
    }

    [Test]
    public void TheImportedExperimentalFunctionsAreKnown()
    {
        var imported = NativeImports.FromSdk
            .Select(NativeImports.EntryPoint)
            .Where(entryPoint => Find(entryPoint)?.Tier == "experimental")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(entryPoint => entryPoint, StringComparer.Ordinal);

        Assert.That(imported, Is.EqualTo(ImportedExperimental.OrderBy(entryPoint => entryPoint, StringComparer.Ordinal)),
            "An import of the experimental tier needs a decision on its gate (FeatureNative.RequireExperimental)");
    }

    [Test]
    public void NoImportIsADeprecatedTapeFunction()
    {
        var tape = NativeImports.FromSdk
            .Select(NativeImports.EntryPoint)
            .Where(entryPoint => entryPoint.StartsWith("dxfg_v4_tape_", StringComparison.Ordinal))
            .ToList();

        Assert.That(tape, Is.Empty, "The SDK removes the dxfg_v4_tape_ functions: use their dxfg_v4_qtp_ twins");
    }

    [Test]
    public void TheFeaturesAreTheOnesOfTheSdk()
    {
        var checkedFeatures = typeof(FeatureNative)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!);

        Assert.Multiple(() =>
        {
            Assert.That(checkedFeatures.Concat(UncheckedFeatures), Is.EquivalentTo(Sdk.Features),
                "The FeatureNative constants and UncheckedFeatures together are the features of the SDK");
            Assert.That(Sdk.AdvancedRevision, Is.EqualTo(FeatureNative.AdvancedRevision),
                "FeatureNative.AdvancedRevision is the advanced revision of the SDK");
        });
    }

    [Test]
    public void TheEventCodesAreTheOnesOfTheSdk()
    {
        var sdk = Enumerators("dxfg_event_clazz_t")
            .ToDictionary(enumerator => enumerator.Name, enumerator => enumerator.Value);
        var managed = EventCodes()
            .ToDictionary(code => EventClazzName(code), code => (int)code);

        Assert.That(managed, Is.EquivalentTo(sdk));
    }

    [Test]
    public void EveryEventStructHasTheLayoutOfTheSdk()
    {
        var mismatches = new List<string>();
        foreach (var code in EventCodes())
        {
            var cStruct = EventStructName(code);
            var mirror = EventStructMirror(code, out var mirrorName);
            if (mirror == null)
            {
                mismatches.Add($"{code}: no struct {mirrorName}");
                continue;
            }

            var layout = mirror.StructLayoutAttribute;
            if (layout == null || layout.Value != LayoutKind.Sequential || layout.Size != 0
                || (layout.Pack != 0 && layout.Pack < IntPtr.Size))
            {
                mismatches.Add($"{mirror.Name}: the layout is not sequential with the natural alignment");
                continue;
            }

            var cLayout = new List<Leaf>();
            var cSize = LayOutC(cStruct, 0, cLayout).Size;
            var managedLayout = new List<Leaf>();
            var managedSize = LayOutManaged(mirror, 0, managedLayout).Size;
            var runtimeSize = (int)typeof(SdkContractTest)
                .GetMethod(nameof(RuntimeSizeOf), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(mirror)
                .Invoke(null, null)!;
            if (runtimeSize != managedSize)
            {
                mismatches.Add($"{mirror.Name}: the model of its layout says {managedSize} bytes, the runtime "
                               + $"{runtimeSize}; fix LayOutManaged");
            }
            else if (!cLayout.SequenceEqual(managedLayout) || cSize != managedSize)
            {
                mismatches.Add($"{mirror.Name} ({managedSize} bytes: {string.Join(", ", managedLayout)}) differs from "
                               + $"{cStruct} ({cSize} bytes: {string.Join(", ", cLayout)})");
            }
        }

        Assert.That(mismatches, Is.Empty, "Event structs that differ from the Graal Native SDK");
    }

    /// <summary>
    /// The fields of every event struct have the names of the fields of the SDK, nested structs flattened. The layout
    /// test does not see two fields of the same type that trade places: a mapper then writes each value to the other
    /// field, and its round trip still passes.
    /// </summary>
    [TestCaseSource(nameof(EventCodes))]
    public void TheEventStructHasTheFieldNamesOfTheSdk(EventCodeNative code)
    {
        var mirror = EventStructMirror(code, out var mirrorName);
        Assert.That(mirror, Is.Not.Null, $"No struct {mirrorName}");

        var cNames = new List<string>();
        NameFieldsC(EventStructName(code), cNames);
        var managedNames = new List<string>();
        NameFieldsManaged(mirror!, managedNames);

        Assert.That(managedNames, Is.EqualTo(cNames), $"The fields of {mirrorName} and {EventStructName(code)}");
    }

    private static EventCodeNative[] EventCodes() =>
#if NET5_0_OR_GREATER
        Enum.GetValues<EventCodeNative>();
#else
        (EventCodeNative[])Enum.GetValues(typeof(EventCodeNative));
#endif

    private static SdkFunction? Find(string entryPoint) =>
        GraalFunctions.TryGetValue(entryPoint, out var graal) ? graal
        : Sdk.Functions.TryGetValue(entryPoint, out var function) ? function
        : null;

    private static IEnumerable<string> Compare(MethodInfo import, SdkFunction function)
    {
        var parameters = import.GetParameters();
        if (parameters.Length != function.Parameters.Count)
        {
            yield return $"{parameters.Length} parameters instead of {function.Parameters.Count}";
            yield break;
        }

        var charSet = import.GetCustomAttribute<DllImportAttribute>()!.CharSet;
        for (var i = 0; i < parameters.Length; ++i)
        {
            var parameter = parameters[i];
            var sdk = function.Parameters[i];
            var managed = Classify(parameter.ParameterType, parameter, charSet);
            var expected = Sdk.Classify(sdk.Type);
            if (!managed.Class.Equals(expected))
            {
                yield return $"parameter {parameter.Name} is {managed.Class} ({parameter.ParameterType.Name}) "
                             + $"instead of {expected} ({sdk.Type})";
            }
            else if (sdk.IsOut && !managed.CanWrite)
            {
                yield return $"parameter {parameter.Name} is not out or ref, but the SDK writes to {sdk.Type}";
            }
            else if (!sdk.IsOut && managed.IsOut)
            {
                yield return $"parameter {parameter.Name} is out, but the SDK only reads {sdk.Type}";
            }
            else if (ComparePointee(parameter, sdk.Type, charSet) is { } problem)
            {
                yield return problem;
            }
        }

        var returns = Classify(import.ReturnType, import.ReturnParameter, charSet).Class;
        if (!returns.Equals(Sdk.Classify(function.Returns)))
        {
            yield return $"returns {returns} ({import.ReturnType.Name}) instead of {Sdk.Classify(function.Returns)}";
        }

        if (function.Name.StartsWith("dxfg_v4_", StringComparison.Ordinal) && returns != NativeClass.Int32)
        {
            yield return "a dxfg_v4_ function returns the int32_t status";
        }
    }

    /// <summary>
    /// Compares what a ref, out or typed pointer parameter points to with the pointee of the SDK pointer when that
    /// pointee is a scalar or a pointer: <c>out long</c> for <c>int32_t *</c> writes past the value. Untyped
    /// pointers (<c>nint</c>, <c>void *</c>) and pointers to structs are not compared.
    /// </summary>
    private static string? ComparePointee(ParameterInfo parameter, string sdkType, CharSet charSet)
    {
        var type = parameter.ParameterType;
        var element = type.IsByRef || type.IsPointer ? type.GetElementType() : null;
        if (element == null || element == typeof(void) || parameter.GetCustomAttribute<MarshalAsAttribute>() != null)
        {
            return null;
        }

        var pointee = sdkType.Trim();
        pointee = pointee.Substring(0, pointee.Length - 1).Trim();
        if (pointee.StartsWith("const ", StringComparison.Ordinal))
        {
            pointee = pointee.Substring("const ".Length).Trim();
        }

        if (pointee == "void" || pointee == "char"
            || (pointee.Length > 0 && pointee[pointee.Length - 1] != '*' && IsOpaqueOrStruct(pointee)))
        {
            // void * is untyped; char * is a string, whatever the managed side reads it as.
            return null;
        }

        var expected = Sdk.Classify(pointee);
        var managed = ClassifyValue(element, charSet);
        return managed.Equals(expected)
            ? null
            : $"parameter {parameter.Name} points to {managed} ({element.Name}) instead of {expected} ({pointee})";
    }

    /// <summary>
    /// Gets a value indicating whether a C type name is a struct or a type the description does not define (an
    /// opaque handle such as <c>graal_isolate_t</c>).
    /// </summary>
    private static bool IsOpaqueOrStruct(string name)
    {
        switch (name)
        {
            case "int8_t" or "uint8_t" or "int16_t" or "uint16_t" or "int32_t" or "uint32_t" or "int" or "unsigned int"
                or "int64_t" or "uint64_t" or "float" or "double" or "size_t" or "intptr_t" or "uintptr_t":
                return false;
        }

        var resolved = Sdk.Resolve(name);
        return resolved == null || resolved.Value.GetProperty("kind").GetString() == "struct";
    }

    /// <summary>
    /// Gets the callback delegates that the imports pass to the SDK, with the function pointer typedef of the SDK
    /// parameter each one is passed as.
    /// </summary>
    private static IEnumerable<(Type Callback, string Typedef)> Callbacks() =>
        NativeImports.FromSdk
            .Select(import => (Import: import, Function: Find(NativeImports.EntryPoint(import))))
            .Where(pair => pair.Function != null && pair.Function.Parameters.Count == pair.Import.GetParameters().Length)
            .SelectMany(pair => pair.Import.GetParameters().Zip(pair.Function!.Parameters, (managed, sdk) => (managed, sdk)))
            .Where(pair => typeof(Delegate).IsAssignableFrom(pair.managed.ParameterType))
            .Select(pair => (CallbackType(pair.managed), pair.sdk.Type))
            .Distinct();

    private static Type CallbackType(ParameterInfo parameter)
    {
        if (parameter.ParameterType != typeof(Delegate))
        {
            return parameter.ParameterType;
        }

        var entryPoint = NativeImports.EntryPoint((MethodInfo)parameter.Member);
        return UntypedCallbacks.TryGetValue(entryPoint, out var callback)
            ? callback
            : throw new InvalidOperationException(
                $"{entryPoint} takes an untyped Delegate {parameter.Name}: add its delegate type to UntypedCallbacks");
    }

    private static Type NestedType(Type type, string name) =>
        type.GetNestedType(name, BindingFlags.NonPublic) ?? throw new InvalidOperationException($"No {type}.{name}");

    private static IEnumerable<string> CompareCallback(Type callback, string typedef)
    {
        var pointer = Sdk.Resolve(typedef);
        if (pointer?.GetProperty("kind").GetString() != "function_pointer")
        {
            yield return $"{typedef} is not a function pointer";
            yield break;
        }

        var sdkParameters = pointer.Value.GetProperty("parameters").EnumerateArray()
            .Select(parameter => parameter.GetString()!)
            .ToList();
        var invoke = callback.GetMethod("Invoke")!;
        var parameters = invoke.GetParameters();
        if (parameters.Length != sdkParameters.Count)
        {
            yield return $"{parameters.Length} parameters instead of {sdkParameters.Count}";
            yield break;
        }

        for (var i = 0; i < parameters.Length; ++i)
        {
            var managed = Classify(parameters[i].ParameterType, parameters[i], CharSet.Ansi).Class;
            var expected = Sdk.Classify(sdkParameters[i]);
            if (!managed.Equals(expected))
            {
                yield return $"parameter {parameters[i].Name} is {managed} ({parameters[i].ParameterType.Name}) "
                             + $"instead of {expected} ({sdkParameters[i]})";
            }
        }

        var returns = Classify(invoke.ReturnType, invoke.ReturnParameter, CharSet.Ansi).Class;
        var sdkReturns = Sdk.Classify(pointer.Value.GetProperty("returns").GetString()!);
        if (!returns.Equals(sdkReturns))
        {
            yield return $"returns {returns} instead of {sdkReturns}";
        }
    }

    /// <summary>
    /// Gets the class of a managed parameter or return value as the marshaller passes it to native code.
    /// </summary>
    private static Managed Classify(Type type, ParameterInfo parameter, CharSet charSet)
    {
        if (type.IsByRef)
        {
            // out: [Out] without [In]; ref: neither; in: [In].
            return new Managed(NativeClass.Pointer, CanWrite: !parameter.IsIn, IsOut: parameter.IsOut && !parameter.IsIn);
        }

        var marshalAs = parameter.GetCustomAttribute<MarshalAsAttribute>();
        if (marshalAs != null)
        {
            switch (marshalAs.Value)
            {
                case UnmanagedType.I1 or UnmanagedType.U1:
                    return new Managed(NativeClass.Int8);
                case UnmanagedType.I2 or UnmanagedType.U2:
                    return new Managed(NativeClass.Int16);
                case UnmanagedType.I4 or UnmanagedType.U4 or UnmanagedType.Bool:
                    return new Managed(NativeClass.Int32);
                case UnmanagedType.I8 or UnmanagedType.U8:
                    return new Managed(NativeClass.Int64);
                case UnmanagedType.R4:
                    return new Managed(NativeClass.Float32);
                case UnmanagedType.R8:
                    return new Managed(NativeClass.Float64);
                default:
                    // A string, an array, a custom marshaller (StringMarshaler, SymbolMarshaler, ...): a pointer.
                    return new Managed(NativeClass.Pointer, CanWrite: true);
            }
        }

        return new Managed(ClassifyValue(type, charSet), CanWrite: type.IsPointer);
    }

    private static NativeClass ClassifyValue(Type type, CharSet charSet)
    {
        if (type == typeof(void))
        {
            return NativeClass.Void;
        }

        if (type.IsPointer || type == typeof(IntPtr) || type == typeof(UIntPtr) || type == typeof(GCHandle)
            || typeof(SafeHandle).IsAssignableFrom(type) || typeof(Delegate).IsAssignableFrom(type)
            || type == typeof(string) || type == typeof(StringBuilder) || type.IsArray)
        {
            return NativeClass.Pointer;
        }

        if (type.IsEnum)
        {
            type = Enum.GetUnderlyingType(type);
        }

        if (type == typeof(sbyte) || type == typeof(byte))
        {
            return NativeClass.Int8;
        }

        if (type == typeof(short) || type == typeof(ushort))
        {
            return NativeClass.Int16;
        }

        if (type == typeof(char))
        {
            return charSet == CharSet.Unicode ? NativeClass.Int16 : NativeClass.Int8;
        }

        if (type == typeof(int) || type == typeof(uint) || type == typeof(bool))
        {
            // bool is marshalled as the 4-byte Win32 BOOL unless MarshalAs says otherwise.
            return NativeClass.Int32;
        }

        if (type == typeof(long) || type == typeof(ulong))
        {
            return NativeClass.Int64;
        }

        if (type == typeof(float))
        {
            return NativeClass.Float32;
        }

        if (type == typeof(double))
        {
            return NativeClass.Float64;
        }

        // A struct that wraps one pointer (StringNative, a handle) is passed as the pointer.
        if (type.IsValueType)
        {
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fields.Length == 1 && ClassifyValue(fields[0].FieldType, charSet) == NativeClass.Pointer)
            {
                return NativeClass.Pointer;
            }

            return NativeClass.Struct(type.Name);
        }

        return NativeClass.Pointer;
    }

    private static IEnumerable<(string Name, int Value)> Enumerators(string enumName) =>
        Sdk.Resolve(enumName)!.Value.GetProperty("enumerators").EnumerateArray()
            .Select(enumerator => (enumerator.GetProperty("name").GetString()!,
                enumerator.GetProperty("value").GetInt32()));

    /// <summary>
    /// Gets the name of the enumerator of <c>dxfg_event_clazz_t</c> for an event code: <c>TradeETH</c> is
    /// <c>DXFG_EVENT_TRADE_ETH</c>.
    /// </summary>
    private static string EventClazzName(EventCodeNative code) =>
        "DXFG_EVENT_" + Regex.Replace(code.ToString(), "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", "_")
            .ToUpperInvariant();

    /// <summary>
    /// Gets the name of the C struct of an event code: <c>dxfg_trade_eth_t</c> for <c>TradeETH</c>.
    /// </summary>
    private static string EventStructName(EventCodeNative code) =>
        $"dxfg_{EventClazzName(code).Substring("DXFG_EVENT_".Length).ToLowerInvariant()}_t";

    /// <summary>
    /// Gets the managed mirror of the C struct of an event code.
    /// </summary>
    private static Type? EventStructMirror(EventCodeNative code, out string mirrorName)
    {
        var name = EventStructMirrors.TryGetValue(code, out var mirror) ? mirror : $"{code}Native";
        mirrorName = name;
        return typeof(EventCodeNative).Assembly.GetTypes()
            .SingleOrDefault(type => type.IsValueType && type.Name == name);
    }

    /// <summary>
    /// Adds the names of the scalar and pointer fields of a C struct to <paramref name="names"/>, nested structs
    /// flattened, without underscores and in lower case; <c>clazz</c> is the event code.
    /// </summary>
    private static void NameFieldsC(string cStruct, List<string> names)
    {
        foreach (var field in Sdk.Resolve(cStruct)!.Value.GetProperty("fields").EnumerateArray())
        {
            var type = field.GetProperty("type").GetString()!.Trim();
            if (Sdk.Classify(type).IsStruct)
            {
                NameFieldsC(type.StartsWith("const ", StringComparison.Ordinal) ? type.Substring(6) : type, names);
                continue;
            }

            var name = field.GetProperty("name").GetString()!.Replace("_", string.Empty).ToLowerInvariant();
            names.Add(name == "clazz" ? "eventcode" : name);
        }
    }

    /// <summary>
    /// Adds the names of the fields of a managed struct the same way: the name of the property of a record struct,
    /// in lower case.
    /// </summary>
    private static void NameFieldsManaged(Type type, List<string> names)
    {
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                     .OrderBy(field => field.MetadataToken))
        {
            var fieldType = field.FieldType;
            if (fieldType != typeof(bool) && fieldType.IsValueType && !fieldType.IsPrimitive && !fieldType.IsEnum
                && ClassifyValue(fieldType, CharSet.Unicode).IsStruct)
            {
                NameFieldsManaged(fieldType, names);
                continue;
            }

            var property = Regex.Match(field.Name, "^<(.+)>k__BackingField$");
            names.Add((property.Success ? property.Groups[1].Value : field.Name).ToLowerInvariant());
        }
    }

    /// <summary>
    /// Lays out a C struct with the natural alignment of its fields and adds its scalar and pointer fields, nested
    /// structs flattened, to <paramref name="leaves"/>.
    /// </summary>
    private static (int Size, int Alignment) LayOutC(string cType, int offset, List<Leaf> leaves)
    {
        var type = cType.Trim();
        var nativeClass = Sdk.Classify(type);
        if (!nativeClass.IsStruct)
        {
            var size = SizeOf(nativeClass);
            leaves.Add(new Leaf(offset, size, nativeClass.IsFloatingPoint));
            return (size, size);
        }

        var fields = Sdk.Resolve(type.StartsWith("const ", StringComparison.Ordinal) ? type.Substring(6) : type)!
            .Value.GetProperty("fields").EnumerateArray()
            .Select(field => field.GetProperty("type").GetString()!);
        return LayOut(fields, offset, leaves, LayOutC);
    }

    /// <summary>
    /// Lays out a managed struct of <see cref="LayoutKind.Sequential"/> the same way.
    /// </summary>
    private static (int Size, int Alignment) LayOutManaged(Type type, int offset, List<Leaf> leaves)
    {
        // In memory a bool is one byte and a char two, whatever the marshaller would pass.
        var nativeClass = type == typeof(bool) ? NativeClass.Int8 : ClassifyValue(type, CharSet.Unicode);
        if (!type.IsValueType || type.IsPrimitive || type.IsEnum || type.IsPointer || !nativeClass.IsStruct)
        {
            var size = SizeOf(nativeClass);
            leaves.Add(new Leaf(offset, size, nativeClass.IsFloatingPoint));
            return (size, size);
        }

        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .OrderBy(field => field.MetadataToken)
            .Select(field => field.FieldType);
        return LayOut(fields, offset, leaves, LayOutManaged);
    }

    private static (int Size, int Alignment) LayOut<T>(
        IEnumerable<T> fields, int offset, List<Leaf> leaves, Func<T, int, List<Leaf>, (int Size, int Alignment)> layOut)
    {
        var end = 0;
        var alignment = 1;
        foreach (var field in fields)
        {
            // The alignment of a field is known only after it is laid out: lay it out aside first.
            var probe = layOut(field, 0, new List<Leaf>());
            end = Align(end, probe.Alignment);
            layOut(field, offset + end, leaves);
            end += probe.Size;
            alignment = Math.Max(alignment, probe.Alignment);
        }

        return (Align(end, alignment), alignment);
    }

    private static unsafe int RuntimeSizeOf<T>()
        where T : unmanaged => sizeof(T);

    private static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

    private static int SizeOf(NativeClass nativeClass)
    {
        if (nativeClass == NativeClass.Int8)
        {
            return 1;
        }

        if (nativeClass == NativeClass.Int16)
        {
            return 2;
        }

        if (nativeClass == NativeClass.Int32 || nativeClass == NativeClass.Float32)
        {
            return 4;
        }

        if (nativeClass == NativeClass.Int64 || nativeClass == NativeClass.Float64)
        {
            return 8;
        }

        if (nativeClass == NativeClass.Pointer)
        {
            return IntPtr.Size;
        }

        throw new InvalidOperationException($"No size for {nativeClass}");
    }

    private sealed class Managed
    {
        public Managed(NativeClass nativeClass, bool CanWrite = false, bool IsOut = false)
        {
            Class = nativeClass;
            this.CanWrite = CanWrite;
            this.IsOut = IsOut;
        }

        public NativeClass Class { get; }

        /// <summary>Gets a value indicating whether the native code can write the result through it.</summary>
        public bool CanWrite { get; }

        /// <summary>Gets a value indicating whether it is an <c>out</c> parameter.</summary>
        public bool IsOut { get; }
    }

    /// <summary>A scalar or pointer field of a flattened struct.</summary>
    private sealed class Leaf : IEquatable<Leaf>
    {
        public Leaf(int offset, int size, bool isFloatingPoint)
        {
            Offset = offset;
            Size = size;
            IsFloatingPoint = isFloatingPoint;
        }

        public int Offset { get; }

        public int Size { get; }

        public bool IsFloatingPoint { get; }

        public bool Equals(Leaf? other) =>
            other != null && Offset == other.Offset && Size == other.Size && IsFloatingPoint == other.IsFloatingPoint;

        public override bool Equals(object? obj) => Equals(obj as Leaf);

        public override int GetHashCode() => (Offset * 31 + Size) * 2 + (IsFloatingPoint ? 1 : 0);

        public override string ToString() => $"{(IsFloatingPoint ? "f" : "i")}{Size * 8}@{Offset}";
    }
}
