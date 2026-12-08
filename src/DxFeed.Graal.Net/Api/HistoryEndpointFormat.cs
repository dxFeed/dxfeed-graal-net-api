// <copyright file="HistoryEndpointFormat.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The format of the data that the candle web service sends to a <see cref="HistoryEndpoint"/>
/// (the <c>format</c> parameter of the request). The endpoint parses each of them into events.
/// </summary>
public enum HistoryEndpointFormat
{
    /// <summary>
    /// The text format of the dxFeed tape files.
    /// </summary>
    Text = 0,

    /// <summary>
    /// The text format of the dxFeed tape files with the values separated by commas.
    /// </summary>
    Csv = 1,

    /// <summary>
    /// The binary format of the dxFeed tape files; the default and the most compact one.
    /// </summary>
    Binary = 2,
}
