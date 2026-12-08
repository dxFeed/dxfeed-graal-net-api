// <copyright file="CredentialsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class CredentialsTest
{
    [TestCase(
        "Server returned HTTP response code: 401 for URL: http://demo:pass@127.0.0.1:7777/ipf/all.ipf.gz",
        "Server returned HTTP response code: 401 for URL: http://****@127.0.0.1:7777/ipf/all.ipf.gz")]
    [TestCase("java.io.FileNotFoundException: https://u@host/x.ipf", "java.io.FileNotFoundException: https://****@host/x.ipf")]
    [TestCase("demo:7300[user=demo,password=pass]", "demo:7300[user=****,password=****]")]
    [TestCase("demo:7300[login=key]", "demo:7300[login=****]")]
    [TestCase("demo:7300(token=abc);other", "demo:7300(token=****);other")]
    [TestCase("http://host/path?user=demo&password=pass&q=1", "http://host/path?user=****&password=****&q=1")]
    [TestCase("[PASSWORD = pass]", "[PASSWORD =****]")]
    [TestCase(
        "Cannot read http://a:b@one/x\n\tCaused by: http://c:d@two/y",
        "Cannot read http://****@one/x\n\tCaused by: http://****@two/y")]
    [TestCase("http://u:pa;ss@host/x", "http://****@host/x")]
    [TestCase("http://u:a,b&c(d)?e@host/x", "http://****@host/x")]
    [TestCase("http://u:p@ss@host/x", "http://****@host/x")]
    [TestCase(
        "java.io.IOException: http://host/x?token=abc\n\tat A.b(A.java:1)",
        "java.io.IOException: http://host/x?token=****\n\tat A.b(A.java:1)")]
    [TestCase(
        "http://host/x?user=demo\r\n\tat A.b(A.java:1)",
        "http://host/x?user=****\r\n\tat A.b(A.java:1)")]
    [TestCase("authtoken=abc", "authtoken=****")]
    public void CredentialsAreReplacedByAMask(string text, string expected) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(expected));

    [TestCase("Token is empty")]
    [TestCase("Invalid address: demo:7300")]
    [TestCase("http://host/path?q=1")]
    [TestCase("mail me at someone@host")]
    [TestCase("tcp://h1:7300,tcp://h2:7301")]
    [TestCase("(tcp://h1:7300)(tcp://h2:7301)")]
    [TestCase("demo:7300[tls]")]
    [TestCase("")]
    public void TextWithoutCredentialsStaysAsItIs(string text) =>
        Assert.That(Credentials.Hide(text), Is.EqualTo(text));

    [Test]
    public void NullStaysNull() =>
        Assert.That(Credentials.Hide(null), Is.Null);

    [Test]
    public void JavaExceptionHidesCredentialsInItsMessageAndJavaStackTrace()
    {
        var exception = new JavaException(
            "http://demo:pass@host/x.ipf",
            "java.io.FileNotFoundException",
            "java.io.FileNotFoundException: http://demo:pass@host/x.ipf?token=abc\n\tat Some.method(Some.java:1)\n");

        Assert.Multiple(() =>
        {
            Assert.That(exception.Message, Does.Contain("http://****@host/x.ipf"));
            Assert.That(exception.JavaStackTrace, Does.Contain("http://****@host/x.ipf?token=****\n"));
            Assert.That(exception.JavaStackTrace, Does.Contain("\tat Some.method(Some.java:1)\n"));
            Assert.That(exception.JavaClassName, Is.EqualTo("java.io.FileNotFoundException"));
            Assert.That(exception.ToString(), Does.Not.Contain("pass@"));
        });
    }
}
