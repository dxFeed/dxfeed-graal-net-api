// <copyright file="NativeImports.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The <c>[DllImport]</c> declarations of the package, found by reflection.
/// </summary>
internal static class NativeImports
{
    /// <summary>
    /// Gets every method with <c>[DllImport]</c>, whatever its library.
    /// </summary>
    public static IReadOnlyList<MethodInfo> All { get; } =
        typeof(DXEndpoint).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<DllImportAttribute>() != null)
            .ToList();

    /// <summary>
    /// Gets the imports from the native library of the Graal Native SDK (<see cref="ImportInfo.DllName"/>); the
    /// imports from the system libraries are left out.
    /// </summary>
    public static IReadOnlyList<MethodInfo> FromSdk { get; } =
        All.Where(method => method.GetCustomAttribute<DllImportAttribute>()!.Value == ImportInfo.DllName).ToList();

    /// <summary>
    /// Gets the entry point of an import: the name of the native function.
    /// </summary>
    /// <param name="method">The import.</param>
    /// <returns>The entry point.</returns>
    public static string EntryPoint(MethodInfo method) =>
        method.GetCustomAttribute<DllImportAttribute>()!.EntryPoint ?? method.Name;

    /// <summary>
    /// Gets the name of an import for a message: its declaring types and its name.
    /// </summary>
    /// <param name="method">The import.</param>
    /// <returns>The name.</returns>
    public static string Describe(MethodInfo method) =>
        $"{method.DeclaringType!.FullName!.Replace('+', '.')}.{method.Name}";
}
