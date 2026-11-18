#if !LUXCINDER_PRODUCTION
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics.Vfx.Development;

/// <summary>Opt-in dedicated-server check; never creates graphics resources or network traffic.</summary>
public sealed class VfxServerProbe : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => Main.dedServ
        && Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-luxvfxverify");
    public override void PostWorldLoad()
    {
        var capabilities=(System.Collections.Generic.IDictionary<string,object>)Mod.Call("LuxVfx",1,"Capabilities");
        var playback=(System.Collections.Generic.IDictionary<string,object>)Mod.Call("LuxVfx",1,"Emit","dissolve",Vector2.Zero);
        bool passed = VfxSystem.Instance == null
            && capabilities["ok"] is true && playback["ok"] is false
            && !LuxVfx.Emit(VfxPresets.AbyssImpact, Vector2.Zero).IsActive
            && !LuxVfx.Start(VfxPresets.AetherCharge, Vector2.Zero).IsActive
            && !LuxVfx.EmitBeam(VfxPresets.ArcBeam,Vector2.Zero,new Vector2(30,-30),new Vector2(60,0)).IsActive
            && !LuxVfx.Dissolve(null,Vector2.Zero,Vector2.One).IsActive
            && !default(VfxHandle).MoveTo(Vector2.One)
            && !default(VfxHandle).Update(new VfxUpdate { Scale=1 })
            && !default(VfxHandle).TryGet(out _)
            && !default(VfxHandle).Stop()
            && LuxVfx.ActiveCount == 0 && LuxVfx.RejectedCount == 0;
        if (!passed) throw new InvalidOperationException("[LuxVfx] Dedicated-server isolation failed.");
        Mod.Logger.Info("[LuxVfx] PASS dedicated-server isolation: no renderer, no active handles, no graphics allocation.");
    }
}
#endif
