// <copyright file="NuamEvents.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Custom;

/// <summary>
/// Nuam events with every field set, and the checks that two of them have the same fields.
/// </summary>
internal static class NuamEvents
{
    public const string Symbol = "SQM";

    // 2026-11-30T12:00:01.123Z.
    public const long Time = 1796040001123L;

    // The source is kept in the high bits of the index, so it is set after the index.
    public static NuamOrder NewOrder() =>
        new(Symbol)
        {
            Index = 7, EventSource = OrderSource.NUAM, Time = Time, Sequence = 3, TimeNanoPart = 456,
            ActionTime = Time - 1000, OrderId = 101, AuxOrderId = 102, Price = 10.5, Size = 100, ExecutedSize = 30,
            Count = 2, TradeId = 103, TradePrice = 10.25, TradeSize = 30, ExchangeCode = 'S',
            OrderSide = Side.Buy, Scope = Scope.Order, Action = OrderAction.New, MarketMaker = "MM",
            ActorId = 1, ParticipantId = 2, SubmitterId = 3, OnBehalfOfSubmitterId = 4,
            ClientOrderId = "ClientOrderId", CustomerAccount = "CustomerAccount", CustomerInfo = "CustomerInfo",
            ExchangeInfo = "weird\u0002\u0001", TimeInForce = NuamTimeInForceType.NumberOfDays, TimeInForceData = 5,
            TriggerOrderBookId = 13, TriggerPrice = 155, TriggerSessionType = 1, OrderType = NuamOrderType.Imbalance,
            OrderQuantity = 100, DisplayQuantity = 20, RefreshQuantity = 40, LeavesQuantity = 50, MatchedQuantity = 10,
        };

    public static NuamTimeAndSale NewTimeAndSale() =>
        new(Symbol)
        {
            Time = Time, Sequence = 5, TimeNanoPart = 789, ExchangeCode = 'S', Price = 100, Size = 10,
            BidPrice = 99.5, AskPrice = 100.5, ExchangeSaleConditions = "ESC", TradeThroughExempt = 'X',
            AggressorSide = Side.Sell, IsSpreadLeg = true, IsValidTick = true, Type = TimeAndSaleType.New,
            Buyer = "buyer", Seller = "seller", TradeId = 2, MatchId = 1,
        };

    public static NuamTrade NewTrade() =>
        new(Symbol)
        {
            Time = Time, Sequence = 4, TimeNanoPart = 321, ExchangeCode = 'S', Price = 10.5, Change = 0.5,
            Size = 100, DayId = 20422, DayVolume = 1000, DayTurnover = 10500, TickDirection = Direction.Up,
            TradeId = 11, TradeStatTime = Time + 1000, LastSignificantPrice = 10.75, LastPriceForAll = 10.5,
            NumberOfTrades = 42, VWAP = 10.6,
        };

    public static void AssertSameOrder(NuamOrder actual, NuamOrder expected) =>
        Assert.Multiple(() =>
        {
            Assert.That(actual.EventSymbol, Is.EqualTo(expected.EventSymbol));
            Assert.That(actual.EventSource, Is.SameAs(expected.EventSource));
            Assert.That(actual.Index, Is.EqualTo(expected.Index));
            Assert.That(actual.TimeSequence, Is.EqualTo(expected.TimeSequence));
            Assert.That(actual.TimeNanoPart, Is.EqualTo(expected.TimeNanoPart));
            Assert.That(actual.ActionTime, Is.EqualTo(expected.ActionTime));
            Assert.That(actual.OrderId, Is.EqualTo(expected.OrderId));
            Assert.That(actual.AuxOrderId, Is.EqualTo(expected.AuxOrderId));
            Assert.That(actual.Price, Is.EqualTo(expected.Price));
            Assert.That(actual.Size, Is.EqualTo(expected.Size));
            Assert.That(actual.ExecutedSize, Is.EqualTo(expected.ExecutedSize));
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            Assert.That(actual.TradeId, Is.EqualTo(expected.TradeId));
            Assert.That(actual.TradePrice, Is.EqualTo(expected.TradePrice));
            Assert.That(actual.TradeSize, Is.EqualTo(expected.TradeSize));
            Assert.That(actual.ExchangeCode, Is.EqualTo(expected.ExchangeCode));
            Assert.That(actual.OrderSide, Is.EqualTo(expected.OrderSide));
            Assert.That(actual.Scope, Is.EqualTo(expected.Scope));
            Assert.That(actual.Action, Is.EqualTo(expected.Action));
            Assert.That(actual.MarketMaker, Is.EqualTo(expected.MarketMaker));
            Assert.That(actual.ActorId, Is.EqualTo(expected.ActorId));
            Assert.That(actual.ParticipantId, Is.EqualTo(expected.ParticipantId));
            Assert.That(actual.SubmitterId, Is.EqualTo(expected.SubmitterId));
            Assert.That(actual.OnBehalfOfSubmitterId, Is.EqualTo(expected.OnBehalfOfSubmitterId));
            Assert.That(actual.ClientOrderId, Is.EqualTo(expected.ClientOrderId));
            Assert.That(actual.CustomerAccount, Is.EqualTo(expected.CustomerAccount));
            Assert.That(actual.CustomerInfo, Is.EqualTo(expected.CustomerInfo));
            Assert.That(actual.ExchangeInfo, Is.EqualTo(expected.ExchangeInfo));
            Assert.That(actual.TimeInForce, Is.EqualTo(expected.TimeInForce));
            Assert.That(actual.TimeInForceData, Is.EqualTo(expected.TimeInForceData));
            Assert.That(actual.TriggerOrderBookId, Is.EqualTo(expected.TriggerOrderBookId));
            Assert.That(actual.TriggerPrice, Is.EqualTo(expected.TriggerPrice));
            Assert.That(actual.TriggerSessionType, Is.EqualTo(expected.TriggerSessionType));
            Assert.That(actual.OrderType, Is.EqualTo(expected.OrderType));
            Assert.That(actual.OrderQuantity, Is.EqualTo(expected.OrderQuantity));
            Assert.That(actual.DisplayQuantity, Is.EqualTo(expected.DisplayQuantity));
            Assert.That(actual.RefreshQuantity, Is.EqualTo(expected.RefreshQuantity));
            Assert.That(actual.LeavesQuantity, Is.EqualTo(expected.LeavesQuantity));
            Assert.That(actual.MatchedQuantity, Is.EqualTo(expected.MatchedQuantity));
        });

