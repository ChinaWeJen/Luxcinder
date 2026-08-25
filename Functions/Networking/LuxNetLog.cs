#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Networking;

public static class LuxNetLog
{
    private static readonly Dictionary<string, ulong> _lastLogTick = new(StringComparer.Ordinal);

    public static void WarnThrottled(Mod mod, string key, string message, uint intervalTicks = 600)
    {
        if (mod == null || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(message))
            return;

        ulong now = Main.GameUpdateCount;
        if (_lastLogTick.TryGetValue(key, out ulong last) && now - last < intervalTicks)
            return;

        _lastLogTick[key] = now;
        mod.Logger.Warn(message);
    }
}
