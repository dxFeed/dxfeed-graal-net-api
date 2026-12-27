// <copyright file="CredentialFormsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The forms of the credentials that <see cref="Credentials.Hide(string)"/> masks, each at the start, in the middle
/// and at the end of a text and in a multi-line Java stack trace. The secrets are fakes.
/// </summary>
[TestFixture]
public class CredentialFormsTest
{
    // A form of a credential and the same form masked.
    private static readonly (string Text, string Masked)[] Forms =
    {
        // Keys that end with a secret word, any case, with or without a prefix.
        ("username=S3CR3T", "username=****"),
        ("USERNAME=S3CR3T", "USERNAME=****"),
        ("user=S3CR3T", "user=****"),
        ("Login=S3CR3T", "Login=****"),
        ("password=S3CR3T", "password=****"),
        ("keyStorePassword=S3CR3T", "keyStorePassword=****"),
        ("trustStorePassword=S3CR3T", "trustStorePassword=****"),
        ("access_token=S3CR3T", "access_token=****"),
        ("authToken=S3CR3T", "authToken=****"),
        ("TOKEN=S3CR3T", "TOKEN=****"),
        ("apikey=S3CR3T", "apikey=****"),
        ("api_key=S3CR3T", "api_key=****"),
        ("X-Api-Key=S3CR3T", "X-Api-Key=****"),
        ("secret=S3CR3T", "secret=****"),
        ("client_secret=S3CR3T", "client_secret=****"),
        ("authorization=S3CR3T", "authorization=****"),
        ("auth=alice:S3CR3T", "auth=****"),
        ("dxfeed.password=S3CR3T", "dxfeed.password=****"),
        ("-Ddxfeed.password=S3CR3T", "-Ddxfeed.password=****"),
        ("password = S3CR3T", "password =****"),

        // Quoted values end with their quote.
        ("password=\"S3 CR,3T]\"", "password=****"),
        ("password='S3)CR;3T'", "password=****"),

        // A property block: a value ends at "]", or at "," that starts the next property.
        ("host:7300[user=a,password=ab,cd]", "host:7300[user=****,password=****]"),
        ("host:7300[password=a)b;c&d/e f,login=x]", "host:7300[password=****,login=****]"),
        ("host:7300[tls,trustStore=a.jks,trustStorePassword=S3CR3T]", "host:7300[tls,trustStore=a.jks,trustStorePassword=****]"),
        ("host:7300[PASSWORD=S3CR3T,tls=true]", "host:7300[PASSWORD=****,tls=true]"),
        ("host:7300(token=S3,CR]3T)", "host:7300(token=****)"),
        ("(host:7300[login=entitle:S3CR3T])(other:7301)", "(host:7300[login=****])(other:7301)"),

        // A query: a value ends at "&".
        ("http://host/x?user=alice&password=S3(CR)3T;],&q=1", "http://host/x?user=****&password=****&q=1"),
        ("http://host/x?access_token=S3CR3T", "http://host/x?access_token=****"),

        // The user information of an address, with or without a scheme.
        ("http://alice:S3CR3T@host/x", "http://****@host/x"),
        ("https://alice@host/x", "https://****@host/x"),
        ("ws://alice:S3/CR3T@host:1/ws", "ws://****@host:1/ws"),
        ("dxlink:wss://alice:S3:CR@3T@host/ws", "dxlink:wss://****@host/ws"),
        ("http://alice:S3,CR;3T&(x)?@host/x", "http://****@host/x"),
        ("alice:S3CR3T@host:1", "****@host:1"),
        ("tls+alice:S3/CR+3T=@host:1", "tls+****@host:1"),
        ("address=alice:S3CR3T@host:1", "address=****@host:1"),
    };

    // Where a form stands in a text: {0} is the form.
    private static readonly string[] Places =
    {
        "{0}",
        "{0} next",
        "Cannot connect to {0}",
        "Cannot connect to {0} now",
        "java.io.IOException: {0}\n\tat A.b(A.java:1)\n\tat java.base@21/C.d(C.java:2)\n",
        "java.lang.Exception: wrapped\r\nCaused by: {0}\r\n\tat A.b(A.java:1)",
    };

    private static IEnumerable<TestCaseData> FormsInPlaces() =>
        from form in Forms
        from place in Places
        select new TestCaseData(
            string.Format(CultureInfo.InvariantCulture, place, form.Text),
            string.Format(CultureInfo.InvariantCulture, place, form.Masked));

