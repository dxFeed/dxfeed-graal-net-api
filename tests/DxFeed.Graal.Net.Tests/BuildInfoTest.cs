// <copyright file="BuildInfoTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Features;

namespace DxFeed.Graal.Net.Tests;

[TestFixture]
public class BuildInfoTest
{
    [Test]
    public void TheBuildInfoOfTheDefaultPackageIsGiven()
    {
        var info = BuildInfo.Get();
        TestContext.Out.WriteLine(info);

        Assert.Multiple(() =>
        {
            Assert.That(info.QdVersion, Does.Match(@"^\d+\.\d+"));
            Assert.That(info.Vendor, Is.Not.Null.And.Not.Empty);
            Assert.That(info.March, Is.Not.Null.And.Not.Empty);
            // The collectors of the Serial GC of native-image, the GC of the default package.
            Assert.That(info.Gc, Does.Contain("young generation scavenger").And.Contain("complete scavenger"));
        });
    }

    [Test]
    public void AnUnknownKeyGivesNull() =>
        Assert.Multiple(() =>
        {
            Assert.That(BuildInfo.GetValue("no_such_key"), Is.Null);
            Assert.That(BuildInfo.GetValue(string.Empty), Is.Null);
        });

    [Test]
    public void AnOldLibraryGivesNotSupportedBeforeTheNativeCall()
    {
        var e = Assert.Throws<NotSupportedException>(() => BuildInfo.Get(new FeatureNative(_ => false)));
        Assert.That(e!.Message, Does.Contain(FeatureNative.BuildInfo).And.Contain("3.19.0"));
    }

    [Test]
    public void ToStringHasEveryValueOnOneLine()
    {
        var info = BuildInfo.Get();
        var text = info.ToString();

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.StartWith("BuildInfo{qdVersion = " + info.QdVersion + ", ").And.EndWith("}"));
            Assert.That(text, Does.Contain(", vendor = " + info.Vendor + ", "));
            Assert.That(text, Does.Contain(", march = " + info.March + ", "));
            Assert.That(text, Does.Contain(", gc = " + info.Gc + "}"));
            Assert.That(text, Does.Not.Contain("\n"));
        });
    }
}
