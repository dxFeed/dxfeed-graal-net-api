// <copyright file="LoginHandlerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Native.Auth;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// Checks the login handler without a connection: the experimental marking, the names, the addresses, the token and
/// the lifecycle, with the counting native operations where the calls matter.
/// </summary>
[TestFixture]
public class LoginHandlerTest
{
    private static readonly Action<LoginRequest, string> Ignore = (_, _) => { };

    [TestCase(typeof(LoginHandler))]
    [TestCase(typeof(LoginRequest))]
    public void TheTypeIsExperimentalWithItsDiagnosticId(Type type)
    {
        var attribute = type.GetCustomAttributesData().SingleOrDefault(a =>
            a.AttributeType.FullName == "System.Diagnostics.CodeAnalysis.ExperimentalAttribute");

        Assert.That(attribute, Is.Not.Null, "No experimental attribute");
        Assert.Multiple(() =>
        {
            Assert.That(attribute!.ConstructorArguments.Single().Value, Is.EqualTo("DXFEED0001"));
            Assert.That(
                attribute.NamedArguments.Single(a => a.MemberName == "UrlFormat").TypedValue.Value,
                Is.EqualTo("https://github.com/dxFeed/dxfeed-graal-net-api#authentication"));
        });
    }

    [Test]
    public void AnAddressWithoutOptionsGetsABlockWithTheLoginProperty()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.That(handler.Address("host:7300"), Is.EqualTo($"host:7300[login=callback:{handler.Name}]"));
    }

    [Test]
    public void AnAddressWithOptionsGetsTheLoginPropertyAtTheEndOfItsBlock()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.Multiple(() =>
        {
            Assert.That(
                handler.Address("host:7300[reconnectDelay=100]"),
                Is.EqualTo($"host:7300[reconnectDelay=100,login=callback:{handler.Name}]"));
            Assert.That(handler.Address("host:7300[]"), Is.EqualTo($"host:7300[login=callback:{handler.Name}]"));
        });
    }

    [Test]
    public void ADxLinkAddressGetsABlockWithTheLoginProperty()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.That(
            handler.Address("dxlink:wss://host/dxlink-ws"),
            Is.EqualTo($"dxlink:wss://host/dxlink-ws[login=callback:{handler.Name}]"));
    }

    [Test]
    public void ADxLinkAddressWithOptionsGetsTheLoginPropertyAtTheEndOfItsBlock()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.Multiple(() =>
        {
            Assert.That(
                handler.Address("dxlink:wss://host:443/dxlink-ws[reconnectDelay=1]"),
                Is.EqualTo($"dxlink:wss://host:443/dxlink-ws[reconnectDelay=1,login=callback:{handler.Name}]"));
            Assert.That(
                handler.Address("dxlink:ws://127.0.0.1:8080/dxlink-ws"),
                Is.EqualTo($"dxlink:ws://127.0.0.1:8080/dxlink-ws[login=callback:{handler.Name}]"));
        });
    }

    [Test]
    public void ADxLinkAddressWithALoginPropertyIsRejected()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.Throws<ArgumentException>(() => handler.Address("dxlink:wss://host/dxlink-ws[login=callback:other]"));
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase("host:7300[login=entitle:abc]")]
    [TestCase("host:7300[reconnectDelay=100, LOGIN = callback:other]")]
    public void AnEmptyAddressOrOneWithALoginPropertyIsRejected(string address)
    {
        using var handler = new LoginHandler(Ignore);
        Assert.Throws<ArgumentException>(() => handler.Address(address));
    }

    [Test]
    public void ANullAddressIsRejected()
    {
        using var handler = new LoginHandler(Ignore);
        Assert.Throws<ArgumentNullException>(() => handler.Address(null!));
    }

    [Test]
    public void TwoHandlersGetDifferentValidNames()
    {
        using var first = new LoginHandler(Ignore);
        using var second = new LoginHandler((_, _) => Task.FromResult(AuthToken.CreateBearerToken("abc")));
        Assert.Multiple(() =>
        {
            Assert.That(first.Name, Is.Not.EqualTo(second.Name));
            Assert.That(LoginNative.IsValidName(first.Name), Is.True);
            Assert.That(LoginNative.IsValidName(second.Name), Is.True);
        });
    }

    [Test]
    public void ANullCallbackOrProviderIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _ = new LoginHandler((Action<LoginRequest, string>)null!));
        Assert.Throws<ArgumentNullException>(() =>
            _ = new LoginHandler((Func<string, CancellationToken, Task<AuthToken>>)null!));
    }

    [Test]
    public void TheTokenIsSetAndClearedThroughTheNativeHandler()
    {
        var native = new CountingLoginNative();
        using var handler = new LoginHandler(Ignore, AuthToken.CreateBasicToken("user", "password"), native);

        handler.SetToken(AuthToken.CreateBearerToken("abc"));
        handler.SetToken(null);

        Assert.That(native.SetTokens, Is.EqualTo(2));
    }

    [Test]
    public void SetTokenAndAddressThrowAfterDispose()
    {
        var handler = new LoginHandler(Ignore);
        handler.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => handler.SetToken(null));
            Assert.Throws<ObjectDisposedException>(() => handler.Address("host:7300"));
            Assert.That(handler.Name, Is.Not.Empty);
        });
    }

    [Test]
    public void DisposeTwiceReleasesTheNativeHandlerOnce()
    {
        var native = new CountingLoginNative();
        var handler = new LoginHandler(Ignore, null, native);

        handler.Dispose();
        Assert.DoesNotThrow(handler.Dispose);

        Assert.That(native.ReleasedHandlers, Is.EqualTo(1));
    }

    [Test]
    public void DisposeFromFourThreadsAtOnceReleasesTheNativeHandlerOnce()
    {
        var native = new CountingLoginNative();
        var handler = new LoginHandler(Ignore, null, native);
        using var start = new Barrier(4);
        var errors = new ConcurrentQueue<Exception>();

        var threads = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
        {
            try
            {
                start.SignalAndWait();
                handler.Dispose();
            }
            catch (Exception e)
            {
                errors.Enqueue(e);
            }
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.GetType().Name), Is.Empty);
            Assert.That(native.ReleasedHandlers, Is.EqualTo(1));
        });
    }

    [Test]
    public void AHandlerThatIsDroppedWithoutDisposeIsReleasedByTheGc()
    {
        var native = new CountingLoginNative();
        var name = CreateAndDrop(native);

        native.CollectUntil(n => n.ReleasedHandlers >= 1, "the release of the handler");

        Assert.That(native.ReleasedHandlers, Is.EqualTo(1));
        // The release frees the name for a new handler.
        nint thread = DxFeed.Graal.Net.Native.Graal.IsolateThread.CurrentThread;
        var again = LoginNative.Default.NewHandler(thread, name, null, (_, _, _, _) => { }, default);
        LoginNative.Default.ReleaseHandler(thread, again);
    }

    // The callback does not refer to the handler, so nothing keeps the handler alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CreateAndDrop(CountingLoginNative native) =>
        new LoginHandler(Ignore, null, native).Name;
}
