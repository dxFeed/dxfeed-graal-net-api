// <copyright file="TimeAndSalesStore.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Linq;

namespace TimeAndSalesSample;

/// <summary>
/// Accumulates the transactions of an <c>IndexedTxModel</c> into the rows with the greatest indexes.
/// A later row with the same index replaces the earlier one, a removal erases it, and a snapshot replaces everything.
/// It is not thread-safe: the sample uses it on the UI thread only.
/// </summary>
public sealed class TimeAndSalesStore
{
    private readonly int sizeLimit;
    private readonly SortedDictionary<long, TimeAndSaleRow> rowsByIndex = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeAndSalesStore"/> class.
    /// </summary>
    /// <param name="sizeLimit">The most rows kept after each transaction.</param>
    public TimeAndSalesStore(int sizeLimit) =>
        this.sizeLimit = sizeLimit;

    /// <summary>
    /// Removes all the rows.
    /// </summary>
    public void Clear() =>
        rowsByIndex.Clear();

    /// <summary>
    /// Applies one transaction of the model.
    /// </summary>
    /// <param name="rows">The rows of the transaction.</param>
    /// <param name="isSnapshot">Whether the transaction is a snapshot that replaces all the rows.</param>
    public void Apply(IEnumerable<TimeAndSaleRow> rows, bool isSnapshot)
    {
        if (isSnapshot)
        {
            rowsByIndex.Clear();
        }

        foreach (var row in rows)
        {
            if (row.IsRemove)
            {
                rowsByIndex.Remove(row.IndexValue);
            }
            else
            {
                rowsByIndex[row.IndexValue] = row;
            }
        }

        while (rowsByIndex.Count > sizeLimit)
        {
            rowsByIndex.Remove(rowsByIndex.Keys.First());
        }
    }

    /// <summary>
    /// Gets the rows from the oldest trade to the newest one, as the table shows them; rows of the same time
    /// follow their indexes.
    /// </summary>
    /// <returns>The rows.</returns>
    public List<TimeAndSaleRow> GetRows() =>
        rowsByIndex.Values.OrderBy(r => r.TimeMillis).ThenBy(r => r.IndexValue).ToList();
}
