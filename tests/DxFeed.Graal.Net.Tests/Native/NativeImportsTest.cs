// <copyright file="NativeImportsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Keeps the native imports of the package on the <c>dxfg_v4_*</c> functions: the deprecated <c>dxfg_*</c>
/// functions are removed in the Graal Native SDK 4.0.0.
/// </summary>
[TestFixture]
public class NativeImportsTest
{
    /// <summary>
    /// Deprecated functions kept on purpose until the move to the SDK 4.0.0: <c>DXEndpoint.Executor</c> has no
    /// v4 call for a built endpoint, and the legacy publish path is compared with the v4 one.
    /// </summary>
    private static readonly string[] AllowedDeprecated =
    {
        "dxfg_DXEndpoint_executor",
        "dxfg_DXPublisher_publishEvents",
    };

    /// <summary>
    /// Deprecated functions still in use while the move to <c>dxfg_v4_*</c> is in progress.
    /// Each change that moves an area removes its entries; the list must end empty.
    /// </summary>
    private static readonly string[] PendingDeprecated =
    {
        "dxfg_AuthOrderSource_getByIds",
        "dxfg_AuthToken_createBasicToken",
        "dxfg_AuthToken_createBasicToken2",
        "dxfg_AuthToken_createBasicTokenOrNull",
        "dxfg_AuthToken_createBearerToken",
        "dxfg_AuthToken_createBearerTokenOrNull",
        "dxfg_AuthToken_createCustomToken",
        "dxfg_AuthToken_getHttpAuthorization",
        "dxfg_AuthToken_getPassword",
        "dxfg_AuthToken_getScheme",
        "dxfg_AuthToken_getUser",
        "dxfg_AuthToken_getValue",
        "dxfg_AuthToken_valueOf",
        "dxfg_CList_String_release",
        "dxfg_DXEndpoint_Builder_build",
        "dxfg_DXEndpoint_Builder_supportsProperty",
        "dxfg_DXEndpoint_Builder_withProperty",
        "dxfg_DXEndpoint_Builder_withRole",
        "dxfg_DXEndpoint_addStateChangeListener",
        "dxfg_DXEndpoint_awaitNotConnected",
        "dxfg_DXEndpoint_awaitProcessed",
        "dxfg_DXEndpoint_close",
        "dxfg_DXEndpoint_closeAndAwaitTermination",
        "dxfg_DXEndpoint_connect",
        "dxfg_DXEndpoint_disconnect",
        "dxfg_DXEndpoint_disconnectAndClear",
        "dxfg_DXEndpoint_getFeed",
        "dxfg_DXEndpoint_getPublisher",
        "dxfg_DXEndpoint_getState",
        "dxfg_DXEndpoint_newBuilder",
        "dxfg_DXEndpoint_password",
        "dxfg_DXEndpoint_reconnect",
        "dxfg_DXEndpoint_removeStateChangeListener",
        "dxfg_DXEndpoint_user",
        "dxfg_DXFeedEventListener_new",
        "dxfg_DXFeedSubscription_addEventListener",
        "dxfg_DXFeedSubscription_addSymbol",
        "dxfg_DXFeedSubscription_addSymbols",
        "dxfg_DXFeedSubscription_attach",
        "dxfg_DXFeedSubscription_clear",
        "dxfg_DXFeedSubscription_close",
        "dxfg_DXFeedSubscription_detach",
        "dxfg_DXFeedSubscription_getAggregationPeriodMillis",
        "dxfg_DXFeedSubscription_getEventsBatchLimit",
        "dxfg_DXFeedSubscription_getSymbols",
        "dxfg_DXFeedSubscription_isClosed",
        "dxfg_DXFeedSubscription_removeEventListener",
        "dxfg_DXFeedSubscription_removeSymbol",
        "dxfg_DXFeedSubscription_removeSymbols",
        "dxfg_DXFeedSubscription_setAggregationPeriodMillis",
        "dxfg_DXFeedSubscription_setEventsBatchLimit",
        "dxfg_DXFeedSubscription_setSymbols",
        "dxfg_DXFeed_createSubscription",
        "dxfg_DXFeed_createSubscription2",
        "dxfg_DXFeed_getLastEventIfSubscribed",
        "dxfg_DayFilter_getInstance",
        "dxfg_Day_containsTime",
        "dxfg_Day_equals",
        "dxfg_Day_findFirstSession",
        "dxfg_Day_findLastSession",
        "dxfg_Day_findNextDay",
        "dxfg_Day_findPrevDay",
        "dxfg_Day_getDayId",
        "dxfg_Day_getDayOfMonth",
        "dxfg_Day_getDayOfWeek",
        "dxfg_Day_getEndTime",
        "dxfg_Day_getMonthOfYear",
        "dxfg_Day_getResetTime",
        "dxfg_Day_getSessionByTime",
        "dxfg_Day_getSessions",
        "dxfg_Day_getStartTime",
        "dxfg_Day_getYear",
        "dxfg_Day_getYearMonthDay",
        "dxfg_Day_hashCode",
        "dxfg_Day_isHoliday",
        "dxfg_Day_isShortDay",
        "dxfg_Day_isTrading",
        "dxfg_Day_release",
        "dxfg_Day_toString",
        "dxfg_InstrumentProfileCollector_addUpdateListener",
        "dxfg_InstrumentProfileCollector_getLastUpdateTime",
        "dxfg_InstrumentProfileCollector_new",
        "dxfg_InstrumentProfileCollector_removeUpdateListener",
        "dxfg_InstrumentProfileCollector_updateInstrumentProfile2",
        "dxfg_InstrumentProfileCollector_view",
        "dxfg_InstrumentProfileConnection_close",
        "dxfg_InstrumentProfileConnection_createConnection",
        "dxfg_InstrumentProfileConnection_getAddress",
        "dxfg_InstrumentProfileConnection_getLastModified",
        "dxfg_InstrumentProfileConnection_getUpdatePeriod",
        "dxfg_InstrumentProfileConnection_setUpdatePeriod",
        "dxfg_InstrumentProfileConnection_start",
        "dxfg_InstrumentProfileCustomFields_getDateField",
        "dxfg_InstrumentProfileCustomFields_getField",
        "dxfg_InstrumentProfileCustomFields_getNonEmptyFieldNames",
        "dxfg_InstrumentProfileCustomFields_getNumericField",
        "dxfg_InstrumentProfileCustomFields_new",
        "dxfg_InstrumentProfileCustomFields_new3",
        "dxfg_InstrumentProfileCustomFields_setDateField",
        "dxfg_InstrumentProfileCustomFields_setField",
        "dxfg_InstrumentProfileCustomFields_setNumericField",
        "dxfg_InstrumentProfileReader_getLastModified",
        "dxfg_InstrumentProfileReader_new",
        "dxfg_InstrumentProfileReader_readFromFile8",
        "dxfg_InstrumentProfileReader_readFromFile9",
        "dxfg_InstrumentProfileReader_resolveSourceURL",
        "dxfg_InstrumentProfileReader_wasComplete",
        "dxfg_InstrumentProfileUpdateListener_new",
        "dxfg_Iterable_InstrumentProfile_hasNext",
        "dxfg_Iterable_InstrumentProfile_next2",
        "dxfg_JavaObjectHandler_clone",
        "dxfg_JavaObjectHandler_release",
        "dxfg_PriceLevelChecker_validate",
        "dxfg_PriceLevelService_close",
        "dxfg_PriceLevelService_getAuthOrderSource",
        "dxfg_PriceLevelService_getOrders",
        "dxfg_PriceLevelService_getQuotes",
        "dxfg_PriceLevelService_new",
        "dxfg_PropertyChangeListener_new",
        "dxfg_Schedule_downloadDefaults",
        "dxfg_Schedule_findNearestSessionByTime",
        "dxfg_Schedule_getDayById",
        "dxfg_Schedule_getDayByTime",
        "dxfg_Schedule_getDayByYearMonthDay",
        "dxfg_Schedule_getInstance2",
        "dxfg_Schedule_getInstance4",
        "dxfg_Schedule_getInstance5",
        "dxfg_Schedule_getName",
        "dxfg_Schedule_getSessionByTime",
        "dxfg_Schedule_getTimeZone",
        "dxfg_Schedule_getTradingVenues2",
        "dxfg_Schedule_setDefaults",
        "dxfg_SessionFilter_getInstance",
        "dxfg_SessionList_wrapper_release",
        "dxfg_Session_containsTime",
        "dxfg_Session_equals",
        "dxfg_Session_findNextSession",
        "dxfg_Session_findPrevSession",
        "dxfg_Session_getDay",
        "dxfg_Session_getEndTime",
        "dxfg_Session_getStartTime",
        "dxfg_Session_getType",
        "dxfg_Session_hashCode",
        "dxfg_Session_isEmpty",
        "dxfg_Session_isTrading",
        "dxfg_Session_release",
        "dxfg_Session_toString",
        "dxfg_TimeFormat_DEFAULT",
        "dxfg_TimeFormat_GMT",
        "dxfg_TimeFormat_asFullIso",
        "dxfg_TimeFormat_format",
        "dxfg_TimeFormat_getInstance",
        "dxfg_TimeFormat_parse",
        "dxfg_TimeFormat_withMillis",
        "dxfg_TimePeriod_UNLIMITED",
        "dxfg_TimePeriod_ZERO",
        "dxfg_TimePeriod_getNanos",
        "dxfg_TimePeriod_getSeconds",
        "dxfg_TimePeriod_getTime",
        "dxfg_TimePeriod_valueOf",
        "dxfg_TimePeriod_valueOf2",
        "dxfg_TimeZone_getDefault",
        "dxfg_TimeZone_getTimeZone",
        "dxfg_instrument_profile2_list_free",
        "dxfg_symbols_by_order_source_id_map_entry_list_free",
    };

