// <copyright file="TapeRecord.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Tape;

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// A record of the scheme of the tape writer, such as <c>Quote</c>, <c>Quote&amp;Q</c> or <c>Trade.1min</c>: a QD
/// record, not an event type. The scheme is the default dxFeed scheme of the QD version of the library
/// (<see cref="TapeWriter.QdVersion"/>). Since the Graal Native SDK 3.21.0 it includes the records <c>Message</c> and
/// <c>Configuration</c>, whose fields of the type <see cref="TapeSerialType.SerialObject"/> are serialized Java
/// objects: this API has no setter for them, and a text or csv tape rejects these two records with a
/// <see cref="TapeException"/>, so a loop over <see cref="All"/> that writes such a tape must leave them out.
/// <para>
/// Its number does not depend on the writer, but may differ in another version of the library: find a record by name.
/// The default value is the first record of the scheme.
/// </para>
/// </summary>
public readonly struct TapeRecord : IEquatable<TapeRecord>
{
    private TapeRecord(int index) =>
        Index = index;

    /// <summary>
    /// Gets all the records of the scheme, in its order.
    /// </summary>
    /// <exception cref="NotSupportedException">If the native library has no tape writer for this API.</exception>
    public static IReadOnlyList<TapeRecord> All =>
        GetAll(FeatureNative.Default);

    /// <summary>
    /// Gets the number of the record in the scheme, from 0.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Gets the name of the record, such as <c>Quote</c>.
    /// </summary>
    public string Name
    {
        get
        {
            TapeNative.Require(FeatureNative.Default);
            return TapeNative.StaticString(TapeNative.Import.GetRecordName(Index, out var name), name) ?? string.Empty;
        }
    }

    /// <summary>
    /// Gets the fields of the record in the scheme, in its order, without the second halves of the 64-bit fields of
    /// QD.
    /// </summary>
    public IReadOnlyList<TapeField> Fields
    {
        get
        {
            TapeNative.Require(FeatureNative.Default);
            if (TapeNative.Import.GetFieldCount(Index, out var count) != TapeNative.Success)
            {
                return Array.Empty<TapeField>();
            }

            var fields = new TapeField[count];
            for (var i = 0; i < count; i++)
            {
                var name = TapeNative.StaticString(TapeNative.Import.GetFieldName(Index, i, out var namePtr), namePtr);
                if (TapeNative.Import.GetFieldSerialType(Index, i, out var serialType) != TapeNative.Success)
                {
                    return Array.Empty<TapeField>();
                }

                fields[i] = new TapeField(i, name ?? string.Empty, (TapeSerialType)serialType);
            }

            return fields;
        }
    }

    /// <summary>
    /// Returns whether two records are the same.
    /// </summary>
    /// <param name="left">The first record.</param>
    /// <param name="right">The second record.</param>
    /// <returns><c>true</c> if the records are the same.</returns>
    public static bool operator ==(TapeRecord left, TapeRecord right) =>
        left.Equals(right);

    /// <summary>
    /// Returns whether two records differ.
    /// </summary>
    /// <param name="left">The first record.</param>
    /// <param name="right">The second record.</param>
    /// <returns><c>true</c> if the records differ.</returns>
    public static bool operator !=(TapeRecord left, TapeRecord right) =>
        !left.Equals(right);

    /// <summary>
    /// Finds a record by its name, such as <c>Quote</c> or <c>Trade.1min</c>.
    /// </summary>
    /// <param name="name">The name of the record.</param>
    /// <returns>The record.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="TapeException">If the scheme has no such record
    /// (<see cref="TapeErrorCode.InvalidArgument"/>).</exception>
    /// <exception cref="NotSupportedException">If the native library has no tape writer for this API.</exception>
    public static TapeRecord Find(string name)
    {
        if (TryFind(name, out var record))
        {
            return record;
        }

        throw new TapeException(TapeErrorCode.InvalidArgument, $"The tape scheme has no record \"{name}\".");
    }

    /// <summary>
    /// Finds a record by its name, such as <c>Quote</c> or <c>Trade.1min</c>.
    /// </summary>
    /// <param name="name">The name of the record.</param>
    /// <param name="record">The record, or the default value when the scheme has no such record.</param>
    /// <returns><c>true</c> if the scheme has the record.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="NotSupportedException">If the native library has no tape writer for this API.</exception>
    public static bool TryFind(string name, out TapeRecord record) =>
        TryFind(name, out record, FeatureNative.Default);

    /// <inheritdoc/>
    public bool Equals(TapeRecord other) =>
        Index == other.Index;

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is TapeRecord other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        Index;

    /// <summary>
    /// Returns the name of the record.
    /// </summary>
    /// <returns>The name.</returns>
    public override string ToString() =>
        Name;

    /// <summary>
    /// Finds a record by its name after checking the feature with the given feature check.
    /// </summary>
    /// <param name="name">The name of the record.</param>
    /// <param name="record">The record, or the default value when the scheme has no such record.</param>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns><c>true</c> if the scheme has the record.</returns>
    internal static bool TryFind(string name, out TapeRecord record, FeatureNative features)
    {
        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        TapeNative.Require(features);
        record = default;
        if (GlossaryNative.HasNul(name))
        {
            return false;
        }

        var namePtr = GlossaryNative.ToUtf8(name, nameof(name));
        try
        {
            if (TapeNative.Import.FindRecord(namePtr, out var index) != TapeNative.Success)
            {
                return false;
            }

            record = new TapeRecord(index);
            return true;
        }
        finally
        {
            GlossaryNative.FreeUtf8(namePtr);
        }
    }

    /// <summary>
    /// Gets all the records of the scheme after checking the feature with the given feature check.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns>The records.</returns>
    internal static IReadOnlyList<TapeRecord> GetAll(FeatureNative features)
    {
        TapeNative.Require(features);
        if (TapeNative.Import.GetRecordCount(out var count) != TapeNative.Success)
        {
            return Array.Empty<TapeRecord>();
        }

        var records = new TapeRecord[count];
        for (var i = 0; i < count; i++)
        {
            records[i] = new TapeRecord(i);
        }

        return records;
    }
}
