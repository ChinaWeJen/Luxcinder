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
        On_Player.DropSelectedItem_int_refItem += BlockLockedDrop;
        On_Player.dropItemCheck += RecoverLockedCursorBeforeDrop;

        if (!Main.dedServ)
            _lockTexture = ModContent.Request<Texture2D>(LockTexturePath);
    }

    public override void Unload()
    {
        On_ItemSlot.LeftClick_ItemArray_int_int -= BlockInvalidLeftClick;
        On_ItemSlot.RightClick_ItemArray_int_int -= BlockInvalidRightClick;
        On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color -= DrawLockedSlot;
        On_Player.DropSelectedItem_int_refItem -= BlockLockedDrop;
        On_Player.dropItemCheck -= RecoverLockedCursorBeforeDrop;
        _lockTexture = null;
    }

    private static void BlockInvalidLeftClick(
        On_ItemSlot.orig_LeftClick_ItemArray_int_int orig,
        Item[] inventory,
        int context,
        int slot)
    {
        if (!MustBlockInteraction(inventory, context, slot))
            orig(inventory, context, slot);
    }

    private static void BlockInvalidRightClick(
        On_ItemSlot.orig_RightClick_ItemArray_int_int orig,
        Item[] inventory,
        int context,
        int slot)
    {
        if (!MustBlockInteraction(inventory, context, slot))
            orig(inventory, context, slot);
    }

    private static bool MustBlockInteraction(Item[] inventory, int context, int slot)
    {
        Player player = Main.LocalPlayer;
        if (LuxLockedItem.HasDebugBypass(player))
            return false;

        if (IsMainInventorySlot(inventory, slot))
            return false;

        Item slotItem = inventory != null && slot >= 0 && slot < inventory.Length
            ? inventory[slot]
            : null;
        if (ReferenceEquals(inventory, player.miscEquips))
            return IsInvalidEquipment(Main.mouseItem, slot) || IsInvalidEquipment(slotItem, slot);
        if (context == ItemSlot.Context.ChestItem && Main.mouseItem.IsAir && LuxLockedItem.CanTakeFromWorldChest(slotItem))
            return false;
        return LuxLockedItem.IsLocked(Main.mouseItem) || LuxLockedItem.IsLocked(slotItem);
    }

    private static bool IsInvalidEquipment(Item item, int slot) =>
        LuxLockedItem.IsLocked(item) && !CanEquipInMiscSlot(item, slot);

    private static bool CanEquipInMiscSlot(Item item, int slot) =>
        item?.ModItem is ILuxLockedItem locked && locked.CanEquipInMiscSlot(slot);

    private static void BlockLockedDrop(On_Player.orig_DropSelectedItem_int_refItem orig,
        Player player, int slot, ref Item item)
    {
        if (LuxLockedItem.HasDebugBypass(player) ||
            !LuxLockedItem.IsLocked(item) && !LuxLockedItem.IsLocked(Main.mouseItem))
            orig(player, slot, ref item);
    }

    private static void RecoverLockedCursorBeforeDrop(On_Player.orig_dropItemCheck orig, Player player)
    {
        if (player.whoAmI == Main.myPlayer && !Main.playerInventory &&
            LuxLockedItem.IsLocked(Main.mouseItem) && !LuxLockedItem.HasDebugBypass(player))
            player.GetModPlayer<LuxLockedItemPlayer>().RecoverClosedInventoryCursor();
        orig(player);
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
        bool lockSlot = IsMainInventorySlot(inventory, slot) ||
            ReferenceEquals(inventory, Main.LocalPlayer.miscEquips) && CanEquipInMiscSlot(item, slot);
        if (!lockSlot || !LuxLockedItem.IsLocked(item))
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
