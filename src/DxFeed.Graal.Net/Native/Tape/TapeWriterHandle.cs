// <copyright file="TapeWriterHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Tape;

/// <summary>
/// The handle of a tape writer (<c>dxfg_v4_tape_writer_t</c>), released with <c>dxfg_v4_tape_writer_release</c> when
/// it is disposed or collected. The release closes a writer that is still open and loses the error of that close.
/// The release takes no isolate thread, so a finalizer may run it.
/// </summary>
internal sealed class TapeWriterHandle : SafeHandleZeroIsInvalid
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TapeWriterHandle"/> class that owns the given writer.
    /// </summary>
    /// <param name="handle">The writer; this instance releases it.</param>
    public TapeWriterHandle(nint handle)
        : base(handle)
    {
    }

    /// <inheritdoc/>
    protected override bool ReleaseHandle()
    {
        // The release always frees the writer; an error of its close is lost (TapeWriter.Close reports it).
        _ = TapeNative.Import.Release(handle);
        return true;
    }
}
