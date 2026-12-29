#nullable disable
using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

/// <summary>
/// 源灵之弓弹体配色桥：LuxSR 是 weakReferences，未启用/缺失时不能用直接类型引用触发 JIT，
/// 因此仿照 LuxTrailBridge 用 [JITWhenModsEnabled] + NoInlining 延迟解析，失败回退默认金白。
/// </summary>
internal static class SourceSpiritColors
{
    private static readonly Color DefaultPrimary = new(255, 205, 110);
    private static readonly Color DefaultSoft = new(255, 226, 171);
    private static readonly Color DefaultCore = new(255, 248, 225);

    private static bool _checked;
    private static bool _useLuxSr;

    private static bool UseLuxSr
    {
        get
        {
            if (!_checked)
            {
                _checked = true;
                _useLuxSr = ModLoader.HasMod("LuxSR");
            }
            return _useLuxSr;
        }
    }

    public static Color Primary
    {
        get
        {
            Read(out Color primary, out _, out _);
            return primary;
        }
    }

    public static Color Soft
    {
        get
        {
            Read(out _, out Color soft, out _);
            return soft;
        }
    }

    public static Color Core
    {
        get
        {
            Read(out _, out _, out Color core);
            return core;
        }
    }

    private static void Read(out Color primary, out Color soft, out Color core)
    {
        if (UseLuxSr)
        {
            try
            {
                LibRead(out primary, out soft, out core);
                return;
            }
            catch (Exception)
            {
                _useLuxSr = false;
            }
        }

        primary = DefaultPrimary;
        soft = DefaultSoft;
        core = DefaultCore;
    }

    [JITWhenModsEnabled("LuxSR")]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LibRead(out Color primary, out Color soft, out Color core)
    {
        primary = LuxSR.Common.Graphics.SourceSpiritBulletPalette.Primary;
        soft = LuxSR.Common.Graphics.SourceSpiritBulletPalette.Soft;
        core = LuxSR.Common.Graphics.SourceSpiritBulletPalette.Core;
    }
}
