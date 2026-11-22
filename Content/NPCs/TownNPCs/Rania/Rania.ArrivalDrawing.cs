#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

public partial class Rania
{
    // Optional standalone frames. Missing slots use the current NPC's first frame.
    private static readonly string[] ArrivalPoseNames =
    {
        "00_Lying", "01_Brace", "02_LiftTorso", "03_Kneel",
        "04_Crouch", "05_Stand", "06_Settle", "07_Idle"
    };
    private readonly Asset<Texture2D>?[] _arrivalPoses = new Asset<Texture2D>?[8];
    private readonly Rectangle?[] _arrivalPoseBounds = new Rectangle?[8];
    private bool _arrivalPosesLoaded;
    private Rectangle? _arrivalFallbackBounds;

    private void LoadArrivalPoses()
    {
        if (_arrivalPosesLoaded) return;
        _arrivalPosesLoaded = true;
        for (int i = 0; i < ArrivalPoseNames.Length; i++)
            if (ModContent.RequestIfExists<Texture2D>(RaniaAssetPaths.ArrivalAssetsRoot + "/" + ArrivalPoseNames[i],
                    out var asset, AssetRequestMode.ImmediateLoad))
                _arrivalPoses[i] = asset;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!IsPortalEjectionActive) return true;
        LoadArrivalPoses();
        int slot = RaniaArrivalTimeline.PoseSlot(_arrivalPhase, _arrivalPhaseTicks);
        bool customPose = slot >= 0 && _arrivalPoses[slot] != null;
        Texture2D texture = customPose ? _arrivalPoses[slot]!.Value : TextureAssets.Npc[Type].Value;
        Rectangle source;
        if (customPose)
        {
            _arrivalPoseBounds[slot] ??= GetArrivalVisibleBounds(texture, texture.Bounds);
            source = _arrivalPoseBounds[slot]!.Value;
        }
        else
        {
            _arrivalFallbackBounds ??= GetArrivalVisibleBounds(texture,
                new Rectangle(0, 0, texture.Width, texture.Height / Main.npcFrameCount[Type]));
            source = _arrivalFallbackBounds.Value;
        }
        // Dedicated poses already encode their posture; fallback art rotates continuously.
        float rotation = customPose ? 0f : NPC.rotation;
        Vector2 center = NPC.Center;
        if (ArrivalGroundBlend > 0f)
        {
            float halfHeight = RaniaArrivalTimeline.RotatedHalfHeight(source.Width, source.Height, rotation) * NPC.scale;
            center.Y = MathHelper.Lerp(center.Y, NPC.Bottom.Y - halfHeight, ArrivalGroundBlend);
        }
        // Match the portal silhouette: mirrored face points left, then down at -90 degrees.
        SpriteEffects effects = customPose ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        spriteBatch.Draw(texture, center - screenPos, source, NPC.GetAlpha(drawColor), rotation,
            source.Size() * 0.5f, NPC.scale, effects, 0f);
        return false;
    }

    private static Rectangle GetArrivalVisibleBounds(Texture2D texture, Rectangle source)
    {
        Color[] pixels = new Color[source.Width * source.Height];
        texture.GetData(0, source, pixels, 0, pixels.Length);
        int left = source.Width, top = source.Height, right = -1, bottom = -1;
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                if (pixels[y * source.Width + x].A > 0)
                {
                    left = Math.Min(left, x); top = Math.Min(top, y);
                    right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                }
        return right < left ? source : new Rectangle(source.X + left, source.Y + top, right - left + 1, bottom - top + 1);
    }
}
