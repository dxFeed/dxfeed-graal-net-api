// <copyright file="OnDemandServiceTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.ErrorHandling;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Checks access to the on-demand service, its state and its controls without an on-demand server
/// (see <see cref="OnDemandTesting"/>).
/// </summary>
[TestFixture]
[NonParallelizable]
public class OnDemandServiceTest
{
    private static readonly DateTimeOffset ReplayTime = OnDemandTesting.ReplayTime;

    [Test]
    public void GetInstanceGivesTheServiceOfTheDefaultOnDemandFeedEndpoint()
    {
        var service = OnDemandService.GetInstance();

        Assert.Multiple(() =>
        {
            Assert.That(OnDemandService.GetInstance(), Is.SameAs(service));
            Assert.That(service.Endpoint, Is.SameAs(DXEndpoint.GetInstance(Role.OnDemandFeed)));
        });
    }

    [TestCase(Role.OnDemandFeed)]
    [TestCase(Role.Feed)]
    public void EachEndpointHasOneService(Role role)
    {
        using var first = Create(role);
        using var second = Create(role);

        var service = OnDemandService.GetInstance(first);

        Assert.Multiple(() =>
        {
            Assert.That(service.Endpoint, Is.SameAs(first));
            Assert.That(OnDemandService.GetInstance(first), Is.SameAs(service));
            Assert.That(OnDemandService.GetInstance(second), Is.Not.SameAs(service));
            Assert.That(OnDemandService.GetInstance(second).Endpoint, Is.SameAs(second));
        });
    }

    [Test]
    public void GetInstanceOfNullThrows() =>
        Assert.Throws<ArgumentNullException>(() => OnDemandService.GetInstance(null!));

    [TestCase(Role.Publisher)]
    [TestCase(Role.StreamFeed)]
    [TestCase(Role.StreamPublisher)]
    [TestCase(Role.LocalHub)]
    public void GetInstanceOfAnEndpointWithAnotherRoleThrows(Role role)
    {
        using var endpoint = Create(role);

        Assert.Throws<ArgumentException>(() => OnDemandService.GetInstance(endpoint));
    }

    [Test]
    public void AFreshServiceIsNotReplaying()
    {
        using var endpoint = Create(Role.OnDemandFeed);
        var service = OnDemandService.GetInstance(endpoint);

        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplaySupported, Is.False);
            Assert.That(service.IsReplay, Is.False);
            Assert.That(service.IsClear, Is.False);
            Assert.That(service.Speed, Is.Zero);
            Assert.That(service.Time, Is.EqualTo(DateTimeOffset.FromUnixTimeMilliseconds(0)));
        });
    }

    [Test]
    public void WithoutAnOnDemandAddressOnlyTheNoOpControlsSucceed()
    {
        using var endpoint = Create(Role.OnDemandFeed);
        var service = OnDemandService.GetInstance(endpoint);

        Assert.Multiple(() =>
        {
            Assert.Throws<JavaException>(() => service.Replay(ReplayTime));
            Assert.Throws<JavaException>(() => service.Replay(ReplayTime.ToUnixTimeMilliseconds(), 2));
            Assert.DoesNotThrow(() => service.Pause());
            Assert.DoesNotThrow(() => service.StopAndResume());
            Assert.DoesNotThrow(() => service.SetSpeed(0));
            Assert.Throws<JavaException>(() => service.SetSpeed(1));
            Assert.Throws<JavaException>(() => service.SetSpeed(-1));
            Assert.That(service.IsReplay, Is.False);
        });
    }

    [Test]
    public void TheControlsDriveTheReplayState()
    {
        using var endpoint = Create(Role.OnDemandFeed);
        var service = OnDemandTesting.ConnectedService(endpoint);

        service.Replay(ReplayTime, 2);
        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplay, Is.True);
            Assert.That(service.IsClear, Is.False);
            Assert.That(service.Speed, Is.EqualTo(2));
            Assert.That(service.Time, Is.GreaterThanOrEqualTo(ReplayTime));
        });

        service.Pause();
        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplay, Is.True);
            Assert.That(service.Speed, Is.Zero);
        });

        service.SetSpeed(1);
        Assert.That(service.Speed, Is.EqualTo(1));

        Assert.Throws<JavaException>(() => service.SetSpeed(-1));
        Assert.That(service.Speed, Is.EqualTo(1));

        service.StopAndClear();
        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplay, Is.False);
            Assert.That(service.IsClear, Is.True);
            Assert.That(service.Speed, Is.Zero);
            Assert.That(service.Time, Is.GreaterThanOrEqualTo(ReplayTime));
        });

        service.StopAndResume();
        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplay, Is.False);
            Assert.That(service.IsClear, Is.False);
        });
    }

    [Test]
    public void TheMillisecondReplayStartsAtTheSameTime()
    {
        using var endpoint = Create(Role.OnDemandFeed);
        var service = OnDemandTesting.ConnectedService(endpoint);

        service.Replay(ReplayTime.ToUnixTimeMilliseconds());

        Assert.Multiple(() =>
        {
            Assert.That(service.IsReplay, Is.True);
            Assert.That(service.Speed, Is.EqualTo(1));
            Assert.That(service.Time, Is.GreaterThanOrEqualTo(ReplayTime));
        });
    }

    [Test]
    public void AFeedEndpointReplaysToo()
    {
        using var endpoint = Create(Role.Feed);
        var service = OnDemandTesting.ConnectedService(endpoint);

        service.Replay(ReplayTime);
        Assert.That(service.IsReplay, Is.True);

        service.StopAndResume();
        Assert.That(service.IsReplay, Is.False);
    }

    [Test]
    public void AfterTheEndpointIsClosedTheServiceCannotReplay()
    {
        var endpoint = Create(Role.OnDemandFeed);
        var service = OnDemandTesting.ConnectedService(endpoint);

        endpoint.Close();

        // Only the replay is pinned: whether a stop of a closed service fails depends on the timing of the close.
        Assert.Multiple(() =>
        {
            Assert.That(OnDemandService.GetInstance(endpoint), Is.SameAs(service));
            Assert.Throws<JavaException>(() => service.Replay(ReplayTime));
        });
    }

    [Test]
    public void TheServiceOfAnEndpointClosedBeforeItIsRequestedCannotReplay()
    {
        var endpoint = Create(Role.OnDemandFeed);
        endpoint.Close();

        // The native library either refuses the service of a closed endpoint or gives one that cannot replay.
        OnDemandService service;
        try
        {
            service = OnDemandService.GetInstance(endpoint);
        }
        catch (JavaException)
        {
            return;
        }

        Assert.Multiple(() =>
        {
            Assert.Throws<JavaException>(() => service.Replay(ReplayTime));
            Assert.DoesNotThrow(() => service.PropertyChanged += (_, _) => { });
        });
    }
}
