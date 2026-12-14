// <copyright file="Utf8StringMarshalerBenchmarks.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using System.Text;
using BenchmarkDotNet.Attributes;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>
/// Decoding of a native UTF-8 string, as every string field of a received event is decoded.
/// </summary>
[MemoryDiagnoser]
public class Utf8DecodeBenchmark
{
    private IntPtr _native;

    /// <summary>Gets or sets the length of the string in UTF-8 bytes.</summary>
    [Params(4, 16, 64, 1000)]
    public int Bytes { get; set; }

    /// <summary>Gets or sets a value indicating whether the string has 2-, 3- and 4-byte characters.</summary>
    [Params(false, true)]
    public bool Multibyte { get; set; }

    /// <summary>Puts the string into native memory.</summary>
    [GlobalSetup]
    public void Setup() => _native = Utf8StringMarshaler.StringToCoTaskMemUTF8(Utf8Texts.Make(Bytes, Multibyte));

    /// <summary>Frees the native string.</summary>
    [GlobalCleanup]
    public void Cleanup() => Marshal.FreeCoTaskMem(_native);

    /// <summary>Decodes the string.</summary>
    /// <returns>The managed string.</returns>
    [Benchmark]
    public string? Decode() => Utf8StringMarshaler.PtrToStringUTF8(_native);
}

/// <summary>
/// Encoding of a managed string into native UTF-8 memory and its release, as a published event or a symbol is sent.
/// </summary>
[MemoryDiagnoser]
public class Utf8EncodeBenchmark
{
    private string _text = string.Empty;

    /// <summary>Gets or sets the length of the string in UTF-8 bytes.</summary>
    [Params(4, 16, 64, 1000)]
    public int Bytes { get; set; }

    /// <summary>Gets or sets a value indicating whether the string has 2-, 3- and 4-byte characters.</summary>
    [Params(false, true)]
    public bool Multibyte { get; set; }

    /// <summary>Creates the string.</summary>
    [GlobalSetup]
    public void Setup() => _text = Utf8Texts.Make(Bytes, Multibyte);

    /// <summary>Encodes the string and frees the native memory.</summary>
    [Benchmark]
    public void EncodeAndFree() => Marshal.FreeCoTaskMem(Utf8StringMarshaler.StringToCoTaskMemUTF8(_text));
}

/// <summary>The strings of the string benchmarks.</summary>
internal static class Utf8Texts
{
    /// <summary>
    /// Makes a string of at least the given number of UTF-8 bytes: ASCII only, or a mix of 1-, 2-, 3- and 4-byte
    /// characters.
    /// </summary>
    /// <param name="bytes">The number of UTF-8 bytes.</param>
    /// <param name="multibyte">Whether the string has multibyte characters.</param>
    /// <returns>The string.</returns>
    public static string Make(int bytes, bool multibyte)
    {
        if (!multibyte)
        {
            return new string('A', bytes);
        }

        var units = new[] { "é", "€", "😀", "a" };
        var text = new StringBuilder();
        var length = 0;
        for (var i = 0; length < bytes; ++i)
        {
            var unit = units[i % units.Length];
            text.Append(unit);
            length += Encoding.UTF8.GetByteCount(unit);
        }

        return text.ToString();
    }
}
