// <copyright file="CFI.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net.Glossary;

/// <summary>
/// Classification of Financial Instruments code, as defined by the ISO 10962 standard. A code consists of six
/// upper-case letters: the category, the group and four attributes. The tables of the standard are held by the
/// dxFeed Graal Native SDK, this class only wraps them.
/// <para>
/// The instances are immutable and thread-safe. They wrap the Java objects of the dxFeed Graal Native SDK and need
/// no disposal. Equality and hash code are those of the Java object: two instances are equal when their codes are
/// equal. <see cref="ToString"/> returns the <see cref="Code"/>.
/// </para>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/glossary/CFI.html">Javadoc</a>.
/// </summary>
public sealed class CFI : IEquatable<CFI>
{
    private static CFI? empty;

    private readonly GlossaryHandle handle;
    private string? code;
    private int intCode;
    private volatile bool hasIntCode;
    private int category = -1;
    private int group = -1;
    private int isEquity;
    private int isDebtInstrument;
    private int isEntitlement;
    private int isOption;
    private int isFuture;
    private int isOther;
    private int hashCode;
    private volatile bool hasHashCode;

    private CFI(GlossaryHandle handle) =>
        this.handle = handle;

    /// <summary>
    /// Gets the empty CFI, which has the code <c>"XXXXXX"</c> and the integer code <c>0</c>.
    /// </summary>
    public static CFI Empty =>
        empty ??= new CFI(CfiNative.Empty());

    /// <summary>
    /// Gets the six-letter code of this CFI.
    /// </summary>
    public string Code =>
        code ??= CfiNative.GetCode(handle);

    /// <summary>
    /// Gets the integer form of the code. It can be passed to <see cref="FromIntCode"/>.
    /// </summary>
    public int IntCode
    {
        get
        {
            if (!hasIntCode)
            {
                intCode = CfiNative.GetIntCode(handle);
                hasIntCode = true;
            }

            return intCode;
        }
    }

    /// <summary>
    /// Gets the category, the first letter of the code.
    /// </summary>
    public char Category =>
        (char)(category >= 0 ? category : category = CfiNative.GetCategory(handle));

    /// <summary>
    /// Gets the group, the second letter of the code.
    /// </summary>
    public char Group =>
        (char)(group >= 0 ? group : group = CfiNative.GetGroup(handle));

    /// <summary>
    /// Gets a value indicating whether the category is Equity (<c>'E'</c>).
    /// </summary>
    public bool IsEquity =>
        Flag(ref isEquity, static h => CfiNative.IsEquity(h));

    /// <summary>
    /// Gets a value indicating whether the category is Debt Instrument (<c>'D'</c>).
    /// </summary>
    public bool IsDebtInstrument =>
        Flag(ref isDebtInstrument, static h => CfiNative.IsDebtInstrument(h));

    /// <summary>
    /// Gets a value indicating whether the category is Entitlement (<c>'R'</c>).
    /// </summary>
    public bool IsEntitlement =>
        Flag(ref isEntitlement, static h => CfiNative.IsEntitlement(h));

    /// <summary>
    /// Gets a value indicating whether the category is Option (<c>'O'</c>).
    /// </summary>
    public bool IsOption =>
        Flag(ref isOption, static h => CfiNative.IsOption(h));

    /// <summary>
    /// Gets a value indicating whether the category is Future (<c>'F'</c>).
    /// </summary>
    public bool IsFuture =>
        Flag(ref isFuture, static h => CfiNative.IsFuture(h));

    /// <summary>
    /// Gets a value indicating whether the category is Others/Miscellaneous (<c>'M'</c>).
    /// </summary>
    public bool IsOther =>
        Flag(ref isOther, static h => CfiNative.IsOther(h));

    /// <summary>
    /// Returns whether two instances are equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if both are <c>null</c> or their codes are equal.</returns>
    public static bool operator ==(CFI? left, CFI? right) =>
        left?.Equals(right) ?? right is null;

    /// <summary>
    /// Returns whether two instances are not equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if the instances are not equal.</returns>
    public static bool operator !=(CFI? left, CFI? right) =>
        !(left == right);

    /// <summary>
    /// Returns an instance for the given code. A code shorter than six letters is padded with <c>'X'</c>,
    /// so <c>"ES"</c> gives <c>"ESXXXX"</c>.
    /// </summary>
    /// <param name="code">The code of upper-case letters <c>'A'</c> to <c>'Z'</c>, at most six of them;
    /// <c>null</c> or empty gives <see cref="Empty"/>. The code is case-sensitive.</param>
    /// <returns>The CFI.</returns>
    /// <exception cref="ArgumentException">If the code is longer than six letters or contains a character other than
    /// an upper-case letter; the Java exception, if any, is the inner exception.</exception>
    public static CFI Parse(string? code) =>
        new(CfiNative.ValueOf(code));

    /// <summary>
    /// Returns an instance for the given integer code, as <see cref="IntCode"/> returns it.
    /// </summary>
    /// <param name="intCode">The integer code; <c>0</c> gives <see cref="Empty"/>.</param>
    /// <returns>The CFI.</returns>
    /// <exception cref="ArgumentException">If the integer is not a valid code; the Java exception is the inner
    /// exception.</exception>
    public static CFI FromIntCode(int intCode) =>
        new(CfiNative.ValueOf(intCode));

