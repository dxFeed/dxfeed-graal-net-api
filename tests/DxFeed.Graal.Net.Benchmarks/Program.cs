// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using BenchmarkDotNet.Running;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>
/// The entry point: runs the benchmarks that the BenchmarkDotNet command line selects.
/// </summary>
public static class Program
{
    /// <summary>
    /// Runs the benchmarks.
    /// </summary>
    /// <param name="args">The BenchmarkDotNet command line, for example <c>--filter *Snapshot*</c>.</param>
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
