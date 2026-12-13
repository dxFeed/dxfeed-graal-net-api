// <copyright file="Utf8StringMarshalerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using System.Text;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// <see cref="Utf8StringMarshaler"/> gives the results of its first implementation, kept here as the reference:
/// decoding through a byte array and <see cref="Encoding.UTF8"/>, encoding through <c>Encoding.UTF8.GetBytes</c>.
/// </summary>
[TestFixture]
public class Utf8StringMarshalerTest
{
    /// <summary>The native strings, without the terminator: valid sequences of each length and invalid ones.</summary>
    private static readonly byte[][] NativeStrings =
    {
        Array.Empty<byte>(),
        Bytes("IBM"),
        Bytes("é"), // 2 bytes
        Bytes("€"), // 3 bytes
        Bytes("😀"), // 4 bytes
        Bytes("AAPL{=d,price=mark}é€😀"),
        new byte[] { 0xC3 }, // truncated 2-byte sequence
        new byte[] { 0x41, 0xFF, 0x42 }, // a byte that UTF-8 never has
        new byte[] { 0xC0, 0xAF }, // overlong encoding of '/'
        new byte[] { 0xED, 0xA0, 0x80 }, // encoded surrogate
        new byte[] { 0xF0, 0x9F, 0x98 }, // truncated 4-byte sequence
        new byte[] { 0x80, 0x80, 0x41 }, // continuation bytes without a lead byte
        LongBytes(),
    };

    /// <summary>
    /// The managed strings: plain, multibyte, lone surrogates and one over 64 KB. They are named, since a test name
    /// with a lone surrogate does not survive the test adapter and the test would not run.
    /// </summary>
    private static readonly TestCaseData[] ManagedStrings =
    {
        new TestCaseData(string.Empty).SetArgDisplayNames("empty"),
        new TestCaseData("IBM").SetArgDisplayNames("ASCII"),
        new TestCaseData("AAPL{=d,price=mark}é€😀").SetArgDisplayNames("2, 3 and 4 bytes"),
        new TestCaseData("\uD800").SetArgDisplayNames("a lone high surrogate"),
        new TestCaseData("A\uDC00B").SetArgDisplayNames("a lone low surrogate"),
        new TestCaseData("\uD83Dx").SetArgDisplayNames("a high surrogate before a letter"),
        new TestCaseData(new string('\uD800', 1000)).SetArgDisplayNames("1000 lone surrogates"),
        new TestCaseData("A\0B").SetArgDisplayNames("a NUL inside"),
        new TestCaseData(new string('é', 40_000)).SetArgDisplayNames("80000 bytes"),
    };

    [Test]
    public void ANullPointerIsANullString() =>
        Assert.That(Utf8StringMarshaler.PtrToStringUTF8(IntPtr.Zero), Is.Null);

    [Test]
    public void ANullStringIsANullPointer() =>
        Assert.That(Utf8StringMarshaler.StringToCoTaskMemUTF8(null), Is.EqualTo(IntPtr.Zero));

    [Test]
    public void FreeingANullPointerDoesNothing() =>
        Assert.DoesNotThrow(() => Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(IntPtr.Zero));

    [TestCaseSource(nameof(NativeStrings))]
    public void DecodingGivesTheStringOfTheFirstImplementation(byte[] bytes)
    {
        var ptr = Native(bytes);
        try
        {
            Assert.That(Utf8StringMarshaler.PtrToStringUTF8(ptr), Is.EqualTo(ReferenceDecode(ptr)));
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    [TestCaseSource(nameof(ManagedStrings))]
    public void EncodingGivesTheBytesOfTheFirstImplementation(string text)
    {
        var ptr = Utf8StringMarshaler.StringToCoTaskMemUTF8(text);
        try
        {
            var expected = Encoding.UTF8.GetBytes(text);
            var actual = new byte[expected.Length + 1];
            Marshal.Copy(ptr, actual, 0, actual.Length);

            Assert.Multiple(() =>
            {
                Assert.That(actual.Take(expected.Length), Is.EqualTo(expected), "The UTF-8 bytes");
                Assert.That(actual[expected.Length], Is.Zero, "The terminator");
            });
        }
        finally
        {
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(ptr);
        }
    }

    [TestCaseSource(nameof(ManagedStrings))]
    public void TheRoundTripThroughTheNativeBlockGivesTheStringOfTheFirstImplementation(string text)
    {
        var ptr = Utf8StringMarshaler.StringToCoTaskMemUTF8(text);
        try
        {
            // A lone surrogate becomes U+FFFD on the way and a NUL ends the string, as before.
            Assert.That(Utf8StringMarshaler.PtrToStringUTF8(ptr), Is.EqualTo(ReferenceDecode(ptr)));
        }
        finally
        {
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(ptr);
        }
    }

    /// <summary>The decoding of the first implementation.</summary>
    private static string ReferenceDecode(IntPtr ptr)
    {
        var length = 0;
        while (Marshal.ReadByte(ptr, length) != 0)
        {
            length++;
        }

        var bytes = new byte[length];
        Marshal.Copy(ptr, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    private static IntPtr Native(byte[] bytes)
    {
        var ptr = Marshal.AllocHGlobal(bytes.Length + 1);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        Marshal.WriteByte(ptr, bytes.Length, 0);
        return ptr;
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>A string over 64 KB with characters of every length.</summary>
    private static byte[] LongBytes()
    {
        var builder = new StringBuilder();
        while (builder.Length < 70_000)
        {
            builder.Append("Aé€😀");
        }

        return Bytes(builder.ToString());
    }
}
