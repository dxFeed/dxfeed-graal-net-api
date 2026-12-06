// <copyright file="OrderBookModelHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Feed;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Models;

/// <summary>
/// A handle of a Java <c>OrderBookModel</c> (<c>dxfg_v4_OrderBookModel_*</c>). Like the Java model, it is not
/// thread-safe apart from attach, detach and close: the caller serializes the other calls.
/// </summary>
internal sealed unsafe class OrderBookModelHandle : JavaHandle
{
    private OrderBookModelHandle(IntPtr handle)
        : base(handle)
    {
    }

    /// <summary>
    /// Creates a model with the filter ALL, the lot size 1 and no symbol (<c>dxfg_v4_OrderBookModel_new</c>).
    /// </summary>
    /// <returns>The handle of the new model.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static OrderBookModelHandle Create() =>
        new(SafeCall(Import.New(CurrentThread, out var model), model));

    /// <summary>
    /// Attaches the model to the feed (<c>dxfg_v4_OrderBookModel_attach</c>).
    /// </summary>
    /// <param name="feed">The handle of the feed.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void Attach(FeedHandle* feed) =>
        SafeCall(Import.Attach(CurrentThread, this, feed));

    /// <summary>
    /// Detaches the model from the feed (<c>dxfg_v4_OrderBookModel_detach</c>).
    /// </summary>
    /// <param name="feed">The handle of the feed.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void Detach(FeedHandle* feed) =>
        SafeCall(Import.Detach(CurrentThread, this, feed));

    /// <summary>
    /// Closes the model: it is detached from all feeds and has no listeners (<c>dxfg_v4_OrderBookModel_close</c>).
    /// </summary>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void CloseModel() =>
        SafeCall(Import.Close(CurrentThread, this));

    /// <summary>
    /// Returns the executor that calls the listeners (<c>dxfg_v4_OrderBookModel_getExecutor</c>).
    /// </summary>
    /// <returns>The executor, or <c>null</c> if the model uses the default executor of the feed.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public ExecutorHandle? GetExecutor()
    {
        var executor = SafeCall(Import.GetExecutor(CurrentThread, this, out var handle), handle);
        return executor == IntPtr.Zero ? null : new ExecutorHandle(executor);
    }

    /// <summary>
    /// Sets the executor that calls the listeners (<c>dxfg_v4_OrderBookModel_setExecutor</c>).
    /// </summary>
    /// <param name="executor">The executor.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void SetExecutor(ExecutorHandle executor) =>
        SafeCall(Import.SetExecutor(CurrentThread, this, executor));

    /// <summary>
    /// Clears the symbol and the orders (<c>dxfg_v4_OrderBookModel_clear</c>).
    /// </summary>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void Clear() =>
        SafeCall(Import.Clear(CurrentThread, this));

    /// <summary>
    /// Returns the filter (<c>dxfg_v4_OrderBookModel_getFilter</c>).
    /// </summary>
    /// <returns>The value of <c>dxfg_v4_order_book_model_filter_t</c>.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public int GetFilter() =>
        SafeCall(Import.GetFilter(CurrentThread, this, out var filter), filter);

    /// <summary>
    /// Sets the filter (<c>dxfg_v4_OrderBookModel_setFilter</c>).
    /// </summary>
    /// <param name="filter">The value of <c>dxfg_v4_order_book_model_filter_t</c>.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void SetFilter(int filter) =>
        SafeCall(Import.SetFilter(CurrentThread, this, filter));

    /// <summary>
    /// Returns the symbol (<c>dxfg_v4_OrderBookModel_getSymbol</c>).
    /// </summary>
    /// <returns>The symbol, or <c>null</c> if the model has none.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public string? GetSymbol() =>
        SafeCall(Import.GetSymbol(CurrentThread, this, out var symbol), symbol);

