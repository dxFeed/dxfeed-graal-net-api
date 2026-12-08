// <copyright file="HistoryEndpointCompression.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The compression of the data that the candle web service sends to a <see cref="HistoryEndpoint"/>
/// (the <c>compression</c> parameter of the request).
/// </summary>
public enum HistoryEndpointCompression
{
    /// <summary>
    /// The data is not compressed.
    /// </summary>
    None = 0,

    /// <summary>
    /// The data is in a zip archive; the default.
    /// </summary>
    Zip = 1,

    /// <summary>
    /// The data is compressed with gzip.
    /// </summary>
    Gzip = 2,
}
