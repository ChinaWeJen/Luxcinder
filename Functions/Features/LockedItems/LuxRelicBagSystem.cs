using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.Features.LockedItems;

public sealed class LuxRelicBagSystem : ModSystem
{
    private const int Columns = 3;
    private const int MaximumRows = 3;
    private const int SlotPitch = 44;
    private const int HeaderHeight = 29;
    private const int FooterHeight = 24;
    private const int Padding = 8;
    private const int Width = Columns * SlotPitch + 2 * Padding;
    private const float SlotScale = 0.78f;
    private const string TextRoot = "Mods.Luxcinder.UI.RelicBag.";

    private readonly Item _emptySlot = new();
    private readonly Item[] _displaySlots = new Item[Columns * MaximumRows];
    private Rectangle _bounds;
    private Point? _position;
    private Point? _dragOffset;
    private int _page;
    private int _lastOccupiedPage;
    private int _lastPage;
    private int _slotsPerPage;
    private int _visibleSlots;
    private bool _collapsed;
    private bool _ownsMouse;
    private bool _rightButtonWasDown;

    public override void OnWorldUnload()
    {
        _position = null;
        _dragOffset = null;
        _page = 0;
        _lastOccupiedPage = 0;
        _collapsed = false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int inventory = layers.FindIndex(layer => layer.Name == "Vanilla: Inventory");
        if (inventory < 0)
            return;

        layers.Insert(inventory + 1, new LegacyGameInterfaceLayer("Luxcinder: Relic Bag", Draw, InterfaceScaleType.UI));
        layers.Insert(inventory, new LegacyGameInterfaceLayer("Luxcinder: Relic Bag Input", HandleInput, InterfaceScaleType.UI));
    }

    private static bool IsVisible => Main.playerInventory && !Main.mapFullscreen &&
        !Main.ingameOptionsWindow && Main.LocalPlayer is { active: true, dead: false };

