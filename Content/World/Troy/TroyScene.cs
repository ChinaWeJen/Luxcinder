#if !LUXCINDER_PRODUCTION
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.Troy;

[Autoload(Side = ModSide.Client)]
public sealed class TroyScene : ModSystem
{
    private int knockTick, convoyTick;
    private bool animateConvoy;
    private static readonly Rectangle Pixel = new(0,0,1,1);
    public override void Load()
    {
        TroyDressing.Load();
        On_Main.DoDraw_WallsTilesNPCs += DrawCapital;
    }

    public override void Unload()
    {
        On_Main.DoDraw_WallsTilesNPCs -= DrawCapital;
        TroyDressing.Unload();
    }
    public override void ClearWorld() { knockTick = convoyTick = 0; animateConvoy = false; }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !TroySubworld.Active) return;
        if (animateConvoy && convoyTick < 300) convoyTick++;
        Vector2 cover = new(TroyLayout.WellX*16, TroyLayout.MarketFloor*16);
        if (!TroyLayout.IsSet(TroyLayout.Hatch) && Vector2.DistanceSquared(Main.LocalPlayer.Center,cover) < 560*560)
        {
            knockTick = (knockTick+1) % 210;
            if (knockTick is 1 or 16 or 31) SoundEngine.PlaySound(SoundID.Dig with { Volume = .64f, Pitch = -.42f }, cover);
        }
        else knockTick = 0;
    }

    internal void StartConvoy() { convoyTick = 0; animateConvoy = true; }

    private void DrawCapital(On_Main.orig_DoDraw_WallsTilesNPCs orig, Main self)
    {
        if (TroySubworld.Active && !Main.gameMenu)
        {
            SpriteBatch batch=Main.spriteBatch;
            batch.End();
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
                DepthStencilState.None,Main.Rasterizer,null,Main.Transform);
            try
            {
                float depth=Main.LocalPlayer.Center.Y/16f;
                float fade=MathHelper.Clamp((329-depth)/17f,0,1);
                if (fade>0) PaintHorizon(batch,fade);
                TroyDressing.Draw(batch,knockTick,convoyTick,animateConvoy);
                if (depth>327)
                {
                    batch.End();
                    batch.Begin(SpriteSortMode.Deferred,BlendState.Additive,SamplerState.PointClamp,
                        DepthStencilState.None,Main.Rasterizer,null,Main.Transform);
                    TroyDressing.DrawLampLight(batch);
                }
            }
            finally
            {
                batch.End();
                batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,Main.DefaultSamplerState,
                    DepthStencilState.None,Main.Rasterizer,null,Main.Transform);
            }
        }
        orig(self);
    }

    private static void PaintHorizon(SpriteBatch batch, float fade)
    {
        int width = Main.screenWidth, height = Main.screenHeight;
        int baseY = (int)(height*.48f - (Main.screenPosition.Y-3100)*.05f) & ~1;
        void Fill(int x, int y, int w, int h, Color c)
        {
            if (h > 0 && w > 0) batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x,y,w,h), Pixel, c*fade);
        }
        var high = new Color(74,71,102);
        var low = new Color(216,158,120);
        for (int y = -height/2; y <= height*1.5f; y += 12)
            Fill(-width/2, y, width*2, 12, Color.Lerp(high, low, MathHelper.Clamp((float)(y+height*.1f)/(height*.84f),0f,1f)));
        var clouds=TroyDressing.Texture(TroyArt.Clouds);
        int drift=2*(int)(Main.screenPosition.X*.009f);
        for (int x=-width/2-(((-width/2+drift)%clouds.Width+clouds.Width)%clouds.Width); x<width*1.5f; x+=clouds.Width)
            batch.Draw(clouds,new Rectangle(x,baseY-230,clouds.Width,clouds.Height),Color.White*(.53f*fade));
        int sunX = (int)(width*.76f - (Main.screenPosition.X - 2800)*.025f) & ~1;
        int sunY = baseY-56, radius = Math.Clamp(height/12,35,84) & ~1;
        for (int dy = -radius; dy <= radius; dy += 2)
        {
            int chord = (int)Math.Sqrt(radius*radius-dy*dy) & ~1;
            Fill(sunX-chord,sunY+dy,2*chord,2,new Color(247,202,139));
        }
        for (int layer = 0; layer < 3; layer++)
        {
            Color tone = layer switch { 0 => new(161,125,132), 1 => new(131,107,123), _ => new(108,91,106) };
            for (int x = -width/2; x <= width*1.5f; x += 8)
            {
                double sample = x + Main.screenPosition.X*(.023 + layer*.031);
                int ridge = (baseY + layer*36 + (int)(34*Math.Sin(sample*.008+layer) + 16*Math.Sin(sample*.021) + 7*Math.Sin(sample*.043))) & ~1;
                Fill(x,ridge,8,height*2-ridge,tone);
            }
        }
        void Band(TroyArt art, int top, float parallax, Color ground)
        {
            var texture=TroyDressing.Texture(art);
            int phase=2*(int)MathF.Floor(Main.screenPosition.X*parallax/2);
            int first=-width/2-(((-width/2+phase)%texture.Width+texture.Width)%texture.Width);
            for (int x=first; x<width*1.5f; x+=texture.Width)
                batch.Draw(texture,new Rectangle(x,top,texture.Width,texture.Height),Color.White*fade);
            Fill(-width/2,top+texture.Height,width*2,height*2-top-texture.Height,ground);
        }
        Band(TroyArt.Terraces,baseY-24,.074f,new Color(161,129,135));
        float distantCourt=MathHelper.Clamp((1415f-Main.LocalPlayer.Center.X/16)/160,0,1);
        if (distantCourt>0)
        {
            var crown=TroyDressing.Texture(TroyArt.FarCourt);
            batch.Draw(crown,new Rectangle(sunX-crown.Width/2,sunY-47,crown.Width,crown.Height),Color.White*(distantCourt*fade));
        }
        Band(TroyArt.Aqueduct,baseY+66,.13f,new Color(102,88,104));
        // The tile renderer culls completely dark interior rock. Back the skyline
        // with the same valley profile so it cannot show through unlit ground.
        int first = Math.Max(0,(int)((Main.screenPosition.X-width/2)/16));
        int last = Math.Min(Main.maxTilesX-1,(int)((Main.screenPosition.X+width*1.5f)/16)+1);
        for (int x = first; x <= last; x++)
        {
            int y = TroyLayout.Surface(x)*16 - (int)Main.screenPosition.Y;
            Fill(x*16-(int)Main.screenPosition.X, y, 16, height*2-y, Color.Black);
        }
    }

}
#endif