    /// <summary>
    /// Sets the symbol (<c>dxfg_v4_OrderBookModel_setSymbol</c>).
    /// </summary>
    /// <param name="symbol">The symbol, or <c>null</c> to remove it with the orders.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void SetSymbol(string? symbol) =>
        SafeCall(Import.SetSymbol(CurrentThread, this, symbol));

    /// <summary>
    /// Returns the lot size (<c>dxfg_v4_OrderBookModel_getLotSize</c>).
    /// </summary>
    /// <returns>The lot size.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public int GetLotSize() =>
        SafeCall(Import.GetLotSize(CurrentThread, this, out var lotSize), lotSize);

    /// <summary>
    /// Sets the lot size (<c>dxfg_v4_OrderBookModel_setLotSize</c>).
    /// </summary>
    /// <param name="lotSize">The lot size, 1 or greater.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void SetLotSize(int lotSize) =>
        SafeCall(Import.SetLotSize(CurrentThread, this, lotSize));

    /// <summary>
    /// Returns the live list of the buy orders (<c>dxfg_v4_OrderBookModel_getBuyOrders</c>).
    /// </summary>
    /// <returns>A new handle of the list.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public ObservableListModelHandle GetBuyOrders() =>
        new(SafeCall(Import.GetBuyOrders(CurrentThread, this, out var list), list));

    /// <summary>
    /// Returns the live list of the sell orders (<c>dxfg_v4_OrderBookModel_getSellOrders</c>).
    /// </summary>
    /// <returns>A new handle of the list.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public ObservableListModelHandle GetSellOrders() =>
        new(SafeCall(Import.GetSellOrders(CurrentThread, this, out var list), list));

    /// <summary>
    /// Adds the listener (<c>dxfg_v4_OrderBookModel_addListener</c>).
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void AddListener(OrderBookModelListenerHandle listener) =>
        SafeCall(Import.AddListener(CurrentThread, this, listener));

    /// <summary>
    /// Removes the listener (<c>dxfg_v4_OrderBookModel_removeListener</c>).
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void RemoveListener(OrderBookModelListenerHandle listener) =>
        SafeCall(Import.RemoveListener(CurrentThread, this, listener));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_new")]
        public static extern int New(nint thread, out nint model);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_attach")]
        public static extern int Attach(nint thread, OrderBookModelHandle model, FeedHandle* feed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_detach")]
        public static extern int Detach(nint thread, OrderBookModelHandle model, FeedHandle* feed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_close")]
        public static extern int Close(nint thread, OrderBookModelHandle model);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getExecutor")]
        public static extern int GetExecutor(nint thread, OrderBookModelHandle model, out nint executor);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_setExecutor")]
        public static extern int SetExecutor(nint thread, OrderBookModelHandle model, ExecutorHandle executor);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_clear")]
        public static extern int Clear(nint thread, OrderBookModelHandle model);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getFilter")]
        public static extern int GetFilter(nint thread, OrderBookModelHandle model, out int filter);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_setFilter")]
        public static extern int SetFilter(nint thread, OrderBookModelHandle model, int filter);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getSymbol")]
        public static extern int GetSymbol(
            nint thread,
            OrderBookModelHandle model,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? symbol);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_OrderBookModel_setSymbol")]
        public static extern int SetSymbol(
            nint thread,
            OrderBookModelHandle model,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? symbol);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getLotSize")]
        public static extern int GetLotSize(nint thread, OrderBookModelHandle model, out int lotSize);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_setLotSize")]
        public static extern int SetLotSize(nint thread, OrderBookModelHandle model, int lotSize);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getBuyOrders")]
        public static extern int GetBuyOrders(nint thread, OrderBookModelHandle model, out nint buyOrders);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_getSellOrders")]
        public static extern int GetSellOrders(nint thread, OrderBookModelHandle model, out nint sellOrders);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_addListener")]
        public static extern int AddListener(
            nint thread,
            OrderBookModelHandle model,
            OrderBookModelListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModel_removeListener")]
        public static extern int RemoveListener(
            nint thread,
            OrderBookModelHandle model,
            OrderBookModelListenerHandle listener);
    }
}
