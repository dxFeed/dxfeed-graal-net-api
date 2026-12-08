// <copyright file="NativeLibrarySearchPathTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The native libraries are looked for only where they may be installed: the native assets of the package, the
/// directory of the assembly and the safe directories of Windows; never the current directory or <c>PATH</c>, where
/// a planted library would load into the process.
/// </summary>
[TestFixture]
public class NativeLibrarySearchPathTest
{
    private const DllImportSearchPath Expected =
        DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories;

    [Test]
    public void TheAssemblyRestrictsTheSearchOfEveryImport()
    {
        var attribute = typeof(DXEndpoint).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Assert.That(attribute, Is.Not.Null, "[assembly: DefaultDllImportSearchPaths] is missing");
        Assert.That(attribute!.Paths, Is.EqualTo(Expected));
    }

    [Test]
    public void NoImportWidensTheSearch()
    {
        var widened = NativeImports.All
            .Where(import => import.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>() is { } attribute
                             && attribute.Paths != Expected)
            .Select(NativeImports.Describe)
            .ToList();

        Assert.That(widened, Is.Empty, "Imports with search paths of their own");
    }
}
