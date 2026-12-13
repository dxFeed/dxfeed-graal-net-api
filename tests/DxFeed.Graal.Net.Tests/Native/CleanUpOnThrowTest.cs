// <copyright file="CleanUpOnThrowTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.SymbolMappers;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// What the marshalers and the endpoint wrapper release when a conversion or a native call throws.
/// </summary>
[TestFixture]
public class CleanUpOnThrowTest
{
    [Test]
    public void AListThatFailsOnAnElementReleasesTheElementsConvertedBefore()
    {
        ThrowingOnSecondMarshaler.Reset();
        var marshaler = (ListMarshaler<ThrowingOnSecondMarshaler>)ListMarshaler<ThrowingOnSecondMarshaler>
            .GetInstance(string.Empty);

        Assert.Throws<InvalidOperationException>(
            () => marshaler.ConvertManagedToNative(new object[] { "first", "second", "third" }));
        Assert.Multiple(() =>
        {
            Assert.That(ThrowingOnSecondMarshaler.Converted, Has.Count.EqualTo(1));
            Assert.That(ThrowingOnSecondMarshaler.Released, Is.EquivalentTo(ThrowingOnSecondMarshaler.Converted));
        });
    }

    [Test]
    public void AListThatConvertsReleasesEveryElementOnCleanUp()
    {
        var marshaler = (ListMarshaler<StringMarshaler>)ListMarshaler<StringMarshaler>.GetInstance(string.Empty);
        var native = marshaler.ConvertManagedToNative(new object[] { "a", "b" });
        Assert.That(marshaler.ConvertNativeToManaged(native), Is.EqualTo(new object[] { "a", "b" }));
        marshaler.CleanUpFromManaged(native);
    }

    [Test]
    public void ASubscriptionSymbolWithAnUnsupportedInnerSymbolThrows()
    {
        var marshaler = (SymbolMarshaler)SymbolMarshaler.GetInstance(string.Empty);
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(
                () => marshaler.ConvertManagedToNative(
                    new IndexedEventSubscriptionSymbol(new object(), OrderSource.NTV)));
            Assert.Throws<ArgumentException>(
                () => marshaler.ConvertManagedToNative(new TimeSeriesSubscriptionSymbol(new object(), 0)));
        });
    }

    [Test]
    public void ASubscriptionSymbolRoundTrips()
    {
        var marshaler = (SymbolMarshaler)SymbolMarshaler.GetInstance(string.Empty);
        var symbol = new IndexedEventSubscriptionSymbol("AAPL", OrderSource.NTV);
        var native = marshaler.ConvertManagedToNative(symbol);
        try
        {
            Assert.That(marshaler.ConvertNativeToManaged(native), Is.EqualTo(symbol));
        }
        finally
        {
            marshaler.CleanUpFromManaged(native);
        }
    }

    [Test]
    public void ReleasingANullListOfEventSourcesDoesNothing()
    {
        var marshaler = (IndexedEventSourceMarshaller)IndexedEventSourceMarshaller.GetInstance(string.Empty);
        Assert.DoesNotThrow(() => marshaler.CleanUpListFromNative(IntPtr.Zero));
    }

    [Test]
    public void AStateChangeListenerWhoseNativeAdditionFailsIsNotKept()
    {
        using var builder = new DXEndpointWrapper.BuilderWrapper();
        var wrapper = builder.Build();
        wrapper.Close();
        var handle = (JavaHandle)typeof(DXEndpointWrapper)
            .GetField("endpoint", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(wrapper)!;
        handle.Dispose(); // every native call of the endpoint throws now

        void Listener(DXEndpoint.State oldState, DXEndpoint.State newState)
        {
        }

        Assert.Catch<Exception>(() => wrapper.AddStateChangeListener(Listener));

        // A kept handle would be removed natively from the released endpoint, which throws.
        Assert.DoesNotThrow(() => wrapper.RemoveStateChangeListener(Listener));
    }

    /// <summary>
    /// An element marshaler that throws on the second conversion and records what it converts and releases.
    /// </summary>
    private sealed class ThrowingOnSecondMarshaler : AbstractMarshaler
    {
        public static List<IntPtr> Converted { get; } = new();

        public static List<IntPtr> Released { get; } = new();

        public static void Reset()
        {
            Converted.Clear();
            Released.Clear();
        }

        public override object? ConvertNativeToManaged(IntPtr native) =>
            throw new NotSupportedException();

        public override IntPtr ConvertManagedToNative(object? managed)
        {
            if (Converted.Count == 1)
            {
                throw new InvalidOperationException("The second element fails.");
            }

            var ptr = Marshal.AllocHGlobal(1);
            Converted.Add(ptr);
            return ptr;
        }

        public override void CleanUpFromManaged(IntPtr ptr)
        {
            Released.Add(ptr);
            Marshal.FreeHGlobal(ptr);
        }

        public override void CleanUpFromNative(IntPtr ptr) =>
            throw new NotSupportedException();

        public override void CleanUpListFromNative(IntPtr ptr) =>
            throw new NotSupportedException();
    }
}
