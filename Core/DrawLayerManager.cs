using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HJScarletRework.Core.PixelatedRender;
using Luxcinder.Core.ParticleSystem;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Core
{
    public class DrawLayerManager : ModSystem
    {
        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public override void Load()
        {
            On_Main.DrawDust += BaseParticleManager.DrawParticles;
            On_Main.DrawProjectiles += PixelatedRenderManager.On_Main_DrawProjectiles;
            On_Main.DrawDust += PixelatedRenderManager.DrawTarget_BeforeDust;
            On_Main.DrawPlayers_AfterProjectiles += PixelatedRenderManager.DrawTarget_BeforePlayers;
        }

        public override void Unload()
        {
            On_Main.DrawDust -= BaseParticleManager.DrawParticles;
            On_Main.DrawProjectiles -= PixelatedRenderManager.On_Main_DrawProjectiles;
            On_Main.DrawDust -= PixelatedRenderManager.DrawTarget_BeforeDust;
            On_Main.DrawPlayers_AfterProjectiles -= PixelatedRenderManager.DrawTarget_BeforePlayers;
        }
    }
}
