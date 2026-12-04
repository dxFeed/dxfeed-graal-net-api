// <copyright file="OnDemandServiceHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.OnDemand;

/// <summary>
/// The handle of an on-demand service (<c>dxfg_v4_on_demand_service_t</c>).
/// Every method throws <see cref="ErrorHandling.JavaException"/> if the native call failed.
/// </summary>
internal sealed class OnDemandServiceHandle : JavaHandle
{
    /// <summary>
    /// Returns the service of an endpoint with the role <c>Feed</c> or <c>OnDemandFeed</c>.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <returns>The service.</returns>
    public static OnDemandServiceHandle GetInstance(DXEndpointHandle endpoint) =>
        SafeCall(Import.GetInstanceByEndpoint(CurrentThread, endpoint, out var service), service);

    public bool IsReplaySupported() =>
        SafeCall(Import.IsReplaySupported(CurrentThread, this, out var value), value) != 0;

    public bool IsReplay() =>
        SafeCall(Import.IsReplay(CurrentThread, this, out var value), value) != 0;

    public bool IsClear() =>
        SafeCall(Import.IsClear(CurrentThread, this, out var value), value) != 0;

    public long GetTime() =>
        SafeCall(Import.GetTime(CurrentThread, this, out var value), value);

    public double GetSpeed() =>
        SafeCall(Import.GetSpeed(CurrentThread, this, out var value), value);

    public void Replay(long time) =>
        SafeCall(Import.Replay(CurrentThread, this, time));

    public void Replay(long time, double speed) =>
        SafeCall(Import.ReplayWithSpeed(CurrentThread, this, time, speed));

    public void Pause() =>
        SafeCall(Import.Pause(CurrentThread, this));

    public void StopAndResume() =>
        SafeCall(Import.StopAndResume(CurrentThread, this));

    public void StopAndClear() =>
        SafeCall(Import.StopAndClear(CurrentThread, this));

    public void SetSpeed(double speed) =>
        SafeCall(Import.SetSpeed(CurrentThread, this, speed));

    public void AddPropertyChangeListener(OnDemandPropertyChangeListenerHandle listener) =>
        SafeCall(Import.AddPropertyChangeListener(CurrentThread, this, listener));

    /// <summary>
    /// Removes a listener. It does not wait for a call in progress.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void RemovePropertyChangeListener(OnDemandPropertyChangeListenerHandle listener) =>
        SafeCall(Import.RemovePropertyChangeListener(CurrentThread, this, listener));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_getInstanceByEndpoint")]
        public static extern int GetInstanceByEndpoint(
            nint thread,
            DXEndpointHandle endpoint,
            out OnDemandServiceHandle service);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_isReplaySupported")]
        public static extern int IsReplaySupported(nint thread, OnDemandServiceHandle service, out int value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_isReplay")]
        public static extern int IsReplay(nint thread, OnDemandServiceHandle service, out int value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_isClear")]
        public static extern int IsClear(nint thread, OnDemandServiceHandle service, out int value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_getTime")]
        public static extern int GetTime(nint thread, OnDemandServiceHandle service, out long value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_getSpeed")]
        public static extern int GetSpeed(nint thread, OnDemandServiceHandle service, out double value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_replay")]
        public static extern int Replay(nint thread, OnDemandServiceHandle service, long time);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_replayWithSpeed")]
        public static extern int ReplayWithSpeed(nint thread, OnDemandServiceHandle service, long time, double speed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_pause")]
        public static extern int Pause(nint thread, OnDemandServiceHandle service);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_stopAndResume")]
        public static extern int StopAndResume(nint thread, OnDemandServiceHandle service);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_stopAndClear")]
        public static extern int StopAndClear(nint thread, OnDemandServiceHandle service);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_setSpeed")]
        public static extern int SetSpeed(nint thread, OnDemandServiceHandle service, double speed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_addPropertyChangeListener")]
        public static extern int AddPropertyChangeListener(
            nint thread,
            OnDemandServiceHandle service,
            OnDemandPropertyChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandService_removePropertyChangeListener")]
        public static extern int RemovePropertyChangeListener(
            nint thread,
            OnDemandServiceHandle service,
            OnDemandPropertyChangeListenerHandle listener);
    }
}
