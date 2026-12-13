using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

/// <summary>
/// 手持邪恶血匕时把匕首画在前手上（癫狂姿态交给 <see cref="WickedDaggerMouthLayer"/>）。
/// 手臂旋转由 <see cref="WickedBloodDaggerPlayer.UpdateThrowAnimation"/> 接管，
/// 所以投掷的「后拉 → 前甩」动作能带着刀一起动。
/// </summary>
public sealed class WickedDaggerHandLayer : PlayerDrawLayer
{
    private const float GripX = 16f;
    private const float GripY = 47f;
    private const float SpriteScale = 0.55f;

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (player.HeldItem.ModItem is not WickedBloodDagger)
            return;

        var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();
        if (bp.InMadnessPose)
            return;

        Texture2D texture = TextureAssets.Item[player.HeldItem.type].Value;
        if (texture is null || texture.IsDisposed)
            return;

        float armRotation = player.compositeFrontArm.rotation;
        Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
        hand.Y += player.gfxOffY;

        int direction = player.direction >= 0 ? 1 : -1;
        Vector2 origin = direction >= 0
            ? new Vector2(GripX, GripY)
            : new Vector2(texture.Width - GripX, GripY);

        float rotationOffset = direction >= 0
            ? MathHelper.PiOver4
            : MathHelper.Pi - MathHelper.PiOver4;

        SpriteEffects effects = direction >= 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        Color color = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));

        drawInfo.DrawDataCache.Add(new DrawData(
            texture,
            hand - Main.screenPosition,
            null,
            color,
            bp.ThrowBladeAngle + rotationOffset,
            origin,
            SpriteScale,
            effects,
            -1));
    }
}
