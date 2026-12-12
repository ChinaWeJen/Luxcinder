using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

/// <summary>
/// 梦魇系"握/藤"类 NPC 的共用绘制（原 <c>NightmaresNucleusGrasp.DrawSingle</c>）。
/// 触手本体已移除，这里只服务 <see cref="NucleusDazedGrasp"/> 及其体节。
/// </summary>
internal static class GraspDraw
{
    /// <param name="verticalMirror">头/尾用的上下镜像。</param>
    /// <param name="flipHorizontal">额外左右镜像（slot 1 用，避免两只完全重叠成一只）。</param>
    internal static void DrawSingle(NPC npc, bool verticalMirror, bool flipHorizontal = false)
    {
        Texture2D texture = TextureAssets.Npc[npc.type].Value;
        Rectangle frame = npc.frame.Width > 0 && npc.frame.Height > 0
            ? npc.frame
            : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 position = npc.Center - Main.screenPosition;
        SpriteEffects effects = npc.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (verticalMirror)
        {
            effects ^= SpriteEffects.FlipHorizontally;
            effects ^= SpriteEffects.FlipVertically;
        }

        if (flipHorizontal)
            effects ^= SpriteEffects.FlipHorizontally;

        Color lightColor = Lighting.GetColor((int)(npc.Center.X / 16f), (int)(npc.Center.Y / 16f));
        Color glowColor = new Color(108, 24, 166, 0) * (npc.Opacity * 0.34f);
        Main.EntitySpriteDraw(texture, position, frame, glowColor, npc.rotation, origin, npc.scale * 1.08f, effects, 0f);
        Main.EntitySpriteDraw(texture, position, frame, npc.GetAlpha(lightColor), npc.rotation, origin, npc.scale, effects, 0f);
    }

    /// <summary>
    /// 弹幕版：与 <see cref="DrawSingle"/> 完全同一套数值（辉光色/倍率/镜像规则），
    /// 供困梦谣言的恍惚之握复用，保证和梦魇核心的握长得一模一样。
    /// </summary>
    internal static void DrawProjectile(Texture2D texture, Vector2 worldCenter, float rotation, float scale,
        int spriteDirection, float opacity, bool verticalMirror)
    {
        if (texture is null || texture.IsDisposed)
            return;

        Vector2 position = worldCenter - Main.screenPosition;
        Vector2 origin = texture.Size() * 0.5f;

        SpriteEffects effects = spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (verticalMirror)
        {
            effects ^= SpriteEffects.FlipHorizontally;
            effects ^= SpriteEffects.FlipVertically;
        }

        Color lightColor = Lighting.GetColor((int)(worldCenter.X / 16f), (int)(worldCenter.Y / 16f));
        Color glowColor = new Color(108, 24, 166, 0) * (opacity * 0.34f);
        Color bodyColor = lightColor * opacity;

        Main.EntitySpriteDraw(texture, position, null, glowColor, rotation, origin, scale * 1.08f, effects, 0f);
        Main.EntitySpriteDraw(texture, position, null, bodyColor, rotation, origin, scale, effects, 0f);
    }
}
