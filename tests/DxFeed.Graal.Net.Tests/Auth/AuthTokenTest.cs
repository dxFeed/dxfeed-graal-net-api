// <copyright file="AuthTokenTest.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Auth;

[TestFixture]
public class AuthTokenTest
{
    [Test]
    public void ValueOf_ShouldReturnAuthToken_WhenValidStringProvided()
    {
        const string scheme = "Basic";
        const string token = "dXNlcjpwYXNzd29yZA==";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.ValueOf(str);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Basic"));
            Assert.That(authToken.Value, Is.EqualTo("dXNlcjpwYXNzd29yZA=="));
            Assert.That(authToken.User, Is.EqualTo("user"));
            Assert.That(authToken.Password, Is.EqualTo("password"));
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token, "password");
        });
    }

    [Test]
    public void ValueOf_ShouldThrowJavaException_WhenStringIsMalformed()
    {
        Assert.Throws<JavaException>(() => AuthToken.ValueOf("NoSchemeSeparator"));

        // The exception was taken: no stale exception is left on the thread.
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }

    [Test]
    public void CreateBasicToken_ShouldReturnAuthToken_WhenValidUserPasswordProvided()
    {
        const string scheme = "Basic";
        const string userPassword = "user:password";
        const string token = "dXNlcjpwYXNzd29yZA==";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateBasicToken(userPassword);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Basic"));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.EqualTo("user"));
            Assert.That(authToken.Password, Is.EqualTo("password"));
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token, "password");
        });
    }

    [Test]
    public void CreateBasicToken_ShouldReturnAuthToken_WhenValidUserAndPasswordProvided()
    {
        const string scheme = "Basic";
        const string user = "user";
        const string password = "password";
        const string token = "dXNlcjpwYXNzd29yZA==";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateBasicToken(user, password);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Basic"));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.EqualTo("user"));
            Assert.That(authToken.Password, Is.EqualTo("password"));
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token, password);
        });
    }

    [Test]
    public void CreateBasicTokenOrNull_ShouldReturnNull_WhenBothUserAndPasswordAreNullOrEmpty()
    {
        var authToken = AuthToken.CreateBasicTokenOrNull(null, null);
        Assert.That(authToken, Is.Null);

        authToken = AuthToken.CreateBasicTokenOrNull("", "");
        Assert.That(authToken, Is.Null);
    }

    [Test]
    public void CreateBasicTokenOrNull_ShouldReturnAuthToken_WhenValidUserAndPasswordProvided()
    {
        const string scheme = "Basic";
        const string user = "user";
        const string password = "password";
        const string token = "dXNlcjpwYXNzd29yZA==";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateBasicTokenOrNull(user, password);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Basic"));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.EqualTo("user"));
            Assert.That(authToken.Password, Is.EqualTo("password"));
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token, password);
        });
    }

    [Test]
    public void CreateBearerToken_ShouldReturnAuthToken_WhenValidTokenProvided()
    {
        const string scheme = "Bearer";
        const string token = "access_token";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateBearerToken(token);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Bearer"));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.Null);
            Assert.That(authToken.Password, Is.Null);
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token);
        });
    }

    [Test]
    public void CreateBearerTokenOrNull_ShouldReturnNull_WhenTokenIsNullOrEmpty()
    {
        var authToken = AuthToken.CreateBearerTokenOrNull(null);
        Assert.That(authToken, Is.Null);

        authToken = AuthToken.CreateBearerTokenOrNull("");
        Assert.That(authToken, Is.Null);
    }

    [Test]
    public void CreateBearerTokenOrNull_ShouldReturnAuthToken_WhenValidTokenProvided()
    {
        const string scheme = "Bearer";
        const string token = "access_token";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateBearerTokenOrNull(token);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo("Bearer"));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.Null);
            Assert.That(authToken.Password, Is.Null);
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token);
        });
    }

    [Test]
    public void CreateCustomToken_ShouldReturnAuthToken_WhenValidSchemeAndValueProvided()
    {
        const string scheme = "CustomScheme";
        const string token = "custom_value";
        const string str = $"{scheme} {token}";
        var authToken = AuthToken.CreateCustomToken(scheme, token);

        Assert.That(authToken, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(authToken.Scheme, Is.EqualTo(scheme));
            Assert.That(authToken.Value, Is.EqualTo(token));
            Assert.That(authToken.User, Is.Null);
            Assert.That(authToken.Password, Is.Null);
            Assert.That(authToken.HttpAuthorization, Is.EqualTo(str));
            AssertMasked(authToken, scheme, token);
        });
    }

    [Test]
    public void Equals_ShouldReturnTrue_WhenTokensAreEqual()
    {
        var token1 = AuthToken.CreateBasicToken("user", "password");
        var token2 = AuthToken.CreateBasicToken("user", "password");

        Assert.Multiple(() =>
        {
            Assert.That(token1, Is.EqualTo(token2));
            Assert.That(token1.GetHashCode(), Is.EqualTo(token2.GetHashCode()));
        });
    }

    [Test]
    public void Equals_ShouldReturnFalse_WhenTokensAreNotEqual()
    {
        var token1 = AuthToken.CreateBasicToken("user1", "password1");
        var token2 = AuthToken.CreateBasicToken("user2", "password2");

        Assert.Multiple(() =>
        {
            Assert.That(token1, Is.Not.EqualTo(token2));
            Assert.That(token1.GetHashCode(), Is.Not.EqualTo(token2.GetHashCode()));
        });
    }

    [Test]
    public void ToString_ShouldReturnTheSchemeAndAMask()
    {
        var authToken = AuthToken.CreateBasicToken("user", "password");

        AssertMasked(authToken, "Basic", "dXNlcjpwYXNzd29yZA==", "password");
    }

    [Test]
    public void TheDebuggerShowsTheSchemeAndAMaskOnly()
    {
        var display = typeof(AuthToken).GetCustomAttribute<DebuggerDisplayAttribute>();
        Assert.Multiple(() =>
        {
            Assert.That(display?.Value, Is.EqualTo("{Scheme} ****"));
            foreach (var name in new[] { nameof(AuthToken.Value), nameof(AuthToken.Password), nameof(AuthToken.HttpAuthorization) })
            {
                Assert.That(
                    typeof(AuthToken).GetProperty(name)!.GetCustomAttribute<DebuggerBrowsableAttribute>()?.State,
                    Is.EqualTo(DebuggerBrowsableState.Never),
                    name);
            }

            // The handle shows the Java text of the token, which has the credential.
            var nonPublic = typeof(AuthToken).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Cast<MemberInfo>()
                .Concat(typeof(AuthToken).GetProperties(BindingFlags.Instance | BindingFlags.NonPublic));
            foreach (var member in nonPublic)
            {
                Assert.That(
                    member.GetCustomAttribute<DebuggerBrowsableAttribute>()?.State,
                    Is.EqualTo(DebuggerBrowsableState.Never),
                    member.Name);
            }
        });
    }

    // The text of the token is its scheme and a mask: no value, password or Base64 form, also when interpolated.
    private static void AssertMasked(AuthToken authToken, string scheme, params string[] secrets)
    {
        var expected = $"{scheme} ****";
        Assert.Multiple(() =>
        {
            Assert.That(authToken.ToString(), Is.EqualTo(expected));
            Assert.That($"{authToken}", Is.EqualTo(expected));
            foreach (var secret in secrets)
            {
                Assert.That(authToken.ToString(), Does.Not.Contain(secret));
            }
        });
    }
}
