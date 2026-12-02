// <copyright file="GlossaryTestUtil.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Glossary;

namespace DxFeed.Graal.Net.Tests.Glossary;

internal static class GlossaryTestUtil
{
    /// <summary>
    /// Runs the action on several threads released together by a barrier and returns every result.
    /// </summary>
    public static T[] RunConcurrently<T>(int threads, Func<T> action)
    {
        using var barrier = new Barrier(threads);
        var tasks = Enumerable.Range(0, threads)
            .Select(_ => Task.Factory.StartNew(
                () =>
                {
                    barrier.SignalAndWait();
                    return action();
                },
                TaskCreationOptions.LongRunning))
            .ToArray();
        return Task.WhenAll(tasks).GetAwaiter().GetResult();
    }

    // The operators are called through these methods, so the tests check the operators themselves.
    public static bool OperatorEquals(AdditionalUnderlyings? left, AdditionalUnderlyings? right) => left == right;

    public static bool OperatorNotEquals(AdditionalUnderlyings? left, AdditionalUnderlyings? right) => left != right;

    /// <summary>
    /// Asserts that the action rejects a NUL character in the named parameter before any native call,
    /// so the exception has no Java inner exception.
    /// </summary>
    public static void AssertNulRejected(TestDelegate action, string paramName)
    {
        var e = Assert.Throws<ArgumentException>(action);
        Assert.Multiple(() =>
        {
            Assert.That(e?.ParamName, Is.EqualTo(paramName));
            Assert.That(e?.InnerException, Is.Null);
        });
    }
}
