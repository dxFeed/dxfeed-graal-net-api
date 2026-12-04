// <copyright file="QdsToolsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Utils;

[TestFixture]
public class QdsToolsTest
{
    // With at least one argument the tools end the whole process, so only the call without arguments runs here.
    [Test]
    public void RunToolWithoutArgumentsPrintsUsageAndReturns() =>
        Assert.DoesNotThrow(() => QdsTools.RunTool(Array.Empty<string>()));
}
