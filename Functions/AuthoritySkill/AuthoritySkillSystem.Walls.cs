using System;
using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem
{
    private static float GetArenaWaveRadius()
    {
        if (_session == null) return 1f;
        LightConnectionArena a = _session.Arena;
        Vector2 gem = GetGem();
        float dx = Math.Max(Math.Abs(gem.X - a.Left), Math.Abs(gem.X - a.Right));
        float dy = Math.Max(Math.Abs(gem.Y - a.Top), Math.Abs(gem.Y - a.Bottom));
        return MathF.Sqrt(dx * dx + dy * dy) + 80f;
    }

    private static void DrawLightWalls(SpriteBatch sb, Matrix projection)
    {
        Effect effect = LuxShader.AquariusLightWalls;
        if (effect == null || effect.IsDisposed) return;
        LightConnectionArena arena = _session.Arena;
        Vector2 min = new(arena.Left, arena.Top), max = new(arena.Right, arena.Bottom);
        bool success = _session.Phase == RitualPhase.Success;
        bool shattered = _session.Phase == RitualPhase.Failure && _session.PhaseTick >= RitualSession.PenaltyTick;
        float blur = success ? MathHelper.Clamp(_session.PhaseTick / 12f, 0f, 1f) : 0f;
        float absorb = success ? MathF.Pow(MathHelper.Clamp((_session.PhaseTick - 12f) /
            (RitualSession.SuccessTicks - 12f), 0f, 1f), 2f) : 0f;
        min = Vector2.Lerp(min, GetGem(), absorb);
        max = Vector2.Lerp(max, GetGem(), absorb);
        Vector2 screenMin = ToScreen(min), screenMax = ToScreen(max);
        min = Vector2.Min(screenMin, screenMax); max = Vector2.Max(screenMin, screenMax);
        float opacity = _session.Phase == RitualPhase.Demonstrating
            ? MathHelper.Clamp(_session.PhaseTick / 24f, 0f, 1f) : 1f;
        if (success) opacity *= 1f - absorb;

        effect.Parameters["MatrixTransform"].SetValue(projection);
        effect.Parameters["uBounds"].SetValue(new Vector4(min.X, min.Y, max.X, max.Y));
        effect.Parameters["uTime"].SetValue(_session.Tick / 60f);
        effect.Parameters["uScale"].SetValue(Main.GameViewMatrix.Zoom.X);
        effect.Parameters["uBlur"].SetValue(blur);
        effect.Parameters["uCrack"].SetValue(_session.Phase == RitualPhase.Failure
            ? MathHelper.Clamp((_session.PhaseTick - RitualSession.FailureChargeTicks) / 36f, 0f, 1f) : 0f);
        effect.CurrentTechnique = effect.Techniques[shattered ? "AquariusLightShards" : "AquariusLightWalls"];
        effect.Parameters["uOpacity"].SetValue(opacity);
        effect.Parameters["uSeed"].SetValue((float)_session.Id);
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            if (shattered) DrawWallShards(sb, effect);
            else sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.White);
        }
        finally { sb.End(); }
    }

    private static float ShardNoise(int seed)
    {
        float v = MathF.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    private static void DrawWallShards(SpriteBatch sb, Effect effect)
    {
        float t = MathHelper.Clamp((_session.PhaseTick - RitualSession.PenaltyTick) /
            (float)(RitualSession.FailureTicks - RitualSession.PenaltyTick), 0f, 1f);
        effect.Parameters["uOpacity"].SetValue((1f - t) * (1f - t));
        LightConnectionArena a = _session.Arena;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float zoom = Main.GameViewMatrix.Zoom.X;
        for (int side = 0; side < 4; side++)
        {
            bool horizontal = side < 2;
            float length = horizontal ? a.Width : a.Height;
            int count = Math.Clamp((int)MathF.Ceiling(length / 48f), 6, horizontal ? 32 : 24);
            Vector2 normal = side switch { 0 => -Vector2.UnitY, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => Vector2.UnitX };
            Vector2 tangent = horizontal ? Vector2.UnitX : Vector2.UnitY;
            for (int i = 0; i < count; i++)
            {
                int seed = unchecked(_session.Id * 131 + side * 37 + i * 7);
                float along = (i + 0.5f) / count;
                Vector2 start = horizontal
                    ? new Vector2(MathHelper.Lerp(a.Left, a.Right, along), side == 0 ? a.Top : a.Bottom)
                    : new Vector2(side == 2 ? a.Left : a.Right, MathHelper.Lerp(a.Top, a.Bottom, along));
                Vector2 velocity = normal * (90f + ShardNoise(seed) * 180f)
                    + tangent * ((ShardNoise(seed + 1) - 0.5f) * 190f);
                Vector2 position = start + velocity * t + new Vector2(0f, 210f * t * t);
                float rotation = (ShardNoise(seed + 2) - 0.5f) * t * 8f;
                if (!horizontal) rotation += MathHelper.PiOver2;
                effect.Parameters["uSeed"].SetValue(ShardNoise(seed + 3) * 100f);
                Vector2 size = new(length / count * 1.12f, 26f);
                Vector2 screenCenter = ToScreen(position);
                effect.Parameters["uShardCenter"].SetValue(screenCenter);
                effect.Parameters["uShardTransform"].SetValue(new Vector4(MathF.Cos(rotation), MathF.Sin(rotation),
                    1f / (size.X * zoom), 1f / (size.Y * zoom)));
                sb.Draw(pixel, screenCenter, null, Color.White, rotation, pixel.Size() * 0.5f,
                    size * zoom / pixel.Size(), SpriteEffects.None, 0f);
            }
        }
    }
}
