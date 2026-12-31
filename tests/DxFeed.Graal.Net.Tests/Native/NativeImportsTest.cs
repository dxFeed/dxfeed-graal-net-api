// <copyright file="NativeImportsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Keeps the native imports of the package on the <c>dxfg_v4_*</c> functions, the only ones the Graal Native SDK has
/// since 4.0.0.
/// </summary>
[TestFixture]
public class NativeImportsTest
{
    [Test]
    public void EveryDxfgImportIsAV4Function()
    {
        var offenders = EntryPoints()
            .Where(entryPoint => entryPoint.StartsWith("dxfg_", StringComparison.Ordinal))
            .Where(entryPoint => !entryPoint.StartsWith("dxfg_v4_", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.That(offenders, Is.Empty, "The Graal Native SDK has only the dxfg_v4_* functions");
    }

    [Test]
    public void ImportsAreFound() =>
        Assert.That(EntryPoints(), Does.Contain("dxfg_v4_get_and_clear_thread_exception"));

    private static IEnumerable<string> EntryPoints() => NativeImports.All.Select(NativeImports.EntryPoint);
}
