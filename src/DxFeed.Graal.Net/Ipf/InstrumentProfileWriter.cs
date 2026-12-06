// <copyright file="InstrumentProfileWriter.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Ipf;

namespace DxFeed.Graal.Net.Ipf;

/// <summary>
/// Writes instrument profiles to the stream using Instrument Profile Format (IPF).
/// Please see <b>Instrument Profile Format</b> documentation for complete description.
///
/// <p/>For each type of the profiles the output has a header that lists the fields that have values in the profiles
/// of that type, the custom fields included; values that contain a comma, a quote or a line break are quoted as in
/// CSV; the output ends with the <c>##COMPLETE</c> tag. The output is the one of the Java
/// <c>com.dxfeed.ipf.InstrumentProfileWriter</c>, and <see cref="InstrumentProfileReader"/> reads it back.
///
/// <p/>A profile of the <see cref="InstrumentProfileType.REMOVED"/> type is written with its type and symbol only.
/// </summary>
[SuppressMessage(
    "Performance",
    "CA1822:Mark members as static",
    Justification = "The writer is an object, as in Java, to keep room for options.")]
public class InstrumentProfileWriter
{
    /// <summary>
    /// Writes the specified instrument profiles to the specified file.
    /// This method recognizes the data compression formats "zip" and "gzip" by the name of the file.
    /// If the name ends with <c>".zip"</c>, the profiles are written as a single compressed entry of a "zip" archive,
    /// named as the file without its directory and the <c>".zip"</c> suffix.
    /// If the name ends with <c>".gz"</c>, the profiles are compressed with "gzip".
    /// In other cases the file is not compressed and the profiles are written as is.
    /// The suffixes are compared ignoring case. An existing file is overwritten.
    /// </summary>
    /// <param name="file">The path of the file to write to.</param>
    /// <param name="profiles">The instrument profiles to write.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="file"/> or <paramref name="profiles"/> is null.</exception>
    /// <exception cref="ArgumentException">If <paramref name="profiles"/> contains a null element.</exception>
    /// <exception cref="JavaException">If an I/O error occurs, e.g. the directory does not exist.</exception>
    public void WriteToFile(string file, IEnumerable<InstrumentProfile> profiles)
    {
        if (file == null)
        {
            throw new ArgumentNullException(nameof(file));
        }

        InstrumentProfileWriterNative.WriteToFile(file, ToCheckedList(profiles));
    }

    /// <summary>
    /// Writes the specified instrument profiles to the specified stream, using the specified name to select
    /// the data compression format, as <see cref="WriteToFile"/> does with the name of the file:
    /// <c>".zip"</c> gives a "zip" archive with a single entry, <c>".gz"</c> gives "gzip" data,
    /// any other name gives uncompressed data.
    /// The stream is neither flushed nor closed.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="name">The name that selects the data compression format, e.g. <c>"profiles.ipf.gz"</c>.</param>
    /// <param name="profiles">The instrument profiles to write.</param>
    /// <exception cref="ArgumentNullException">
    /// If <paramref name="stream"/>, <paramref name="name"/> or <paramref name="profiles"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="profiles"/> contains a null element or <paramref name="stream"/> is not writable.
    /// </exception>
    public void Write(Stream stream, string name, IEnumerable<InstrumentProfile> profiles)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (!stream.CanWrite)
        {
            throw new ArgumentException("The stream is not writable.", nameof(stream));
        }

        InstrumentProfileWriterNative.Write(stream, name, ToCheckedList(profiles));
    }

    /// <summary>
    /// Writes the specified instrument profiles to the specified stream without compression,
    /// with the <c>"##COMPLETE"</c> tag at the end.
    /// The stream is neither flushed nor closed.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="profiles">The instrument profiles to write.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="stream"/> or <paramref name="profiles"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="profiles"/> contains a null element or <paramref name="stream"/> is not writable.
    /// </exception>
    public void Write(Stream stream, IEnumerable<InstrumentProfile> profiles) =>
        Write(stream, string.Empty, profiles);

    private static List<InstrumentProfile> ToCheckedList(IEnumerable<InstrumentProfile> profiles)
    {
        if (profiles == null)
        {
            throw new ArgumentNullException(nameof(profiles));
        }

        var list = profiles.ToList();
        if (list.Exists(profile => profile is null))
        {
            throw new ArgumentException("The list of profiles contains a null element.", nameof(profiles));
        }

        return list;
    }
}
