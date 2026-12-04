using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Samples;

internal abstract class Program
{
    private const int RenewalSeconds = 3;

    /// <summary>
    /// Demonstrates how a login handler gives a connection an auth token whenever the server asks for one, and how the
    /// application renews the token without a restart and without a new address.
    /// <br/>
    /// Usage: <c>LoginHandlerSample [local | &lt;address&gt; &lt;token&gt;] [&lt;symbol&gt;] [&lt;seconds&gt;]</c>.
    /// Without arguments (or with <c>local</c>) the sample starts a publisher on a loopback port that requires a login,
    /// so it runs without a network. The token is the value of an HTTP <c>Authorization</c> header, such as
    /// <c>"Bearer &lt;token&gt;"</c>; the sample never prints it.
    /// </summary>
    public static async Task Main(string[] args)
    {
        var local = args.Length == 0 || args[0] == "local";
        if (!local && args.Length < 2)
        {
            Console.WriteLine("Usage: LoginHandlerSample [local | <address> <token>] [<symbol>] [<seconds>]");
            return;
        }

        var next = local ? 1 : 2;
        var symbol = args.Length > next ? args[next] : "AAPL";
        var seconds = args.Length > next + 1 ? int.Parse(args[next + 1], CultureInfo.InvariantCulture) : 10;

        using var server = local ? new LocalServer(symbol) : null;
        var service = new TokenService(server != null ? server.IssueToken : () => AuthToken.ValueOf(args[1]));

        // The handler has no initial token here, so the first login request of the server calls it. Give the
        // parameters of the lambda their types: a lambda with untyped parameters whose body only throws binds to the
        // other constructor, which takes an async token provider:
        // new LoginHandler(async (string reason, CancellationToken cancellation) => await FetchAsync(cancellation)).
        using var handler = new LoginHandler((LoginRequest request, string reason) =>
        {
            // The callback runs on the thread that reads the connection, which receives nothing until the callback
            // returns. It must not block, so the token is fetched on the thread pool, which then answers the request.
            Console.WriteLine($"Login requested: {reason}");
            _ = AnswerAsync(service, request);
        });

        // The endpoint is declared after the handler, so it is closed before the handler is disposed.
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        subscription.AddEventListener(events =>
        {
            foreach (var e in events)
            {
                Console.WriteLine(e);
            }
        });
        subscription.AddSymbols(symbol);

        // Adds [login=callback:<name>] to the address, so the connection asks this handler for its tokens.
        var address = handler.Address(server != null ? server.Address : args[0]);

        // An address from the command line may carry a user and a password, so the sample prints only its own.
        Console.WriteLine(server != null
            ? $"Connecting to {address}"
            : $"Connecting through the handler {handler.Name}");
        endpoint.Connect(address);

        for (var second = 1; second <= seconds; ++second)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            server?.Publish();
            if (second % RenewalSeconds != 0)
            {
                continue;
            }

            if (server != null)
            {
                // The identity provider issues a new token before the old one expires.
                server.RotatePassword();
            }

            // Renews the token: later connections and later login requests send it without a call to the handler.
            var token = await service.FetchNewAsync(CancellationToken.None);
            if (token == null)
            {
                Console.WriteLine("The token service has no new token: the current one stays");
                continue;
            }

            handler.SetToken(token);
            Console.WriteLine("Token renewed");

            if (server != null)
            {
                // The old token expires: the local server restarts and accepts only the new one, and the connection
                // reconnects with the new token without a call to the handler. The sample does not call Reconnect()
                // here, because the publisher of the sample keeps one session per token and closes a second
                // connection that sends a token it already accepted.
                server.ExpireOldTokens();
                Console.WriteLine("The server accepts only the new token now");
            }
            else
            {
                // Switches the live connection to the new token at once.
                endpoint.Reconnect();
            }
        }
    }

    /// <summary>
    /// Fetches a token for the request and answers it.
    /// </summary>
    private static async Task AnswerAsync(TokenService service, LoginRequest request)
    {
        try
        {
            var token = await service.FetchNewAsync(CancellationToken.None).ConfigureAwait(false);
            if (token == null)
            {
                // Never answer with the token that the server has just rejected: it would be rejected again and ask
                // again. A failed request leaves the connection without data until the server closes it, or until
                // the application sets a new token with SetToken() and calls Reconnect().
                Console.WriteLine("Login failed: no new token");
                request.Fail("no new token");
                return;
            }

            request.Complete(token);
            Console.WriteLine("Login answered with a new token");
        }
        catch (Exception e)
        {
            // The message of an exception may hold a token: print its type only.
            Console.WriteLine($"Login failed: {e.GetType().Name}");
            request.Fail("the token service failed");
        }
    }

    /// <summary>
    /// Stands for the token service of the application, such as an HTTP request to an identity provider: it takes
    /// time, so it never runs in the callback of the handler.
    /// </summary>
    private sealed class TokenService
    {
        private readonly Func<AuthToken> _issue;
        private readonly object _lock = new();
        private AuthToken? _last;

        public TokenService(Func<AuthToken> issue) =>
            _issue = issue;

        /// <summary>
        /// Gets a new token, or <c>null</c> when the service gives the token that the handler already has: the handler
        /// is called again with that token when the server rejected it.
        /// </summary>
        public async Task<AuthToken?> FetchNewAsync(CancellationToken cancellation)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300), cancellation).ConfigureAwait(false);
            var token = _issue();
            lock (_lock)
            {
                if (token.Equals(_last))
                {
                    return null;
                }

                _last = token;
                return token;
            }
        }
    }

    /// <summary>
    /// A publisher on a free loopback port that requires the basic login of the user <c>demo</c>, for a run without a
    /// server. It also stands for the identity provider: it issues the tokens and rotates the password.
    /// </summary>
    private sealed class LocalServer : IDisposable
    {
        private const string User = "demo";

        private readonly object _lock = new();
        private readonly int _port = GetFreePort();
        private readonly string _symbol;
        private string _password = NewPassword();
        private string _newestPassword;
        private DXEndpoint _publisher;
        private double _price = 100;

        public LocalServer(string symbol)
        {
            _symbol = symbol;
            _newestPassword = _password;
            _publisher = Start();
        }

        /// <summary>
        /// Gets the address of the server, with a short reconnect delay so the reconnects of the sample show at once.
        /// </summary>
        public string Address =>
            $"127.0.0.1:{_port}[reconnectDelay=500]";

        /// <summary>
        /// Issues a token of the newest password.
        /// </summary>
        public AuthToken IssueToken()
        {
            lock (_lock)
            {
                return AuthToken.CreateBasicToken(User, _newestPassword);
            }
        }

        /// <summary>
        /// Makes a new password, which the next tokens get; the server still accepts the old one.
        /// </summary>
        public void RotatePassword()
        {
            lock (_lock)
            {
                _newestPassword = NewPassword();
            }
        }

        /// <summary>
        /// Restarts the server on the same port with the newest password, so it no longer accepts the old tokens.
        /// </summary>
        public void ExpireOldTokens()
        {
            _publisher.CloseAndAwaitTermination();
            lock (_lock)
            {
                _password = _newestPassword;
            }

            _publisher = Start();
        }

        public void Publish()
        {
            _price += 0.01;
            _publisher.GetPublisher().PublishEvents(new Quote(_symbol) { BidPrice = _price, AskPrice = _price + 0.01 });
        }

        public void Dispose() =>
            _publisher.Close();

        private static string NewPassword() =>
            Guid.NewGuid().ToString("N");

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
        }

        private DXEndpoint Start() =>
            DXEndpoint.Create(DXEndpoint.Role.Publisher)
                .Connect($":{_port}[bindAddr=127.0.0.1,auth={User}:{_password}]");
    }
}