    private bool HandleInput()
    {
        _ownsMouse = false;
        if (!IsVisible)
        {
            _dragOffset = null;
            return true;
        }

        Point mouse = new(Main.mouseX, Main.mouseY);
        if (!Main.mouseLeft)
            _dragOffset = null;
        if (_dragOffset is Point offset)
            _position = mouse - offset;

        LuxLockedItemPlayer bag = Main.LocalPlayer.GetModPlayer<LuxLockedItemPlayer>();
        UpdateLayout(bag);
        if (PlayerInput.IgnoreMouseInterface || (!_bounds.Contains(mouse) && _dragOffset == null))
            return true;

        _ownsMouse = true;
        Main.LocalPlayer.mouseInterface = true;
        _rightButtonWasDown = Main.mouseRight;
        Main.mouseRight = false;
        if (!Main.mouseLeft || !Main.mouseLeftRelease)
            return true;

        Main.mouseLeftRelease = false;
        if (ToggleButton().Contains(mouse))
        {
            _collapsed = !_collapsed;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
        else if (!_collapsed && _lastPage > 0 && PageButton(previous: true).Contains(mouse))
            ChangePage(-1);
        else if (!_collapsed && _lastPage > 0 && PageButton(previous: false).Contains(mouse))
            ChangePage(1);
        else if (mouse.Y < _bounds.Y + HeaderHeight && Main.mouseItem.IsAir)
            _dragOffset = mouse - _bounds.Location;
        else
        {
            for (int slot = 0; slot < _visibleSlots; slot++)
            {
                if (!SlotBounds(slot).Contains(mouse))
                    continue;

                if (bag.ClickRelic(_page * _slotsPerPage + slot, ItemSlot.ShiftInUse))
                    SoundEngine.PlaySound(SoundID.Grab);
                break;
            }
        }
        return true;
    }

    private bool Draw()
    {
        if (_ownsMouse)
            Main.mouseRight = _rightButtonWasDown;
        if (!IsVisible)
            return true;

        LuxLockedItemPlayer bag = Main.LocalPlayer.GetModPlayer<LuxLockedItemPlayer>();
        UpdateLayout(bag);
        Utils.DrawInvBG(Main.spriteBatch, _bounds);
        Utils.DrawBorderString(Main.spriteBatch, Language.GetTextValue(TextRoot + "Title"),
            new Vector2(_bounds.X + Padding, _bounds.Y + 6), Color.White, 0.85f);
        DrawButton(ToggleButton(), _collapsed ? "+" : "-", enabled: true);
        if (_collapsed)
        {
            Utils.DrawBorderString(Main.spriteBatch, bag.RelicCount.ToString(),
                new Vector2(ToggleButton().Left - 4, _bounds.Center.Y), Color.White, 0.8f, 1f, 0.5f);
            return true;
        }

        if (_lastPage > 0)
        {
            DrawButton(PageButton(previous: true), "<", _page > 0);
            DrawButton(PageButton(previous: false), ">", _page < _lastPage);
            Utils.DrawBorderString(Main.spriteBatch, $"{_page + 1}/{_lastPage + 1}",
                new Vector2(_bounds.Center.X, _bounds.Bottom - FooterHeight / 2), Color.White, 0.8f, 0.5f, 0.5f);
        }

        float previousScale = Main.inventoryScale;
        Main.inventoryScale = SlotScale;
        try
        {
            Point mouse = new(Main.mouseX, Main.mouseY);
            for (int slot = 0; slot < _visibleSlots; slot++)
            {
                _displaySlots[slot] = bag.GetRelic(_page * _slotsPerPage + slot) ?? _emptySlot;
                Rectangle rectangle = SlotBounds(slot);
                // Use the standalone slot context so drawing does not move the vanilla hotbar's gamepad links.
                ItemSlot.Draw(Main.spriteBatch, _displaySlots, ItemSlot.Context.InWorld, slot, rectangle.Location.ToVector2());
                if (!_ownsMouse || _dragOffset != null || !rectangle.Contains(mouse))
                    continue;

                Main.HoverItem = new Item();
                Main.hoverItemName = Language.GetTextValue(TextRoot + "EmptySlot");
                ItemSlot.MouseHover(_displaySlots, ItemSlot.Context.InventoryItem, slot);
            }
        }
        finally
        {
            Main.inventoryScale = previousScale;
        }
        return true;
    }

    private void UpdateLayout(LuxLockedItemPlayer bag)
    {
        int fittingRows = (Main.screenHeight - HeaderHeight - FooterHeight - Padding) / SlotPitch;
        int slotsPerPage = Columns * Math.Clamp(fittingRows, 1, MaximumRows);
        int occupiedPage = Math.Max(0, (bag.RelicCount - 1) / slotsPerPage);
        // Follow newly filled pages only when the player was looking at the end of the bag.
        if (!_collapsed && slotsPerPage == _slotsPerPage && _page == _lastOccupiedPage && occupiedPage > _lastOccupiedPage)
            _page = occupiedPage;
        else if (_slotsPerPage != 0 && slotsPerPage != _slotsPerPage)
            _page = _page * _slotsPerPage / slotsPerPage;

        _slotsPerPage = slotsPerPage;
        _lastOccupiedPage = occupiedPage;
        bool needsDepositPage = bag.RelicCount > 0 && bag.RelicCount % slotsPerPage == 0 &&
            LuxLockedItem.IsLocked(Main.mouseItem);
        _lastPage = occupiedPage + (needsDepositPage ? 1 : 0);
        _page = Math.Min(_page, _lastPage);

        int itemsOnPage = Math.Clamp(bag.RelicCount - _page * slotsPerPage, 0, slotsPerPage);
        int rows = Math.Min(slotsPerPage / Columns, itemsOnPage / Columns + 1);
        _visibleSlots = _collapsed ? 0 : rows * Columns;
        int height = HeaderHeight + (_collapsed ? 0 : rows * SlotPitch + Padding + (_lastPage > 0 ? FooterHeight : 0));
        Point origin = ClampToScreen(_position ?? DefaultPosition(), height);
        if (_dragOffset != null)
            _position = origin;
        _bounds = new Rectangle(origin.X, origin.Y, Width, height);
    }

    private void ChangePage(int by)
    {
        int page = Math.Clamp(_page + by, 0, _lastPage);
        if (page == _page)
            return;

        _page = page;
        SoundEngine.PlaySound(SoundID.MenuTick);
    }

    private Rectangle SlotBounds(int slot) =>
        new(_bounds.X + Padding + slot % Columns * SlotPitch,
            _bounds.Y + HeaderHeight + slot / Columns * SlotPitch,
            (int)(TextureAssets.InventoryBack.Width() * SlotScale),
            (int)(TextureAssets.InventoryBack.Height() * SlotScale));

    private Rectangle ToggleButton() => new(_bounds.Right - 25, _bounds.Y + 3, 19, 23);

    private Rectangle PageButton(bool previous) =>
        new(previous ? _bounds.X + Padding : _bounds.Right - Padding - 22,
            _bounds.Bottom - FooterHeight, 22, FooterHeight);

    private static void DrawButton(Rectangle bounds, string text, bool enabled)
    {
        Color color = !enabled ? Color.Gray : bounds.Contains(Main.mouseX, Main.mouseY) ? Color.Gold : Color.White;
        Utils.DrawBorderString(Main.spriteBatch, text, bounds.Center.ToVector2(), color, 0.9f, 0.5f, 0.5f);
    }

    private static Point DefaultPosition()
    {
        // Follow the same minimap offset as the equipment columns.
        int mapOffset = Main.mapEnabled && Main.mapStyle == 1
            ? Math.Min(256, Main.screenHeight - Main.instance.RecommendedEquipmentAreaPushUp)
            : 0;
        return new Point(Main.screenWidth - 198 - Width, Math.Max(265, 174 + 3 * 47 + mapOffset));
    }

    private static Point ClampToScreen(Point point, int height) =>
        new(Math.Clamp(point.X, 0, Math.Max(0, Main.screenWidth - Width)),
            Math.Clamp(point.Y, 0, Math.Max(0, Main.screenHeight - height)));
}
