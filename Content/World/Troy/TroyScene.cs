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
    public override void Load() => On_Main.DoDraw_WallsTilesNPCs += DrawHorizon;
    public override void Unload() => On_Main.DoDraw_WallsTilesNPCs -= DrawHorizon;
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

    private static void DrawHorizon(On_Main.orig_DoDraw_WallsTilesNPCs orig, Main self)
    {
        if (TroySubworld.Active && !Main.gameMenu)
        {
            float depth = Main.LocalPlayer.Center.Y / 16f;
            float fade = MathHelper.Clamp((329-depth)/17f, 0, 1);
            if (fade > 0) PaintHorizon(Main.spriteBatch,fade);
        }
        orig(self);
    }

    // Pixel-stepped ridges and arcades share a horizon. The eastern cut in the
    // distant pediment repeats the missing segment over the physical sanctuary.
    private static void PaintHorizon(SpriteBatch batch, float fade)
    {
        int width = Main.screenWidth, height = Main.screenHeight;
        int baseY = (int)(height*.48f - (Main.screenPosition.Y-3100)*.05f);
        void Fill(int x, int y, int w, int h, Color c)
        {
            if (h > 0 && w > 0) batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x,y,w,h), Pixel, c*fade);
        }
        var high = new Color(74,71,102);
        var low = new Color(216,158,120);
        for (int y = -height/2; y <= height*1.5f; y += 12)
            Fill(-width/2, y, width*2, 12, Color.Lerp(high, low, MathHelper.Clamp((float)(y+height*.1f)/(height*.84f),0f,1f)));
        int sunX = (int)(width*.76f - (Main.screenPosition.X - 2800)*.025f);
        int sunY = baseY-55, radius = Math.Clamp(height/12,35,84);
        for (int dy = -radius; dy <= radius; dy += 3)
        {
            int chord = (int)Math.Sqrt(radius*radius-dy*dy);
            Fill(sunX-chord,sunY+dy,2*chord,3,new Color(247,202,139));
        }
        for (int layer = 0; layer < 3; layer++)
        {
            Color tone = layer switch { 0 => new(161,125,132), 1 => new(131,107,123), _ => new(108,91,106) };
            for (int x = -width/2; x <= width*1.5f; x += 8)
            {
                double sample = x + Main.screenPosition.X*(.023 + layer*.031);
                int ridge = baseY + layer*36 + (int)(34*Math.Sin(sample*.008+layer) + 16*Math.Sin(sample*.021) + 7*Math.Sin(sample*.043));
                Fill(x,ridge,8,height*2-ridge,tone);
            }
        }
        var masonry = new Color(163,132,134);
        int offset = (int)(Main.screenPosition.X*.105f) % 124;
        for (int x = -width/2-offset-124; x < width*1.5f; x += 124)
        {
            int deck = baseY+55 + (int)(11*Math.Sin((x+Main.screenPosition.X*.105)*.019));
            Fill(x,deck,118,5,masonry);
            for (int col = 0; col < 5; col++) Fill(x+col*26,deck,5,48,masonry);
            Fill(x+12,deck-20,39,19,new Color(148,119,128));
            Fill(x+7,deck-22,49,4,masonry);
        }
        float distantCourt = MathHelper.Clamp((1415f - Main.LocalPlayer.Center.X/16)/160,0,1);
        if (distantCourt > 0)
        {
            int foot = baseY+11;
            var temple = new Color(103,81,92)*distantCourt;
            for (int dx = -36; dx <= 36; dx += 3)
            {
                int top = foot-37-(int)(15*Math.Sqrt(1-dx*dx/(37f*37)));
                if (dx is < 8 or > 14) Fill(sunX+dx,top,3,5,temple);
            }
            Fill(sunX-42,foot-32,84,5,temple);
            for (int c = -3; c <= 3; c++) Fill(sunX+c*11-2,foot-29,4,30,temple);
            Fill(sunX-47,foot,94,5,temple);
            Fill(sunX-52,foot+5,104,12,temple);
        }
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

    public override void PostDrawTiles()
    {
        if (!TroySubworld.Active || Main.gameMenu) return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (!TroyLayout.IsSet(TroyLayout.Hatch))
            {
                int beat = knockTick is >= 1 and <= 38 && (knockTick-1)%15 < 6 ? 2 : 0;
                var p = new Vector2((TroyLayout.WellX-3)*16,TroyLayout.MarketFloor*16-beat);
                if (Visible(p,140))
                {
                    Box(batch,p,112,5,new Color(98,81,74));
                    for (int i = 0; i < 3; i++) Box(batch,p+new Vector2(13+i*32,-2),20,3,new Color(221,177,105));
                    Box(batch,p+new Vector2(12,6),88,beat+1,new Color(248,194,109));
                }
            }
            DrawConvoy(batch);
        }
        finally { batch.End(); }
    }

    private void DrawConvoy(SpriteBatch batch)
    {
        bool gate = TroyLayout.IsSet(TroyLayout.EastPin);
        bool arrived = TroyLayout.IsSet(TroyLayout.UpperCall);
        float t = !animateConvoy || arrived ? 1 : MathHelper.SmoothStep(0,1,convoyTick/300f);
        float x = arrived ? 1466 : gate ? MathHelper.Lerp(982,1125,t) : 982;
        var stretcher = new Vector2(x*16, (arrived ? TroyLayout.CourtFloor : TroyLayout.CisternFloor)*16);
        if (Visible(stretcher,220))
        {
            Person(batch, NPCID.Merchant, stretcher+new Vector2(-30,0), false);
            Person(batch, NPCID.Guide, stretcher+new Vector2(32,0), true);
            Box(batch,stretcher+new Vector2(-30,-12),62,3,new Color(159,102,70));
            Box(batch,stretcher+new Vector2(-19,-16),40,4,new Color(202,190,157));
            Box(batch,stretcher+new Vector2(-16,-22),11,6,new Color(187,142,111));
            Box(batch,stretcher+new Vector2(-5,-20),23,5,new Color(113,153,146));
        }
        float carerX = arrived ? 1458 : gate ? 1081 : 886;
        Vector2 carer = new(carerX*16, (arrived ? TroyLayout.CourtFloor : TroyLayout.CisternFloor)*16);
        if (Visible(carer,100))
        {
            Person(batch, NPCID.Nurse, carer, false);
            Box(batch,carer+new Vector2(12,-15),8,8,new Color(168,117,72));
            Box(batch,carer+new Vector2(14,-19),4,4,new Color(208,156,91));
        }
    }

    private static bool Visible(Vector2 p, int margin)
    {
        Vector2 screen = p-Main.screenPosition;
        return screen.X > -margin && screen.X < Main.screenWidth+margin && screen.Y > -margin && screen.Y < Main.screenHeight+margin;
    }

    private static void Person(SpriteBatch batch, int id, Vector2 feet, bool faceLeft)
    {
        Main.instance.LoadNPC(id);
        Texture2D texture = TextureAssets.Npc[id].Value;
        int h = texture.Height/Main.npcFrameCount[id];
        Color light = Color.Lerp(Lighting.GetColor(feet.ToTileCoordinates()), Color.White,.35f);
        batch.Draw(texture,feet-Main.screenPosition,new Rectangle(0,0,texture.Width,h),light,0,
            new Vector2(texture.Width*.5f,h-2),1,faceLeft ? SpriteEffects.None : SpriteEffects.FlipHorizontally,0);
    }
    private static void Box(SpriteBatch batch, Vector2 p, int w, int h, Color c)
    {
        Point at = (p-Main.screenPosition).ToPoint();
        batch.Draw(TextureAssets.MagicPixel.Value,new Rectangle(at.X,at.Y,w,h),Pixel,c);
    }
}
#endif
