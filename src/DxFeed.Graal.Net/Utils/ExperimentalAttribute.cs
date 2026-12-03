// <copyright file="ExperimentalAttribute.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if !NET8_0_OR_GREATER

// The attribute comes with .NET 8. The compiler matches it by its full name, so this internal copy gives the
// netstandard2.0 build the same compile-time diagnostic as the net8.0 and later builds.
namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Marks a type or a member as experimental: the compiler reports the diagnostic <see cref="DiagnosticId"/> as an
/// error at each use, until the consumer opts in by suppressing it.
/// A copy of the attribute of .NET 8 for the target frameworks that do not have it.
/// </summary>
[AttributeUsage(
    AttributeTargets.Assembly |
    AttributeTargets.Module |
    AttributeTargets.Class |
    AttributeTargets.Struct |
    AttributeTargets.Enum |
    AttributeTargets.Constructor |
    AttributeTargets.Method |
    AttributeTargets.Property |
    AttributeTargets.Field |
    AttributeTargets.Event |
    AttributeTargets.Interface |
    AttributeTargets.Delegate,
    Inherited = false)]
internal sealed class ExperimentalAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExperimentalAttribute"/> class.
    /// </summary>
    /// <param name="diagnosticId">The id of the diagnostic the compiler reports at each use.</param>
    public ExperimentalAttribute(string diagnosticId) =>
        DiagnosticId = diagnosticId;

    /// <summary>
    /// Gets the id of the diagnostic the compiler reports at each use.
    /// </summary>
    public string DiagnosticId { get; }

    /// <summary>
    /// Gets or sets the URL of the documentation of the diagnostic; <c>{0}</c> stands for <see cref="DiagnosticId"/>.
    /// </summary>
    public string? UrlFormat { get; set; }

    /// <summary>
    /// Gets or sets the message of the diagnostic.
    /// </summary>
    public string? Message { get; set; }
}

#endif
