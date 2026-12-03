// <copyright file="NetTestIsolateTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// The check of the isolate options before the creation and the mapping of a rejection, which need no isolate.
/// </summary>
[TestFixture]
public class NetTestIsolateTest
{
    [TestCase("-Xmx512m")]
    [TestCase("-Xmx1G")]
    [TestCase("-Xms64k")]
    [TestCase("-Xmn2t")]
    [TestCase("-Xss1024")]
    [TestCase("-XX:+PrintGC")]
    [TestCase("-XX:MaxHeapSize=64q")]
    public void WellFormedOptionsPass(string option) =>
        Assert.That(NetTestIsolate.FindMalformedSize(new[] { option }), Is.Null);

    [TestCase("-Xmx64q")]
    [TestCase("-Xmx")]
    [TestCase("-Xms1.5g")]
    [TestCase("-Xmn-1m")]
    [TestCase("-Xss64mb")]
    [TestCase("-Xmxm")]
    [TestCase("-Xmx 64m")]
    public void AMalformedSizeIsFound(string option) =>
        Assert.That(NetTestIsolate.FindMalformedSize(new[] { "-XX:+PrintGC", option, "-Xmx1g" }), Is.EqualTo(option));

    [Test]
    public void AMalformedSizeIsRejectedWithoutCreatingTheIsolate()
    {
        var created = false;
        var stderr = new StringWriter();
        var exit = NetTestIsolate.Apply(new[] { "-Xmx512m", "-Xmx64q" }, stderr, _ => created = true);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(created, Is.False);
            Assert.That(
                stderr.ToString().TrimEnd(),
                Is.EqualTo("NetTest: the isolate rejected one of the options: -Xmx512m -Xmx64q"));
        });
    }

    [Test]
    public void AnArgumentErrorOfTheIsolateIsRejected()
    {
        var stderr = new StringWriter();
        var exit = NetTestIsolate.Apply(
            new[] { "-XX:+NoSuchOption" },
            stderr,
            _ => throw new GraalException(GraalErrorCode.ArgumentParsingFailed));
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(
                stderr.ToString().TrimEnd(),
                Is.EqualTo("NetTest: the isolate rejected one of the options: -XX:+NoSuchOption"));
        });
    }

    [Test]
    public void AnyFailureOfTheCreationWithOptionsIsARejection()
    {
        // A heap the machine cannot reserve fails with another code, but still because of the options.
        var stderr = new StringWriter();
        var exit = NetTestIsolate.Apply(
            new[] { "-Xmx1g" },
            stderr,
            _ => throw new GraalException(GraalErrorCode.AllocationFailed));
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(
                stderr.ToString().TrimEnd(),
                Is.EqualTo("NetTest: the isolate rejected one of the options: -Xmx1g"));
        });
    }

    [Test]
    public void NoOptionsNeitherCreateTheIsolateNorPrint()
    {
        var created = false;
        var stderr = new StringWriter();
        Assert.Multiple(() =>
        {
            Assert.That(NetTestIsolate.Apply(Array.Empty<string>(), stderr, _ => created = true), Is.Zero);
            Assert.That(created, Is.False);
            Assert.That(stderr.ToString(), Is.Empty);
        });
    }

    [Test]
    public void TheOptionsReachTheCreationAsGiven()
    {
        string[]? seen = null;
        var exit = NetTestIsolate.Apply(new[] { "-Xmx512m", "-XX:+PrintGC" }, new StringWriter(), a => seen = a);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.Zero);
            Assert.That(seen, Is.EqualTo(new[] { "-Xmx512m", "-XX:+PrintGC" }));
        });
    }
}

#endif
