// <copyright file="ImportInfo.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native;

// Every P/Invoke of the library looks for its native library only where it is installed: the native assets of the
// package (the runtime looks there first), the directory of this assembly and the safe directories of Windows (the
// application directory, System32); on Windows never in the current directory or PATH, where a planted file would load.
[assembly: DefaultDllImportSearchPaths(ImportInfo.SearchPaths)]

namespace DxFeed.Graal.Net.Native;

/// <summary>
/// Provides information about imported library.
/// </summary>
internal static class ImportInfo
{
    /// <summary>
    /// Path to imported DLL.
    /// </summary>
    public const string DllName = "DxFeedGraalNativeSdk";

    /// <summary>
    /// The directories where the native libraries are looked for, besides the native assets of the package:
    /// the directory of this assembly and the safe directories of Windows. Not the current directory or <c>PATH</c>.
    /// </summary>
    public const DllImportSearchPath SearchPaths =
        DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories;
}
