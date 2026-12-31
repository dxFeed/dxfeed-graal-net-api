// <copyright file="FeatureNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the feature check of the native library: the answers of the loaded library through the default instance,
/// and the paths of older libraries through probes, each on a new instance with its own cache.
/// </summary>
[TestFixture]
public class FeatureNativeTest
{
    [Test]
    public void TheLoadedLibrarySupportsRuntimeStatistics() =>
        Assert.That(FeatureNative.Default.IsSupported(FeatureNative.RuntimeStatistics), Is.True);

    [Test]
    public void TheLoadedLibrarySupportsBuildInfo() =>
        Assert.That(FeatureNative.Default.IsSupported(FeatureNative.BuildInfo), Is.True);

    [Test]
    public void AnUnknownFeatureIsNotSupportedAndDoesNotThrow() =>
        Assert.That(FeatureNative.Default.IsSupported("no_such_feature"), Is.False);

    [Test]
    public void AnUnsupportedFeatureThrowsNotSupportedWithTheNameAndVersion()
    {
        var features = new FeatureNative(_ => false);
        var e = Assert.Throws<NotSupportedException>(() => features.Require("runtime_statistics", "3.17.0"));
        Assert.That(e!.Message, Does.Contain("runtime_statistics").And.Contain("3.17.0"));
    }

    [Test]
    public void ASupportedFeatureDoesNotThrow() =>
        Assert.DoesNotThrow(() => new FeatureNative(_ => true).Require("runtime_statistics", "3.17.0"));

    [Test]
    public void ALibraryWithoutTheCheckSupportsNothingAndIsAskedOnce()
    {
        var calls = 0;
        var features = new FeatureNative(_ =>
        {
            ++calls;
            throw new EntryPointNotFoundException("dxfg_v4_system_is_feature_supported");
        });

        Assert.Throws<NotSupportedException>(() => features.Require("runtime_statistics", "3.17.0"));
        Assert.Multiple(() =>
        {
            Assert.That(features.IsSupported("runtime_statistics"), Is.False);
            Assert.That(calls, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnAnswerIsCachedPerName()
    {
        var calls = new List<string>();
        var features = new FeatureNative(name =>
        {
            calls.Add(name);
            return name == "a";
        });

        Assert.Multiple(() =>
        {
            Assert.That(features.IsSupported("a"), Is.True);
            Assert.That(features.IsSupported("b"), Is.False);
            Assert.That(features.IsSupported("a"), Is.True);
            Assert.That(features.IsSupported("b"), Is.False);
            Assert.That(calls, Is.EqualTo(new[] { "a", "b" }));
        });
    }

    [Test]
    public void AFailedCheckIsNotCached()
    {
        var calls = 0;
        var features = new FeatureNative(_ =>
            ++calls == 1 ? throw new JavaException("failure", "java.lang.IllegalStateException", null) : true);

        Assert.Multiple(() =>
        {
            Assert.Throws<JavaException>(() => features.IsSupported("runtime_statistics"));
            Assert.That(features.IsSupported("runtime_statistics"), Is.True);
            Assert.That(calls, Is.EqualTo(2));
        });
    }

    [TestCase(FeatureNative.MessageConnectors)]
    [TestCase(FeatureNative.ConnectionErrors)]
    [TestCase(FeatureNative.MessageConnectorIoStatistics)]
    public void TheLoadedLibrarySupportsTheConnectorFeatures(string name) =>
        Assert.That(FeatureNative.Default.IsSupported(name), Is.True);

    [Test]
    public void TheLoadedLibraryHasTheAdvancedRevisionOfTheApi()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FeatureNative.Default.LibraryAdvancedRevision, Is.EqualTo(FeatureNative.AdvancedRevision));
            Assert.That(FeatureNative.Default.IsExperimentalSupported(FeatureNative.ConnectionErrors), Is.True);
        });
    }

    [Test]
    public void AnotherAdvancedRevisionDisablesTheExperimentalFunctions()
    {
        var features = new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1);
        Assert.That(features.IsExperimentalSupported("connection_errors"), Is.False);
        var e = Assert.Throws<NotSupportedException>(() => features.RequireExperimental("connection_errors", "3.14.0"));
        Assert.That(e!.Message, Does.Contain("connection_errors").And.Contain($"advanced revision {FeatureNative.AdvancedRevision + 1}"));
        Assert.DoesNotThrow(() => features.Require("connection_errors", "3.14.0"));
    }

    [Test]
    public void AnUnsupportedExperimentalFeatureThrowsTheFeatureMessage()
    {
        var features = new FeatureNative(_ => false, () => FeatureNative.AdvancedRevision);
        var e = Assert.Throws<NotSupportedException>(() => features.RequireExperimental("connection_errors", "3.14.0"));
        Assert.Multiple(() =>
        {
            Assert.That(e!.Message, Does.Contain("connection_errors").And.Contain("3.14.0"));
            Assert.That(features.IsExperimentalSupported("connection_errors"), Is.False);
        });
    }

    [Test]
    public void TheRevisionIsReadOnce()
    {
        var calls = 0;
        var features = new FeatureNative(_ => true, () =>
        {
            ++calls;
            return FeatureNative.AdvancedRevision;
        });

        for (var i = 0; i < 10; ++i)
        {
            features.RequireExperimental("connection_errors", "3.14.0");
            Assert.That(features.IsExperimentalSupported("message_connectors"), Is.True);
        }

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void ALibraryWithoutTheRevisionCheckHasNoExperimentalFunctions()
    {
        var features = new FeatureNative(
            _ => true,
            () => throw new EntryPointNotFoundException("dxfg_v4_system_get_advanced_revision"));
        Assert.Multiple(() =>
        {
            Assert.That(features.LibraryAdvancedRevision, Is.EqualTo(0));
            Assert.That(features.IsExperimentalSupported("connection_errors"), Is.False);
        });
    }
}
