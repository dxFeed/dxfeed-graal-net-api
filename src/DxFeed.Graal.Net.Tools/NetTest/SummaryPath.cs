// <copyright file="SummaryPath.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.IO;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The check of the path of the summary file.
/// </summary>
public static class SummaryPath
{
    /// <summary>
    /// Tells whether a file can be created in the directory of the path (the current directory for a bare file name)
    /// and the path is not a directory. A probe file next to the summary is the only check of the permissions that
    /// works alike on every platform.
    /// </summary>
    /// <param name="path">The path of the summary file.</param>
    /// <returns>True when the summary can be written there.</returns>
    public static bool CanWrite(string path)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory) || Directory.Exists(path))
            {
                return false;
            }

            var probe = path + ".probe";
            var existed = File.Exists(probe);
            using (new FileStream(probe, FileMode.OpenOrCreate, FileAccess.Write))
            {
            }

            if (!existed)
            {
                File.Delete(probe);
            }

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or NotSupportedException)
        {
            return false;
        }
    }
}
