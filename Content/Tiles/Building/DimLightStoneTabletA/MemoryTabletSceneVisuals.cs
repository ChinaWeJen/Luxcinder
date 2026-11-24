#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;

internal sealed class MemoryTabletSceneVisuals : ModSystem
{
    private static readonly Color Violet = new(157, 140, 240);
    private static readonly Color Dawn = new(255, 214, 158);
    private Asset<Texture2D>? _glow;
    private Asset<Texture2D>? _strip;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        const string root = "Luxcinder/Assets/Textures/Procedural/";
        _glow = ModContent.Request<Texture2D>(root + "SoftBloomCircle", AssetRequestMode.AsyncLoad);
        _strip = ModContent.Request<Texture2D>(root + "SoftGasStrip", AssetRequestMode.AsyncLoad);
    }

    internal static void PlayProjectionSound(Vector2 origin) =>
        SoundEngine.PlaySound(SoundID.Item8 with { Volume = .46f, Pitch = .20f }, origin);

    internal static void PlayBeamSound(Vector2 target) =>
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = .46f, Pitch = -.35f }, target);

    public override void PostUpdateEverything()
    {
        foreach (var (_, state) in MemoryTabletScene.Tableaux)
            if (MemoryTabletScene.TryGetBeam(state, out NPC? npc, out float progress) && npc != null)
                Lighting.AddLight(MemoryTabletScene.BeamTarget(npc), Dawn.ToVector3() * BeamStrength(progress));
    }

    public override void PostDrawTiles()
    {
        if (_glow?.IsLoaded != true || _strip?.IsLoaded != true)
            return;

        SpriteBatch batch = Main.spriteBatch;
        var visible = new Rectangle((int)Main.screenPosition.X - 500, (int)Main.screenPosition.Y - 500,
            Main.screenWidth + 1000, Main.screenHeight + 1000);
        bool started = false;
        try
        {
            foreach (var (topLeft, state) in MemoryTabletScene.Tableaux)
            {
                bool showTablet = visible.Intersects(DimLightStoneTablet.GetWorldBounds(topLeft)) &&
                    DimLightStoneTablet.IsValidTopLeft(topLeft);
                bool showBeam = MemoryTabletScene.TryGetBeam(state, out NPC? rania, out float progress) &&
                    rania != null && visible.Contains(rania.Center.ToPoint());
                if (!showTablet && !showBeam)
                    continue;
                if (!started)
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                        DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
                    started = true;
                }
                if (showTablet)
                    DrawClues(batch, topLeft, state, _glow.Value);
                if (showBeam && rania != null)
                    DrawBeam(batch, _strip.Value, _glow.Value, MemoryTabletScene.BeamTarget(rania), progress);
            }
        }
        finally
        {
            if (started)
                batch.End();
        }
    }

    private static void DrawClues(SpriteBatch batch, Point topLeft, MemoryTabletScene.Tableau state, Texture2D glow)
    {
        for (int slot = 0; slot < state.Clues.Length; slot++)
        {
            int type = MemoryTabletScene.ItemType(state.Clues[slot]);
            if (type <= 0)
                continue;

            Main.instance.LoadItem(type);
            Texture2D item = TextureAssets.Item[type].Value;
            Rectangle frame = Main.itemAnimations[type]?.GetFrame(item) ?? item.Bounds;
            Vector2 end = MemoryTabletScene.SlotCenter(topLeft, slot);
            float t = state.RiseStarts[slot] == 0 ? 1f :
                Math.Clamp(((float)Main.GameUpdateCount - state.RiseStarts[slot] + 1f) / MemoryTabletScene.RiseTicks, 0f, 1f);
            Vector2 center = end;
            if (t < 1f)
            {
                Vector2 start = state.RiseOrigins[slot];
                center = RisePosition(start, end, t);
                for (int spark = 1; spark <= 5; spark++)
                {
                    float p = Math.Max(0f, t - spark * .033f);
                    Vector2 particle = RisePosition(start, end, p);
                    Vector2 offset = new(MathF.Sin(p * 29f + spark) * 4f, spark * 1.5f);
                    DrawGlow(batch, glow, particle + offset, 12f - spark, Violet * ((1f - spark * .13f) * t));
                }
            }
            float bob = MathF.Sin((float)Main.GlobalTimeWrappedHourly * 2.9f + slot * 1.4f) * 3.5f;
            center.Y += bob * Smooth(.72f, 1f, t);
            float fade = Smooth(0f, .25f, t);
            DrawGlow(batch, glow, center, 59f, Violet * (.48f * fade));
            float scale = Math.Min(1.65f, 34f / Math.Max(frame.Width, frame.Height));
            batch.Draw(item, center - Main.screenPosition, frame, Color.White * (.94f * fade), 0f,
                new Vector2(frame.Width, frame.Height) * .5f, scale * MathHelper.Lerp(.72f, 1f, t), SpriteEffects.None, 0f);
        }
    }

    internal static Vector2 RisePosition(Vector2 source, Vector2 target, float t)
    {
        float travel = 1f - MathF.Pow(1f - t, 2.6f);
        float lift = MathF.Sin(t * MathHelper.Pi) * Math.Min(92f, 28f + Vector2.Distance(source, target) * .17f);
        return Vector2.Lerp(source, target, travel) - new Vector2(0f, lift);
    }

    private static void DrawBeam(SpriteBatch batch, Texture2D strip, Texture2D glow, Vector2 target, float progress)
    {
        float strength = BeamStrength(progress);
        if (strength <= 0f)
            return;

        float reach = Smooth(.08f, .29f, progress);
        const float length = 520f;
        Vector2 top = target - new Vector2(0f, length);
        Vector2 tip = Vector2.Lerp(top, target, reach);
        float height = Math.Max(1f, tip.Y - top.Y);
        DrawStrip(128f, Dawn * (.28f * strength));
        DrawStrip(55f, new Color(255, 227, 193) * (.49f * strength));
        DrawStrip(18f, new Color(255, 243, 223) * (.37f * strength));
        DrawGlow(batch, glow, tip, 107f, Dawn * (.72f * strength));
        DrawGlow(batch, glow, tip - new Vector2(0f, 14f), 43f, new Color(255, 237, 215) * (.46f * strength));
        for (int i = 0; i < 11; i++)
        {
            float along = ((i * .171f + progress * 1.9f) % 1f) * height;
            Vector2 mote = top + new Vector2(MathF.Sin(i * 19.7f + progress * 6f) * (11 + i * 2), along);
            DrawGlow(batch, glow, mote, 6f + i % 4, Dawn * (.65f * strength));
        }

        void DrawStrip(float width, Color color) =>
            batch.Draw(strip, (top + tip) * .5f - Main.screenPosition, null, color, MathHelper.PiOver2,
                new Vector2(strip.Width, strip.Height) * .5f, new Vector2(height / strip.Width, width / strip.Height),
                SpriteEffects.None, 0f);
    }

    private static float BeamStrength(float progress) => Smooth(.03f, .25f, progress) * (1f - Smooth(.66f, 1f, progress));

    private static void DrawGlow(SpriteBatch batch, Texture2D texture, Vector2 world, float diameter, Color tint)
    {
        Vector2 size = new(texture.Width, texture.Height);
        batch.Draw(texture, world - Main.screenPosition, null, tint, 0f, size * .5f,
            new Vector2(diameter) / size, SpriteEffects.None, 0f);
    }

    private static float Smooth(float start, float end, float t) =>
        MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - start) / (end - start), 0f, 1f));
}