    /// <summary>
    /// Deciphers this CFI: returns the six values that its letters stand for, the category first,
    /// then the group and the four attributes. Every call makes a new read-only list.
    /// <para>
    /// The values of the ISO tables are shared: they are equal across calls. For a letter that is not in the tables
    /// (for example <c>'X'</c>) the value is "Unknown" or "Unrecognized" and is a new object on each call,
    /// so it is not equal to the one of another call.
    /// </para>
    /// </summary>
    /// <returns>The six values.</returns>
    public IReadOnlyList<Value> Decipher() =>
        ToValues(CfiNative.Decipher(handle));

    /// <summary>
    /// Returns a description of this CFI: the names of its six values joined by <c>"; "</c>.
    /// </summary>
    /// <returns>The description.</returns>
    public string Describe() =>
        CfiNative.Describe(handle);

    /// <inheritdoc/>
    public bool Equals(CFI? other) =>
        other is not null && (ReferenceEquals(this, other) || GlossaryNative.ObjectEquals(handle, other.handle));

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is CFI other && Equals(other);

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
    /// Returns the code of this CFI.
    /// </summary>
    /// <returns>The same string as <see cref="Code"/>.</returns>
    public override string ToString() =>
        Code;

    private static ReadOnlyCollection<Value> ToValues(List<GlossaryHandle> handles)
    {
        var values = new Value[handles.Count];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = new Value(handles[i]);
        }

        return new ReadOnlyCollection<Value>(values);
    }

    private bool Flag(ref int field, Func<GlossaryHandle, bool> read)
    {
        var state = field;
        if (state == 0)
        {
            state = read(handle) ? 2 : 1;
            field = state;
        }

        return state == 2;
    }

    /// <summary>
    /// A kind of information that a letter of the <see cref="CFI"/> code carries, for example the category,
    /// the group or one of the four attributes. Equality is that of the Java object, which is reference identity:
    /// the attributes of the ISO tables are shared and equal across calls.
    /// </summary>
    [SuppressMessage(
        "Naming",
        "CA1711:Identifiers should not have incorrect suffix",
        Justification = "The name of the nested type mirrors the Java CFI.Attribute and the glossary of ISO 10962")]
    public sealed class Attribute
    {
        private readonly GlossaryHandle handle;
        private string? name;
        private string? description;
        private int hashCode;
        private volatile bool hasHashCode;

        internal Attribute(GlossaryHandle handle) =>
            this.handle = handle;

        /// <summary>
        /// Gets the name of this attribute.
        /// </summary>
        public string Name =>
            name ??= CfiNative.GetAttributeName(handle);

        /// <summary>
        /// Gets the description of this attribute, which is empty for many attributes.
        /// </summary>
        public string Description =>
            description ??= CfiNative.GetAttributeDescription(handle);

        /// <summary>
        /// Gets the values that this attribute can take. Every call makes a new read-only list.
        /// The values of the ISO tables are shared and equal across calls.
        /// </summary>
        public IReadOnlyList<Value> Values =>
            ToValues(CfiNative.GetAttributeValues(handle));

        /// <inheritdoc/>
        public override bool Equals(object? obj) =>
            obj is Attribute other &&
            (ReferenceEquals(this, other) || GlossaryNative.ObjectEquals(handle, other.handle));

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
        /// Returns the text form of this attribute, as the Java object formats it.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() =>
            GlossaryNative.ObjectToString(handle);
    }

    /// <summary>
    /// A value of a <see cref="CFI.Attribute"/>, which one letter of the code stands for.
    /// Equality is that of the Java object, which is reference identity: the values of the ISO tables are shared and
    /// compare equal across <see cref="CFI.Decipher"/> calls, while the "Unknown" and "Unrecognized" values for
    /// letters outside the tables are new objects on each call and do not.
    /// </summary>
    public sealed class Value
    {
        private readonly GlossaryHandle handle;
        private Attribute? attribute;
        private int code = -1;
        private string? name;
        private string? description;
        private int hashCode;
        private volatile bool hasHashCode;

        internal Value(GlossaryHandle handle) =>
            this.handle = handle;

        /// <summary>
        /// Gets the attribute that this value belongs to.
        /// </summary>
        public Attribute Attribute =>
            attribute ??= new Attribute(CfiNative.GetValueAttribute(handle));

        /// <summary>
        /// Gets the letter of this value in the <see cref="CFI"/> code.
        /// </summary>
        public char Code =>
            (char)(code >= 0 ? code : code = CfiNative.GetValueCode(handle));

        /// <summary>
        /// Gets the name of this value.
        /// </summary>
        public string Name =>
            name ??= CfiNative.GetValueName(handle);

        /// <summary>
        /// Gets the description of this value, which is empty for many values.
        /// </summary>
        public string Description =>
            description ??= CfiNative.GetValueDescription(handle);

        /// <inheritdoc/>
        public override bool Equals(object? obj) =>
            obj is Value other && (ReferenceEquals(this, other) || GlossaryNative.ObjectEquals(handle, other.handle));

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
        /// Returns the text form of this value, as the Java object formats it: the letter, <c>" = "</c> and the name.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() =>
            GlossaryNative.ObjectToString(handle);
    }
}
