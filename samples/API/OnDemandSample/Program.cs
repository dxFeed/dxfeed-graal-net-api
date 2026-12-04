using System;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Samples;

internal abstract class Program
{
    // The "Flash Crash" of 2010, in US Eastern Standard Time as the other dxFeed samples give it.
    private static readonly TimeSpan Offset = TimeSpan.FromHours(-5);
    private static readonly DateTimeOffset From = new(2010, 5, 6, 14, 47, 48, Offset);
    private static readonly DateTimeOffset To = new(2010, 5, 6, 14, 48, 2, Offset);
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Demonstrates how to replay the tick-by-tick history of market data with <see cref="OnDemandService"/>:
    /// the quotes of a symbol for a few seconds of the "Flash Crash" of 6 May 2010.
    /// <br/>
    /// Usage: <c>OnDemandSample [&lt;address&gt; [&lt;user&gt; &lt;password&gt;]] [&lt;symbol&gt;]</c>.
    /// The defaults are the public demo service <c>(ondemand:demo.dxfeed.com:7680)</c> with the user and the password
    /// <c>demo</c>, and the symbol <c>ACN</c>. The sample never prints the address, the user or the password.
    /// </summary>
    public static void Main(string[] args)
    {
        var address = args.Length > 0 ? args[0] : "(ondemand:demo.dxfeed.com:7680)";
        var hasCredentials = args.Length >= 3;
        var user = hasCredentials ? args[1] : "demo";
        var password = hasCredentials ? args[2] : "demo";
        var hasSymbol = args.Length == 2 || args.Length >= 4;
        var symbol = hasSymbol ? args[^1] : "ACN";

        using var endpoint = DXEndpoint.NewBuilder()
            .WithRole(DXEndpoint.Role.OnDemandFeed)
            .WithProperty(DXEndpoint.DXEndpointEventTimeProperty, "true")
            .Build();
        endpoint.User(user).Password(password);

        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        subscription.AddEventListener(events =>
        {
            foreach (var e in events)
            {
                Console.WriteLine(e);
            }
        });
        subscription.AddSymbols(symbol);

        var service = OnDemandService.GetInstance(endpoint);
        service.PropertyChanged += (_, e) =>
        {
            if (e is OnDemandPropertyChangedEventArgs { PropertyName: nameof(OnDemandService.IsReplay) } change)
            {
                Console.WriteLine($"Replay: {change.OldValue} -> {change.NewValue}");
            }
        };

        try
        {
            Console.WriteLine("Connecting to the on-demand service");
            endpoint.Connect(address);
            Console.WriteLine($"Replaying {symbol} from {From:yyyy-MM-dd HH:mm:ss zzz} to {To:HH:mm:ss zzz}");
            service.Replay(From);
            var deadline = DateTime.UtcNow + MaxWait;
            while (service.Time < To && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(1000);
                Console.WriteLine($"Replay time: {service.Time.ToOffset(Offset):HH:mm:ss.fff zzz}");
            }

            if (service.Time < To)
            {
                Console.WriteLine("The replay did not reach the end in time: no data came from the on-demand service");
            }

            service.StopAndClear();
        }
        catch (Exception e)
        {
            // The message of an exception may carry the address with its credentials, so only the type is printed.
            Console.WriteLine($"The replay failed: {e.GetType().Name}");
        }
    }
}
