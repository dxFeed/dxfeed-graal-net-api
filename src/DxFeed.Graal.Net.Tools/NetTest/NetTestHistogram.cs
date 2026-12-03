// <copyright file="NetTestHistogram.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Numerics;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The e2e lag histogram of the NetTest summary: the bucket layout and <c>getValueAtPercentile</c> of Java's
/// HdrHistogram 2.1, as far as the tool needs them. The layout is the one of the specification: the lowest value
/// 1 ns, the highest 3600 s and 3 significant digits.
/// </summary>
/// <remarks>Not thread-safe: the owner guards it.</remarks>
public sealed class NetTestHistogram
{
    /// <summary>
    /// The lowest discernible value in nanoseconds.
    /// </summary>
    public const long Lowest = 1;

    /// <summary>
    /// The highest trackable value in nanoseconds: 3600 s.
    /// </summary>
    public const long Highest = 3_600_000_000_000;

    /// <summary>
    /// The number of significant decimal digits.
    /// </summary>
    public const int Digits = 3;

    private readonly int _unitMagnitude;
    private readonly int _subBucketHalfCountMagnitude;
    private readonly long _subBucketCount;
    private readonly long _subBucketHalfCount;
    private readonly long _subBucketMask;
    private readonly int _leadingZeroCountBase;
    private readonly long[] _counts;
    private long _maxValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestHistogram"/> class.
    /// </summary>
    public NetTestHistogram()
    {
        const long largestValueWithSingleUnitResolution = 2 * 1000;
        _unitMagnitude = 63 - BitOperations.LeadingZeroCount((ulong)Math.Max(Lowest, 1));

        // The smallest exponent m with 2^m >= the value.
        var subBucketCountMagnitude = 64 - BitOperations.LeadingZeroCount((ulong)largestValueWithSingleUnitResolution - 1);
        _subBucketHalfCountMagnitude = Math.Max(subBucketCountMagnitude, 1) - 1;
        _subBucketCount = 1L << (_subBucketHalfCountMagnitude + 1);
        _subBucketHalfCount = _subBucketCount / 2;
        _subBucketMask = (_subBucketCount - 1) << _unitMagnitude;
        _leadingZeroCountBase = 64 - _unitMagnitude - _subBucketHalfCountMagnitude - 1;

        var smallestUntrackableValue = _subBucketCount << _unitMagnitude;
        long bucketCount = 1;
        while (smallestUntrackableValue <= Highest)
        {
            smallestUntrackableValue <<= 1;
            bucketCount++;
        }

        _counts = new long[(bucketCount + 1) * _subBucketHalfCount];
    }

    /// <summary>
    /// Gets the number of the recorded values.
    /// </summary>
    public long Count { get; private set; }

    /// <summary>
    /// Gets the highest recorded value, as the highest value equivalent to its bucket, or 0 when empty.
    /// </summary>
    public long Max =>
        _maxValue == 0 ? 0 : HighestEquivalentValue(_maxValue);

    /// <summary>
    /// Records a value: a negative one as 0, one above the highest as the highest.
    /// </summary>
    /// <param name="value">The value in nanoseconds.</param>
    public void Record(long value)
    {
        value = Math.Min(Math.Max(value, 0), Highest);
        _counts[CountsIndex(value)]++;
        Count++;
        if (value > _maxValue)
        {
            _maxValue = value;
        }
    }

    /// <summary>
    /// Adds the counts of another histogram.
    /// </summary>
    /// <param name="other">The other histogram, which stays as it is.</param>
    public void Add(NetTestHistogram other)
    {
        for (var i = 0; i < _counts.Length; i++)
        {
            _counts[i] += other._counts[i];
        }

        Count += other.Count;
        _maxValue = Math.Max(_maxValue, other._maxValue);
    }

    /// <summary>
    /// Counts the recorded values up to each bound, cumulatively, for the buckets of a Prometheus histogram. A value
    /// counts for a bound when the lowest value equivalent to its bucket is not above the bound, so the counts are
    /// exact to the resolution of the histogram (3 significant digits).
    /// </summary>
    /// <param name="boundsNanos">The inclusive bounds in nanoseconds, in ascending order.</param>
    /// <param name="counts">Receives the count up to each bound; as long as the bounds.</param>
    public void CumulativeCounts(ReadOnlySpan<long> boundsNanos, Span<long> counts)
    {
        counts.Clear();
        var bound = 0;
        long total = 0;
        for (var i = 0; i < _counts.Length && bound < boundsNanos.Length; i++)
        {
            if (_counts[i] == 0)
            {
                continue;
            }

            var lowest = LowestEquivalentValue(ValueFromIndex(i));
            while (bound < boundsNanos.Length && lowest > boundsNanos[bound])
            {
                counts[bound++] = total;
            }

            total += _counts[i];
        }

        for (; bound < boundsNanos.Length; bound++)
        {
            counts[bound] = total;
        }
    }

    /// <summary>
    /// Forgets all recorded values.
    /// </summary>
    public void Reset()
    {
        Array.Clear(_counts, 0, _counts.Length);
        Count = 0;
        _maxValue = 0;
    }

    /// <summary>
    /// <c>getValueAtPercentile</c> of HdrHistogram 2.1: the highest value equivalent to the bucket where the count at
    /// the percentile (rounded to the nearest, at least 1) is reached; the lowest equivalent value for the
    /// percentile 0; 0 for an empty histogram.
    /// </summary>
    /// <param name="percentile">The percentile, from 0 to 100; more is taken as 100.</param>
    /// <returns>The value in nanoseconds.</returns>
    public long ValueAtPercentile(double percentile)
    {
        var requested = Math.Min(percentile, 100.0);
        var countAtPercentile = Math.Max((long)((requested / 100.0 * Count) + 0.5), 1);
        long total = 0;
        for (var i = 0; i < _counts.Length; i++)
        {
            total += _counts[i];
            if (total >= countAtPercentile)
            {
                var value = ValueFromIndex(i);
                return percentile == 0.0 ? LowestEquivalentValue(value) : HighestEquivalentValue(value);
            }
        }

        return 0;
    }

    private int BucketIndex(long value) =>
        _leadingZeroCountBase - BitOperations.LeadingZeroCount((ulong)(value | _subBucketMask));

    private long SubBucketIndex(long value, int bucket) =>
        value >> (bucket + _unitMagnitude);

    private int CountsIndex(long value)
    {
        var bucket = BucketIndex(value);
        var bucketBaseIndex = (long)(bucket + 1) << _subBucketHalfCountMagnitude;
        return (int)(bucketBaseIndex + SubBucketIndex(value, bucket) - _subBucketHalfCount);
    }

    private long ValueFromIndex(int index)
    {
        long bucket = (index >> _subBucketHalfCountMagnitude) - 1;
        var subBucket = (index & (_subBucketHalfCount - 1)) + _subBucketHalfCount;
        if (bucket < 0)
        {
            subBucket -= _subBucketHalfCount;
            bucket = 0;
        }

        return subBucket << (int)(bucket + _unitMagnitude);
    }

    private long LowestEquivalentValue(long value)
    {
        var bucket = BucketIndex(value);
        return SubBucketIndex(value, bucket) << (bucket + _unitMagnitude);
    }

    private long HighestEquivalentValue(long value)
    {
        var bucket = BucketIndex(value);
        var adjustedBucket = SubBucketIndex(value, bucket) >= _subBucketCount ? bucket + 1 : bucket;
        return LowestEquivalentValue(value) + (1L << (_unitMagnitude + adjustedBucket)) - 1;
    }
}
