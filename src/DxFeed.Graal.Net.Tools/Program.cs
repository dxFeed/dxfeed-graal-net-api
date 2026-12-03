// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tools;

internal abstract class Program
{
    public static void Main(string[] args)
    {
        // NetTest has its own parser and exit codes and applies none of the defaults below: it runs before anything
        // here touches the isolate, so help and usage errors never create it.
        if (args.Length > 0 && args[0].Equals(NetTestTool.Name, StringComparison.OrdinalIgnoreCase))
        {
            Environment.ExitCode = NetTestTool.Execute(args[1..], Console.Out, Console.Error);
            return;
        }

        SystemProperty.SetProperty(DXEndpoint.DXFeedWildcardEnableProperty, "true");
        SystemProperty.SetProperty("dxfeed.experimental.dxlink.enable", "true");
        SystemProperty.SetProperty("scheme", "ext:opt:sysprops,opt:dxprops,resource:dxlink.xml");
        Tools.Run(args);
    }
}