    [TestCaseSource(nameof(FormsInPlaces))]
    public void EveryFormIsMaskedWhereverItStands(string text, string expected) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(expected));

    [Test]
    public void TheMaskIsTheGivenPlaceholder() =>
        Assert.That(
            Credentials.Hide("host:7300[login=S3CR3T] alice:S3CR3T@host:1", "***"),
            Is.EqualTo("host:7300[login=***] ***@host:1"));

    // A value masked before the user information is shorter than the value: the user information is still found.
    [TestCase("http://h/x?token=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA&u:p@h", "http://h/x?token=****@h")]
    [TestCase("?token=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA&u:p@h", "?token=****@h")]
    [TestCase("x?token=abcdefghijkl#a:b@h", "x?token=****@h")]

    // A quote that is not closed ends the value at the line break: the stack frames stay.
    [TestCase("password='S3CR3T\n\tat A.b(A.java:1) 'x'", "password=****\n\tat A.b(A.java:1) 'x'")]

    // A NUL character does not end a value.
    [TestCase("password=S3\0CR3T next", "password=**** next")]
    public void TheMaskingKeepsItsPlace(string text, string expected) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(expected));

    // The error of a Java HTTP client that rejects a header shows its value. The value may have line breaks: it ends
    // with the text, or at the first stack frame.
    [TestCase("Bearer S3CR3T")]
    [TestCase("Bearer S3CR3T\n")]
    [TestCase("Bearer S3CR3T\r\n")]
    [TestCase("Bearer \nS3CR3T")]
    [TestCase("Bearer S3CR3T\nS3CR3T\r\nS3CR3T")]
    [TestCase("Bearer S3CR3T S3CR3T\n\n")]
    [TestCase("Digest a=S3CR3T, b=\"S3CR3T\"\n")]
    [TestCase("Bearer S3CR3T\n\tat S3CR3T")]
    [TestCase("S3CR3T\n")]
    public void TheHeaderValueOfAnHttpErrorIsMasked(string value)
    {
        const string error = "java.lang.IllegalArgumentException: Illegal character(s) in message header value: ";
        const string frames = "\r\n\tat java.base@25.0.5.1/a.B$C.<init>(B.java:1)\r\n\tat a.D.e(Native Method)\r\n";
        const string cause = "java.io.IOException: failed\n\tat a.F.g(F.java:2)\nCaused by: ";
        Assert.Multiple(() =>
        {
            Assert.That(Credentials.Hide(error + value), Is.EqualTo(error + "****"));
            Assert.That(Credentials.Hide(error + value + frames), Is.EqualTo(error + "****" + frames));
            Assert.That(
                Credentials.Hide(cause + error + value + "\n\t... 7 more\n"),
                Is.EqualTo(cause + error + "****\n\t... 7 more\n"));
        });
    }

    [TestCase("Authorization: Bearer S3CR3T", "Authorization: ****")]
    [TestCase("authorization:S3CR3T", "authorization:****")]
    [TestCase("Proxy-Authorization: Basic UzNDUjNU==", "Proxy-Authorization: ****")]
    [TestCase("GET /x\r\nAuthorization: Digest a=S3CR3T, b=S3CR3T\r\nHost: h", "GET /x\r\nAuthorization: ****\r\nHost: h")]
    [TestCase("Authorization:\r\nHost: h", "Authorization:\r\nHost: h")]
    public void TheValueOfAnAuthorizationHeaderIsMasked(string text, string expected) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(expected));

    [Test]
    public void ALongTextIsMaskedInLinearTime()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Credentials.Hide(new string('@', 200_000));
        Credentials.Hide("x://" + string.Concat(Enumerable.Repeat("a@", 100_000)));
        Credentials.Hide(string.Concat(Enumerable.Repeat("password=a ", 20_000)));
        Credentials.Hide("[" + string.Concat(Enumerable.Repeat("password=a,", 20_000)) + "]");
        Credentials.Hide("header value: " + string.Concat(Enumerable.Repeat("a\n\tat b", 50_000)));
        Credentials.Hide("header value: \n" + new string(' ', 200_000));
        Credentials.Hide("Authorization:" + new string(' ', 200_000));
        Credentials.Hide(string.Concat(Enumerable.Repeat("Authorization:\n", 20_000)));
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public void AKeyFarInABlockIsMaskedAsOneOutOfABlock() =>
        Assert.That(
            Credentials.Hide("[" + new string('x', 5000) + ",password=S3CR3T next]"),
            Is.EqualTo("[" + new string('x', 5000) + ",password=**** next]"));

    [TestCase("Quote{AAPL, bid=1.5@Q}")]
    [TestCase("keyStore=a.jks,address=host:7300")]
    [TestCase("a == b")]
    [TestCase("at java.base@21.0.1/java.lang.Thread.run(Thread.java:1583)")]
    [TestCase("com.devexperts.Foo@1a2b3c")]
    [TestCase("user")]
    [TestCase("Token is empty")]
    [TestCase("Bearer authorization failed")]
    public void TextWithoutCredentialsStaysAsItIs(string text) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(text));

    [Test]
    public void TheClassNameOfAJavaExceptionIsMaskedToo()
    {
        var exception = new JavaException("failed", "a.B?token=S3CR3T", null);
        Assert.Multiple(() =>
        {
            Assert.That(exception.JavaClassName, Is.EqualTo("a.B?token=****"));
            Assert.That(exception.ToString(), Does.Not.Contain("S3CR3T"));
        });
    }

    // The native library cuts the first line of the stack trace, up to the line separator of the system. A message
    // with a line break is cut in the middle: the trace starts with the rest of the message.
    [TestCase("header value: Bearer S3CR3T\nS3CR3T", "S3CR3T\n\tat A.b(A.java:1)\n", "\tat A.b(A.java:1)\n")]
    [TestCase("header value: Bearer \nS3CR3T\nS3CR3T", "S3CR3T\nS3CR3T\n\tat A.b(A.java:1)\n", "\tat A.b(A.java:1)\n")]
    [TestCase("header value: Bearer S3CR3T\r\nS3CR3T", "S3CR3T\r\n\tat A.b(A.java:1)\r\n", "\tat A.b(A.java:1)\r\n")]
    [TestCase("header value: Bearer S3CR3T\nS3CR3T", "S3CR3T\n", "header value: ****")]

    // The first line does not end with the line separator, so it is not cut.
    [TestCase(
        "header value: Bearer S3CR3T\nS3CR3T",
        "a.B: header value: Bearer S3CR3T\nS3CR3T\r\n\tat A.b(A.java:1)\r\n",
        "\tat A.b(A.java:1)\r\n")]

    // The trace of any other message stays.
    [TestCase("failed\ntwice", "twice\n\tat A.b(A.java:1)\n", "twice\n\tat A.b(A.java:1)\n")]
    [TestCase("failed\ntwice", "a.B: failed\ntwice\r\n\tat A.b(A.java:1)", "a.B: failed\ntwice\r\n\tat A.b(A.java:1)")]
    [TestCase("failed\n", "\n\tat A.b(A.java:1)\n", "\n\tat A.b(A.java:1)\n")]
    [TestCase("failed", "\tat A.b(A.java:1)\n", "\tat A.b(A.java:1)\n")]
    [TestCase(null, "\tat A.b(A.java:1)\n", "\tat A.b(A.java:1)\n")]
    [TestCase("failed\ntwice", null, null)]
    public void TheStackTraceDoesNotShowTheRestOfAHeaderValue(string? message, string? stackTrace, string? expected)
    {
        var exception = new JavaException(message, "a.B", stackTrace);
        Assert.Multiple(() =>
        {
            Assert.That(exception.JavaStackTrace, Is.EqualTo(expected));
            Assert.That(exception.ToString(), Does.Not.Contain("S3CR3T"));
        });
    }

    [TestCase("127.0.0.1:1\0[login=S3CR3T]")]
    [TestCase("AAPL\0,IBM")]
    [TestCase("Bearer S3\0CR3T")]
    public void TheStringMarshalerRejectsANulCharacter(string value) =>
        Assert.Throws<ArgumentException>(() => StringMarshaler.GetInstance(string.Empty).MarshalManagedToNative(value));

    [Test]
    public void AStringWithoutNulPassesTheStringMarshaler()
    {
        var marshaler = StringMarshaler.GetInstance(string.Empty);
        var ptr = marshaler.MarshalManagedToNative("127.0.0.1:1[login=ü]");
        try
        {
            Assert.That(Utf8StringMarshaler.PtrToStringUTF8(ptr), Is.EqualTo("127.0.0.1:1[login=ü]"));
        }
        finally
        {
            marshaler.CleanUpNativeData(ptr);
        }
    }
}
