// <copyright file="HistoryEndpointHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.SymbolMappers;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.CandleWebService;

/// <summary>
/// The handle of a history endpoint (<c>dxfg_v4_history_endpoint_t</c>).
/// It holds the credentials of the builder it was built with, so it is never shown to the user.
/// </summary>
internal sealed class HistoryEndpointHandle : JavaHandle
{
    /// <summary>
    /// Requests the events of a type and a symbol within a time range from the service
    /// (<c>dxfg_v4_HistoryEndpoint_getTimeSeries</c>). It blocks the calling thread while the request runs.
    /// </summary>
    /// <param name="symbol">The symbol; its string form is sent to the service.</param>
    /// <param name="fromTime">The start of the range, in milliseconds since the Unix epoch.</param>
    /// <param name="toTime">The end of the range, in milliseconds since the Unix epoch.</param>
    /// <typeparam name="TE">The time series event type.</typeparam>
    /// <returns>The events; the list may be empty.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the request, the reading or the parsing failed.</exception>
    public unsafe List<TE> GetTimeSeries<TE>(object symbol, long fromTime, long toTime)
        where TE : ITimeSeriesEvent
    {
        nint thread = Isolate.CurrentThread;
        var eventCode = EventCodeAttribute.GetEventCode(typeof(TE));
        SafeCall(Import.GetTimeSeries(thread, this, eventCode, symbol, fromTime, toTime, out var events));
        return EventMapper.TakeList<TE>(thread, events);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_getTimeSeries")]
        public static extern unsafe int GetTimeSeries(
            nint thread,
            HistoryEndpointHandle endpoint,
            EventCodeNative eventClazz,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            long fromTime,
            long toTime,
            out ListNative<EventTypeNative>* events);
    }
}