    public static void AssertSameTimeAndSale(NuamTimeAndSale actual, NuamTimeAndSale expected) =>
        Assert.Multiple(() =>
        {
            Assert.That(actual.EventSymbol, Is.EqualTo(expected.EventSymbol));
            Assert.That(actual.Index, Is.EqualTo(expected.Index));
            Assert.That(actual.TimeNanoPart, Is.EqualTo(expected.TimeNanoPart));
            Assert.That(actual.ExchangeCode, Is.EqualTo(expected.ExchangeCode));
            Assert.That(actual.Price, Is.EqualTo(expected.Price));
            Assert.That(actual.Size, Is.EqualTo(expected.Size));
            Assert.That(actual.BidPrice, Is.EqualTo(expected.BidPrice));
            Assert.That(actual.AskPrice, Is.EqualTo(expected.AskPrice));
            Assert.That(actual.ExchangeSaleConditions, Is.EqualTo(expected.ExchangeSaleConditions));
            Assert.That(actual.Flags, Is.EqualTo(expected.Flags));
            Assert.That(actual.Buyer, Is.EqualTo(expected.Buyer));
            Assert.That(actual.Seller, Is.EqualTo(expected.Seller));
            Assert.That(actual.TradeId, Is.EqualTo(expected.TradeId));
            Assert.That(actual.MatchId, Is.EqualTo(expected.MatchId));
        });

    public static void AssertSameTrade(NuamTrade actual, NuamTrade expected) =>
        Assert.Multiple(() =>
        {
            Assert.That(actual.EventSymbol, Is.EqualTo(expected.EventSymbol));
            Assert.That(actual.TimeSequence, Is.EqualTo(expected.TimeSequence));
            Assert.That(actual.TimeNanoPart, Is.EqualTo(expected.TimeNanoPart));
            Assert.That(actual.ExchangeCode, Is.EqualTo(expected.ExchangeCode));
            Assert.That(actual.Price, Is.EqualTo(expected.Price));
            Assert.That(actual.Change, Is.EqualTo(expected.Change));
            Assert.That(actual.Size, Is.EqualTo(expected.Size));
            Assert.That(actual.DayId, Is.EqualTo(expected.DayId));
            Assert.That(actual.DayVolume, Is.EqualTo(expected.DayVolume));
            Assert.That(actual.DayTurnover, Is.EqualTo(expected.DayTurnover));
            Assert.That(actual.TickDirection, Is.EqualTo(expected.TickDirection));
            Assert.That(actual.TradeId, Is.EqualTo(expected.TradeId));
            Assert.That(actual.TradeStatTime, Is.EqualTo(expected.TradeStatTime));
            Assert.That(actual.LastSignificantPrice, Is.EqualTo(expected.LastSignificantPrice));
            Assert.That(actual.LastPriceForAll, Is.EqualTo(expected.LastPriceForAll));
            Assert.That(actual.NumberOfTrades, Is.EqualTo(expected.NumberOfTrades));
            Assert.That(actual.VWAP, Is.EqualTo(expected.VWAP));
        });
}
