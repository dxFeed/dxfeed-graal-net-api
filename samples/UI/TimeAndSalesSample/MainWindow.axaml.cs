// <copyright file="MainWindow.axaml.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace TimeAndSalesSample;

/// <summary>
/// Shows the last trades of a symbol (<see cref="TimeAndSale"/> events) and the description of the instrument
/// (<see cref="Profile"/>). The data feed is <see cref="DXFeed.GetInstance"/>, configured by the
/// <c>dxfeed.system.properties</c> file. Type a symbol and press Enter.
/// <br/>
/// A regional symbol such as <c>AAPL&amp;Q</c> is used as it is for the trades, and its base symbol <c>AAPL</c> for
/// the profile: profiles are published for composite symbols only.
/// </summary>
public partial class MainWindow : Window
{
    private const int NumberOfPresentTrades = 30;

    private readonly DXFeed feed = DXFeed.GetInstance();
    private readonly DXFeedSubscription profileSubscription;
    private readonly TimeAndSalesStore store = new(NumberOfPresentTrades);
    private IndexedTxModel<TimeAndSale>? model;
    private string symbol = string.Empty;
    private string profileSymbol = string.Empty;

    // Changes with each symbol: the UI thread drops the updates of the models of the previous symbols.
    private int generation;
    private bool closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class and subscribes to the initial symbol.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        profileSubscription = feed.CreateSubscription(typeof(Profile));
        profileSubscription.AddEventListener(events =>
        {
            foreach (var profile in events.OfType<Profile>())
            {
                if (profile.Description == null)
                {
                    continue;
                }

                var eventSymbol = profile.EventSymbol;
                var description = profile.Description;
                Dispatcher.UIThread.Post(() =>
                {
                    if (string.Equals(eventSymbol, profileSymbol, StringComparison.Ordinal))
                    {
                        DescriptionTextBlock.Text = description;
                    }
                });
            }
        });

        OnSymbolChanged();
    }

    /// <summary>
    /// Closes the model and the subscription when the window is closed.
    /// </summary>
    /// <param name="e">Event arguments.</param>
    protected override void OnClosed(EventArgs e)
    {
        // The text box may still lose its focus while the window is being closed.
        closed = true;
        model?.Dispose();
        profileSubscription.Dispose();
        base.OnClosed(e);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnSymbolChanged();
        }
    }

    private void OnLostFocus(object? sender, RoutedEventArgs e) =>
        OnSymbolChanged();

    /// <summary>
    /// Replaces the model of the previous symbol with one for the symbol in the text box.
    /// An empty symbol clears the window and subscribes to nothing.
    /// </summary>
    private void OnSymbolChanged()
    {
        var newSymbol = (SymbolTextBox.Text ?? string.Empty).Trim();
        if (closed || (string.Equals(newSymbol, symbol, StringComparison.Ordinal) && model != null))
        {
            return;
        }

        model?.Dispose();
        model = null;
        symbol = newSymbol;
        var current = ++generation;

        store.Clear();
        TimeAndSalesTable.ItemsSource = store.GetRows();

        // AAPL and AAPL&Q share the profile: the subscription would not deliver it again, so the description stays.
        var newProfileSymbol = MarketEventSymbols.GetBaseSymbol(newSymbol) ?? string.Empty;
        if (!string.Equals(newProfileSymbol, profileSymbol, StringComparison.Ordinal))
        {
            profileSymbol = newProfileSymbol;
            DescriptionTextBlock.Text = string.Empty;
            if (profileSymbol.Length == 0)
            {
                profileSubscription.Clear();
            }
            else
            {
                profileSubscription.SetSymbols(profileSymbol);
            }
        }

        if (symbol.Length == 0)
        {
            return;
        }

        model = IndexedTxModel<TimeAndSale>.NewBuilder()
            .WithFeed(feed)
            .WithSymbol(symbol)
            .WithBatchProcessing(true)
            .WithSnapshotProcessing(true)
            .WithListener((_, events, isSnapshot) =>
            {
                var rows = events.Select(e => new TimeAndSaleRow(e)).ToList();
                Dispatcher.UIThread.Post(() =>
                {
                    if (current != generation)
                    {
                        return;
                    }

                    store.Apply(rows, isSnapshot);
                    var visibleRows = store.GetRows();
                    TimeAndSalesTable.ItemsSource = visibleRows;
                    if (visibleRows.Count > 0)
                    {
                        // After the layout of the new rows, otherwise the grid scrolls to a row it has not measured yet.
                        var last = visibleRows[^1];
                        Dispatcher.UIThread.Post(
                            () => TimeAndSalesTable.ScrollIntoView(last, null),
                            DispatcherPriority.Background);
                    }
                });
            })
            .Build();
    }
}