    [Test]
    public void NoDeprecatedImportOutsideTheLists()
    {
        var allowed = new HashSet<string>(AllowedDeprecated.Concat(PendingDeprecated), StringComparer.Ordinal);
        var offenders = DeprecatedEntryPoints()
            .Where(entryPoint => !allowed.Contains(entryPoint))
            .ToList();

        Assert.That(offenders, Is.Empty, "Import the dxfg_v4_* replacement instead of these deprecated functions");
    }

    [Test]
    public void EveryListedImportStillExists()
    {
        var used = new HashSet<string>(DeprecatedEntryPoints(), StringComparer.Ordinal);
        var stale = AllowedDeprecated.Concat(PendingDeprecated)
            .Where(entryPoint => !used.Contains(entryPoint))
            .ToList();

        Assert.That(stale, Is.Empty, "Remove these entries: no import uses them any more");
    }

    [Test]
    public void ImportsAreFound() =>
        Assert.That(EntryPoints(), Does.Contain("dxfg_v4_get_and_clear_thread_exception"));

    private static IEnumerable<string> DeprecatedEntryPoints() =>
        EntryPoints()
            .Where(entryPoint => entryPoint.StartsWith("dxfg_", StringComparison.Ordinal))
            .Where(entryPoint => !entryPoint.StartsWith("dxfg_v4_", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal);

    private static IEnumerable<string> EntryPoints() =>
        typeof(DXEndpoint).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(method => method.GetCustomAttribute<DllImportAttribute>())
            .Where(attribute => attribute != null)
            .Select(attribute => attribute!.EntryPoint ?? string.Empty);
}
