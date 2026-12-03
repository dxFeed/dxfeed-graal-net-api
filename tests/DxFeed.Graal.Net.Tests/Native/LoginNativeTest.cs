// <copyright file="LoginNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Graal;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the native login handler functions of the loaded library through the default operations, and the gate
/// of the experimental functions through probes.
/// </summary>
[TestFixture]
public class LoginNativeTest
{
    // Never called: no connection selects the handlers of these tests.
    private static readonly LoginHandlerFunc Ignore = (_, _, _, _) => { };

    [Test]
    public void AHandlerWithAnInitialTokenIsCreatedAndReleased()
    {
        var token = AuthToken.CreateBasicToken("user", "password");
        nint thread = IsolateThread.CurrentThread;

        var handler = LoginNative.Default.NewHandler(thread, NewName(), token.Handle, Ignore, default);

        Assert.That(handler, Is.Not.EqualTo((nint)0));
        Assert.DoesNotThrow(() => LoginNative.Default.SetToken(thread, handler, null));
        Assert.DoesNotThrow(() => LoginNative.Default.SetToken(thread, handler, token.Handle));
        Assert.DoesNotThrow(() => LoginNative.Default.ReleaseHandler(thread, handler));
    }

    [Test]
    public void AHandlerWithNoTokenIsCreatedAndReleased()
    {
        nint thread = IsolateThread.CurrentThread;

        var handler = LoginNative.Default.NewHandler(thread, NewName(), null, Ignore, default);

        Assert.That(handler, Is.Not.EqualTo((nint)0));
        Assert.DoesNotThrow(() => LoginNative.Default.ReleaseHandler(thread, handler));
    }

    [Test]
    public void ANameIsUniqueWhileItsHandlerLives()
    {
        nint thread = IsolateThread.CurrentThread;
        var name = NewName();
        var first = LoginNative.Default.NewHandler(thread, name, null, Ignore, default);
        try
        {
            Assert.Throws<JavaException>(() => LoginNative.Default.NewHandler(thread, name, null, Ignore, default));
        }
        finally
        {
            LoginNative.Default.ReleaseHandler(thread, first);
        }

        var second = LoginNative.Default.NewHandler(thread, name, null, Ignore, default);
        LoginNative.Default.ReleaseHandler(thread, second);
    }

    [Test]
    public void ALibraryWithTheAdvancedRevisionOfTheApiPassesTheGate() =>
        Assert.DoesNotThrow(() =>
            LoginNative.RequireSupported(new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision)));

    [Test]
    public void TheLoadedLibraryPassesTheGate() =>
        Assert.DoesNotThrow(() => LoginNative.RequireSupported(FeatureNative.Default));

    [TestCase(0)]
    [TestCase(FeatureNative.AdvancedRevision + 1)]
    public void ALibraryWithAnotherAdvancedRevisionIsNotSupported(int revision)
    {
        var e = Assert.Throws<NotSupportedException>(() =>
            LoginNative.RequireSupported(new FeatureNative(_ => true, () => revision)));
        Assert.That(e!.Message, Does.Contain("3.20.0"));
    }

    [TestCase("main", ExpectedResult = true)]
    [TestCase("dxfeed-net-login-0123456789abcdef", ExpectedResult = true)]
    [TestCase("", ExpectedResult = false)]
    [TestCase("a b", ExpectedResult = false)]
    [TestCase("a\tb", ExpectedResult = false)]
    [TestCase("a[b", ExpectedResult = false)]
    [TestCase("a]b", ExpectedResult = false)]
    [TestCase("a(b", ExpectedResult = false)]
    [TestCase("a)b", ExpectedResult = false)]
    [TestCase("a,b", ExpectedResult = false)]
    public bool ANameFollowsTheRulesOfTheLibrary(string name) =>
        LoginNative.IsValidName(name);

    private static string NewName() =>
        "test-" + Guid.NewGuid().ToString("N");
}
