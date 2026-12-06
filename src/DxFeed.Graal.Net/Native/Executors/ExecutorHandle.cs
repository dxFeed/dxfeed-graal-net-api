// <copyright file="ExecutorHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Executors;

/// <summary>
/// A handle of a Java <c>Executor</c> that the SDK returned, such as the executor of a shared event queue.
/// </summary>
internal sealed class ExecutorHandle : JavaHandle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExecutorHandle"/> class that owns the handle.
    /// </summary>
    /// <param name="handle">The handle the SDK returned; not zero.</param>
    public ExecutorHandle(IntPtr handle)
        : base(handle)
    {
    }
}
