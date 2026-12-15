// <copyright file="CandleMapper.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;

namespace DxFeed.Graal.Net.Native.Events.Candles;

/// <summary>
/// The mapper of <see cref="Candle"/> and of its subclasses, which have the same native struct.
/// </summary>
/// <typeparam name="TCandle">The <see cref="Candle"/> or a subclass of it.</typeparam>
internal sealed class CandleMapper<TCandle> : EventTypeMapper<TCandle, CandleNative>
    where TCandle : Candle, new()
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((CandleNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((TCandle)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((CandleNative*)nativeEventType, (TCandle)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseEventType(eventType);

    protected override unsafe TCandle Convert(CandleNative* eventType)
    {
        var candle = new TCandle();
        Fill(eventType, candle);
        return candle;
    }

    protected override unsafe CandleNative* Convert(TCandle eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            EventFlags = eventType.EventFlags,
            Index = eventType.Index,
            Count = eventType.Count,
            Open = eventType.Open,
            High = eventType.High,
            Low = eventType.Low,
            Close = eventType.Close,
            Volume = eventType.Volume,
            VWAP = eventType.VWAP,
            BidVolume = eventType.BidVolume,
            AskVolume = eventType.AskVolume,
            ImpVolatility = eventType.ImpVolatility,
            OpenInterest = eventType.OpenInterest,
        };
        return ptr;
    }

    private static unsafe TCandle Fill(CandleNative* eventType, TCandle candle)
    {
        // Not AssignEventType: the setter of EventSymbol parses the candle symbol anew for every event.
        candle.CandleSymbol = CandleSymbolCache.Get(eventType->EventType.EventSymbol);
        candle.EventTime = eventType->EventType.EventTime;
        candle.EventFlags = eventType->EventFlags;
        candle.Index = eventType->Index;
        candle.Count = eventType->Count;
        candle.Open = eventType->Open;
        candle.High = eventType->High;
        candle.Low = eventType->Low;
        candle.Close = eventType->Close;
        candle.Volume = eventType->Volume;
        candle.VWAP = eventType->VWAP;
        candle.BidVolume = eventType->BidVolume;
        candle.AskVolume = eventType->AskVolume;
        candle.ImpVolatility = eventType->ImpVolatility;
        candle.OpenInterest = eventType->OpenInterest;
        return candle;
    }
}
