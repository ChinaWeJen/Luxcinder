using System;
using Luxcinder.Assets.Register;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.Features.LockedItems;

public sealed class LuxLockedSlotSystem : ModSystem
{
    internal const int MainInventorySlotCount = 50;
    private const string LockTexturePath = "Luxcinder/Assets/Textures/UI/GloomMessenger/LuxLock";
    private const float LockTextureOffsetPixels = -10f;
    private static Asset<Texture2D> _lockTexture;
    private static readonly UIOrbitingMeteorSettings MeteorSettings = UIOrbitingMeteorSettings.CreateEmphasized();

    public override void Load()
    {
        On_ItemSlot.LeftClick_ItemArray_int_int += BlockInvalidLeftClick;
        On_ItemSlot.RightClick_ItemArray_int_int += BlockInvalidRightClick;
        On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += DrawLockedSlot;

        if (!Main.dedServ)
            _lockTexture = ModContent.Request<Texture2D>(LockTexturePath);
    }

    public override void Unload()
    {
        On_ItemSlot.LeftClick_ItemArray_int_int -= BlockInvalidLeftClick;
        On_ItemSlot.RightClick_ItemArray_int_int -= BlockInvalidRightClick;
        On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color -= DrawLockedSlot;
        _lockTexture = null;
    }

    private static void BlockInvalidLeftClick(
        On_ItemSlot.orig_LeftClick_ItemArray_int_int orig,
        Item[] inventory,
        int context,
        int slot)
    {
        if (!MustBlockInteraction(inventory, slot))
            orig(inventory, context, slot);
    }

    private static void BlockInvalidRightClick(
        On_ItemSlot.orig_RightClick_ItemArray_int_int orig,
        Item[] inventory,
        int context,
        int slot)
    {
        if (!MustBlockInteraction(inventory, slot))
            orig(inventory, context, slot);
    }

    private static bool MustBlockInteraction(Item[] inventory, int slot)
    {
        if (LuxLockedItem.HasDebugBypass(Main.LocalPlayer))
            return false;

        if (IsMainInventorySlot(inventory, slot))
            return false;

        Item slotItem = inventory != null && slot >= 0 && slot < inventory.Length
            ? inventory[slot]
            : null;
        return LuxLockedItem.IsLocked(Main.mouseItem) || LuxLockedItem.IsLocked(slotItem);
    }

    private static void DrawLockedSlot(
        On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig,
        SpriteBatch spriteBatch,
        Item[] inventory,
        int context,
        int slot,
        Vector2 position,
        Color lightColor)
    {
        Item item = inventory != null && slot >= 0 && slot < inventory.Length
            ? inventory[slot]
            : null;
        if (!IsMainInventorySlot(inventory, slot) || !LuxLockedItem.IsLocked(item))
        {
            orig(spriteBatch, inventory, context, slot, position, lightColor);
            return;
        }

        bool favorited = item.favorited;
        item.favorited = false;
        orig(spriteBatch, inventory, context, slot, position, lightColor);
        item.favorited = favorited;

        Texture2D texture = _lockTexture?.Value;
        if (texture != null)
        {
            Vector2 lockPosition = position + new Vector2(LockTextureOffsetPixels) * Main.inventoryScale;
            spriteBatch.Draw(texture, lockPosition, null, Color.White, 0f, Vector2.Zero, Main.inventoryScale, SpriteEffects.None, 0f);
        }

        DrawOrbitingMeteors(spriteBatch, position, slot);
    }

    private static void DrawOrbitingMeteors(SpriteBatch spriteBatch, Vector2 slotPosition, int slot)
    {
        Texture2D texture = LuxTexture.Particle_ShinyOrbHard?.Value;
        if (texture == null)
            return;

        float inventoryScale = Main.inventoryScale;
        Vector2 center = slotPosition + new Vector2(26f) * inventoryScale;
        UIOrbitingMeteorEffect.Draw(
            spriteBatch,
            texture,
            center,
            Main.GlobalTimeWrappedHourly,
            inventoryScale,
            slot * 0.71f,
            MeteorSettings);
    }

    internal static bool IsMainInventorySlot(Item[] inventory, int slot)
    {
        Player player = Main.LocalPlayer;
        return player != null && ReferenceEquals(inventory, player.inventory) && slot >= 0 && slot < MainInventorySlotCount;
    }
}
