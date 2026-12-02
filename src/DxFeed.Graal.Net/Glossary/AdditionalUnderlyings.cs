// <copyright file="AdditionalUnderlyings.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net.Glossary;

/// <summary>
/// Represents a set of additional underlyings for a given option. Each additional underlying
/// has an associated parameter called SPC (shares per contract) that specifies how many shares,
/// or what amount of cash, an option holder receives per contract.
/// The text form is the <see cref="Ipf.InstrumentProfile.AdditionalUnderlyings"/> string of an instrument profile,
/// for example <c>"FIS 53; US$ 45.46"</c>.
/// <para>
/// The instances are immutable and thread-safe. They wrap the Java objects of the dxFeed Graal Native SDK and need
/// no disposal. Equality, hash code and <see cref="ToString"/> are those of the Java object: two instances are equal
/// when their texts are equal.
/// </para>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/glossary/AdditionalUnderlyings.html">Javadoc</a>.
/// </summary>
public sealed class AdditionalUnderlyings : IEquatable<AdditionalUnderlyings>
{
    private static AdditionalUnderlyings? empty;

    private readonly GlossaryHandle handle;
    private string? text;
    private IReadOnlyDictionary<string, double>? map;
    private int hashCode;
    private volatile bool hasHashCode;

    private AdditionalUnderlyings(GlossaryHandle handle) =>
        this.handle = handle;

    /// <summary>
    /// Gets the empty additional underlyings: <see cref="Text"/> is empty and <see cref="Map"/> has no entries.
    /// </summary>
    public static AdditionalUnderlyings Empty =>
        empty ??= new AdditionalUnderlyings(AdditionalUnderlyingsNative.Empty());

    /// <summary>
    /// Gets the text form of these additional underlyings, as it was parsed or as <see cref="FromMap"/> formatted it.
    /// </summary>
    public string Text =>
        text ??= AdditionalUnderlyingsNative.GetText(handle);

    /// <summary>
    /// Gets the SPC of each additional underlying symbol. The map is read-only and has no defined order.
    /// When the text has a symbol twice, the map keeps the first SPC.
    /// </summary>
    public IReadOnlyDictionary<string, double> Map =>
        map ??= new ReadOnlyDictionary<string, double>(AdditionalUnderlyingsNative.GetMap(handle));

    /// <summary>
    /// Returns whether two instances are equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if both are <c>null</c> or their texts are equal.</returns>
    public static bool operator ==(AdditionalUnderlyings? left, AdditionalUnderlyings? right) =>
        left?.Equals(right) ?? right is null;

    /// <summary>
    /// Returns whether two instances are not equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if the instances are not equal.</returns>
    public static bool operator !=(AdditionalUnderlyings? left, AdditionalUnderlyings? right) =>
        !(left == right);

    /// <summary>
    /// Returns an instance for the given text, in the format of
    /// <see cref="Ipf.InstrumentProfile.AdditionalUnderlyings"/>.
    /// </summary>
    /// <param name="text">The text, for example <c>"FIS 53; US$ 45.46"</c>; <c>null</c> or empty gives
    /// <see cref="Empty"/>. The text is kept as it is: it is neither sorted nor normalized.</param>
    /// <returns>The additional underlyings.</returns>
    /// <exception cref="ArgumentException">If the text is malformed, or contains a NUL character, which the native code
    /// cannot take; the Java exception, if any, is the inner exception.</exception>
    public static AdditionalUnderlyings Parse(string? text) =>
        new(AdditionalUnderlyingsNative.ValueOf(text));

    /// <summary>
    /// Returns an instance for the given symbols and SPCs. The text of the result lists the symbols in ordinal order.
    /// </summary>
    /// <param name="map">The SPC of each symbol; <c>null</c> or empty gives <see cref="Empty"/>.</param>
    /// <returns>The additional underlyings.</returns>
    /// <exception cref="ArgumentException">If a symbol is <c>null</c> or empty or contains a space, a semicolon
    /// or a NUL character,
    /// or an SPC is not a finite number; the Java exception, if any, is the inner exception.</exception>
    public static AdditionalUnderlyings FromMap(IEnumerable<KeyValuePair<string, double>>? map) =>
        new(AdditionalUnderlyingsNative.ValueOf(map));

    /// <summary>
    /// Returns the SPC of the symbol in the given text without creating an instance.
    /// Unlike <see cref="Parse"/>, this method never throws for a malformed text: it skips the malformed parts.
    /// When the text has the symbol twice, this method returns the last SPC (as Java does).
    /// </summary>
    /// <param name="text">The text in the format of <see cref="Ipf.InstrumentProfile.AdditionalUnderlyings"/>.
    /// </param>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The SPC, or <c>0</c> if the text or the symbol is <c>null</c> or empty, or the symbol is not found.
    /// </returns>
    /// <exception cref="ArgumentException">If the text contains a NUL character, which the native code cannot take.
    /// </exception>
    public static double GetSpc(string? text, string? symbol) =>
        AdditionalUnderlyingsNative.GetSpc(text, symbol);

    /// <summary>
    /// Returns the SPC of the given symbol.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The SPC, or <c>0</c> if the symbol is <c>null</c> or not found.</returns>
    public double GetSpc(string? symbol) =>
        AdditionalUnderlyingsNative.GetSpc(handle, symbol);

    /// <inheritdoc/>
    public bool Equals(AdditionalUnderlyings? other) =>
        other is not null && (ReferenceEquals(this, other) || GlossaryNative.ObjectEquals(handle, other.handle));

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is AdditionalUnderlyings other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (!hasHashCode)
        {
            hashCode = GlossaryNative.ObjectHashCode(handle);
            hasHashCode = true;
        }

        return hashCode;
    }

    /// <summary>
    /// Returns the text form of these additional underlyings.
    /// </summary>
    /// <returns>The same string as <see cref="Text"/>.</returns>
    public override string ToString() =>
        Text;
}
