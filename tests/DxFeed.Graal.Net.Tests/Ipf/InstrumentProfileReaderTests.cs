// <copyright file="InstrumentProfileReaderTests.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Net;
using System.Net.Sockets;
using System.Text;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileReaderTests
{
    private const string PasswordMarker = "NotARealPassword";

    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");

    [Test]
    public void ResolveSourceUrl_ShouldReturnUrlFormat_WhenHostPortPatternProvided()
    {
        var address = "host:7777";
        var expectedUrl = "http://host:7777/ipf/all.ipf.gz";

        var result = InstrumentProfileReader.ResolveSourceUrl(address);

        Assert.That(result, Is.EqualTo(expectedUrl));
    }

    [Test]
    public void ResolveSourceUrl_ShouldReturnOriginalAddress_WhenNotHostPortPattern()
    {
        var address = "file.txt";
        var result = InstrumentProfileReader.ResolveSourceUrl(address);

        Assert.That(result, Is.EqualTo(address));
    }

    [Test]
    public void GetLastModified_ShouldReturnLastModificationTime()
    {
        var reader = new InstrumentProfileReader();
        Assert.That(reader.WasComplete(), Is.False);
        reader.ReadFromFile(TestIpf);
        Assert.That(reader.WasComplete(), Is.True);

        var lastFileModified = ((DateTimeOffset)File.GetLastWriteTimeUtc(TestIpf)).ToUnixTimeMilliseconds();
        Assert.That(reader.GetLastModified(), Is.EqualTo(lastFileModified));
    }

    [Test]
    public void ReadFromFile_ShouldReturnCorrectsProfiles()
    {
        var reader = new InstrumentProfileReader();
        var profiles = reader.ReadFromFile(TestIpf);
        Assert.That(profiles, Has.Count.EqualTo(31));

        var profile = profiles.Find(profile => profile.Symbol.Equals("AAPL", StringComparison.Ordinal));
        Assert.That(profile, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(profile.Description, Is.EqualTo("Apple Inc. - Common Stock"));
            Assert.That(profile.Country, Is.EqualTo("US"));
            Assert.That(profile.OPOL, Is.EqualTo("XNAS"));
            Assert.That(profile.Exchanges, Is.EqualTo("ARCX;BATS;BATY;EDGA;EDGX;IEXG;LTSE;MEMX;MPRL;XADF;XASE;XBOS;XCHI;XCIS;XNAS;XNYS;XPSX"));
            Assert.That(profile.Currency, Is.EqualTo("USD"));
            Assert.That(profile.GetField("SUBTYPES"), Is.EqualTo("Common Share;"));
        });
    }

    [TestCase("404 Not Found")]
    [TestCase("401 Unauthorized")]
    public void FailedReadDoesNotShowThePasswordOfItsAddress(string status)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _ = Task.Run(() => AnswerEveryRequest(listener, status));
            var address = $"http://reader:{PasswordMarker}@127.0.0.1:{port}/all.ipf";

            var exception = Assert.Catch(() => new InstrumentProfileReader().ReadFromFile(address));

            // Boolean checks on purpose: a failed string constraint would print the exception text with the password.
#pragma warning disable NUnit2011
            Assert.Multiple(() =>
            {
                Assert.That(exception, Is.TypeOf<JavaException>());
                Assert.That(exception!.ToString().Contains(PasswordMarker), Is.False);
                Assert.That(exception.ToString().Contains("http://****@127.0.0.1"), Is.True);
            });
#pragma warning restore NUnit2011
        }
        finally
        {
            listener.Stop();
        }
    }

    // The HTTP client of Java rejects a header with a line break before it connects, and its error shows the header.
    [TestCase("http", "Bearer", PasswordMarker + "\n")]
    [TestCase("http", "Bearer", PasswordMarker + "\r\n")]
    [TestCase("http", "Bearer", "\n" + PasswordMarker)]
    [TestCase("http", "Bearer", PasswordMarker + "\n" + PasswordMarker)]
    [TestCase("http", "Bearer", PasswordMarker + "\r\n" + PasswordMarker)]
    [TestCase("http", "Bearer", PasswordMarker + "\n" + PasswordMarker + "\r\n" + PasswordMarker)]
    [TestCase("http", "Bearer", PasswordMarker + " " + PasswordMarker + "\n")]
    [TestCase("http", "Custom", "a=" + PasswordMarker + ", b=" + PasswordMarker + "\n")]
    [TestCase("https", "Bearer", PasswordMarker + "\n")]
    public void FailedReadDoesNotShowATokenWithALineBreak(string protocol, string scheme, string value)
    {
        var token = AuthToken.CreateCustomToken(scheme, value);

        var exception = Assert.Catch(() => new InstrumentProfileReader().ReadFromFile($"{protocol}://127.0.0.1:1/x.ipf", token));

        // Boolean checks on purpose: a failed string constraint would print the exception text with the token.
#pragma warning disable NUnit2011
        Assert.Multiple(() =>
        {
            Assert.That(exception, Is.TypeOf<JavaException>());
            Assert.That(exception!.Message.Contains(PasswordMarker), Is.False);
            Assert.That(exception.ToString().Contains(PasswordMarker), Is.False);
            Assert.That(((JavaException)exception).JavaStackTrace!.Contains(PasswordMarker), Is.False);
            Assert.That(exception.Message.Contains("header value: ****"), Is.True);
            Assert.That(((JavaException)exception).JavaStackTrace!.Contains("\tat "), Is.True);
        });
#pragma warning restore NUnit2011
    }

    [Test]
    public void ReadFromFileWithCredentialsOrATokenReadsTheSameFile()
    {
        // A local file ignores the credentials.
        var withUser = new InstrumentProfileReader();
        var withToken = new InstrumentProfileReader();
        var withoutToken = new InstrumentProfileReader();

        Assert.Multiple(() =>
        {
            Assert.That(withoutToken.ReadFromFile(TestIpf, (AuthToken?)null), Has.Count.EqualTo(31));
            Assert.That(withoutToken.WasComplete(), Is.True);
            Assert.That(withUser.ReadFromFile(TestIpf, "user", "secret"), Has.Count.EqualTo(31));
            Assert.That(withUser.WasComplete(), Is.True);
            Assert.That(withToken.ReadFromFile(TestIpf, AuthToken.CreateBearerToken("token")), Has.Count.EqualTo(31));
            Assert.That(withToken.WasComplete(), Is.True);
        });
    }

    [Test]
    public void ReaderBeforeReadingWasNotComplete() =>
        Assert.That(new InstrumentProfileReader().WasComplete(), Is.False);

    private static void AnswerEveryRequest(TcpListener listener, string status)
    {
        var response = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        try
        {
            while (true)
            {
                using var client = listener.AcceptTcpClient();
                var stream = client.GetStream();
                _ = stream.Read(new byte[8192], 0, 8192);
                stream.Write(response, 0, response.Length);
            }
        }
        catch (SocketException)
        {
            // The listener is stopped.
        }
        catch (ObjectDisposedException)
        {
            // The listener is stopped.
        }
    }
}
