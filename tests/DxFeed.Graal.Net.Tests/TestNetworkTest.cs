// <copyright file="TestNetworkTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// Checks the network helpers of the tests.
/// </summary>
[TestFixture]
public class TestNetworkTest
{
    [Test]
    public void GeneratorsCreatedAtOnceChooseDifferentPorts()
    {
        // Created in the same clock tick, like the generators of two test hosts that start together. With a seed from
        // the clock (new Random() on .NET Framework), both give the same sequence.
        var first = TestNetwork.NewRandom();
        var second = TestNetwork.NewRandom();

        Assert.That(Sequence(second), Is.Not.EqualTo(Sequence(first)));
    }

    private static int[] Sequence(Random random) =>
        Enumerable.Range(0, 8).Select(_ => random.Next()).ToArray();
}
