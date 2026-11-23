using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal static class GloomMessengerConstructionPanel
{
    private readonly record struct IconPair(Asset<Texture2D> Normal, Asset<Texture2D> Hover);

    private const string AssetRoot = "Luxcinder/Assets/Textures/UI/StrangeConstructSystem";
    private const float EntryHeight = 58f;
    private const float EntryIconScale = 1.5f;
    private const float ListWidth = 166f;
    private const float ColumnGap = 18f;
    private const float ScrollStep = 58f;
    private const int BuildStateRefreshTicks = 12;
    private const int CompactWidth = 400;
    private const float CompactScreenWidth = 365f;
    private const int BuildResultTimeout = 360;
    private const string TextRoot = "Mods.Luxcinder.GloomMessenger.Construction.";

    private static readonly List<BlueprintDefinition> Entries = new();
    private static readonly Dictionary<string, IconPair> Icons = new(StringComparer.Ordinal);
    private static int _registryRevision = -1;
    private static int _unlockRevision = -1;
    private static string _selectedId;
    private static float _scroll;
    private static BlueprintBuildState _buildState;
    private static ulong _nextBuildStateRefreshTick;
    private static bool _showCompactDetails;
    private static int _nextRequestId;
    private static int? _pendingRequest;
    private static string _requestBlueprint;
    private static ulong _requestExpires;
    private static string _resultKey;
    private static ulong _resultExpires;

    internal static int Count
    {
        get
        {
            RefreshEntries();
            return Entries.Count;
        }
    }

    internal static void Load()
    {
        Icons[BlueprintIds.DimLightSanctuary] = new IconPair(
            ModContent.Request<Texture2D>(AssetRoot + "/GloomSanctuaryIcon1", AssetRequestMode.AsyncLoad),
            ModContent.Request<Texture2D>(AssetRoot + "/GloomSanctuaryIcon2", AssetRequestMode.AsyncLoad));
        Icons[BlueprintIds.DimLightStoneTablet] = new IconPair(
            ModContent.Request<Texture2D>(AssetRoot + "/GloomSteleIcon1", AssetRequestMode.AsyncLoad),
            ModContent.Request<Texture2D>(AssetRoot + "/GloomSteleIcon2", AssetRequestMode.AsyncLoad));
        Icons[BlueprintIds.RestoredRuins1] = new IconPair(
            ModContent.Request<Texture2D>(AssetRoot + "/RestoredRuins1", AssetRequestMode.AsyncLoad),
            ModContent.Request<Texture2D>(AssetRoot + "/RestoredRuins2", AssetRequestMode.AsyncLoad));
    }

    internal static void Unload()
    {
        Icons.Clear();
        Reset();
    }

    internal static void Reset()
    {
        Entries.Clear();
        _registryRevision = -1;
        _unlockRevision = -1;
        _selectedId = null;
        _scroll = 0f;
        _buildState = BlueprintBuildState.MissingFoundation;
        _nextBuildStateRefreshTick = 0;
        _showCompactDetails = false;
        _pendingRequest = null;
        _requestBlueprint = null;
        _resultKey = null;
    }

    internal static void Open()
    {
        RefreshEntries();
        EnsureSelection();
        _showCompactDetails = false;
        _nextBuildStateRefreshTick = 0;
    }

    internal static void HandleScroll(Rectangle viewport, Vector2 mouse, float uiScale)
    {
        int wheel = PlayerInput.ScrollWheelDeltaForUI;
        bool compact = IsCompact(viewport, uiScale);
        Rectangle list = GetListBounds(viewport, compact);
        if (wheel == 0 || compact && _showCompactDetails || !list.Contains(mouse.ToPoint()))
            return;

        float maxScroll = GetMaxScroll(list);
        _scroll = MathHelper.Clamp(
            _scroll + (wheel < 0 ? ScrollStep : -ScrollStep), 0f, maxScroll);
        PlayerInput.ScrollWheelDeltaForUI = 0;
    }

    internal static bool HandleLeftClick(Vector2 mouse, Rectangle viewport, float uiScale)
    {
        RefreshEntries();
        UpdateBuildFeedback();
        bool compact = IsCompact(viewport, uiScale);
        if (compact && _showCompactDetails && GetBackBounds(viewport).Contains(mouse.ToPoint()))
        {
            _showCompactDetails = false;
            return true;
        }

        Rectangle listBounds = GetListBounds(viewport, compact);
        if ((!compact || !_showCompactDetails) && listBounds.Contains(mouse.ToPoint()))
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                Rectangle rowBounds = GetEntryBounds(listBounds, i);
                if (!rowBounds.Contains(mouse.ToPoint()) || !IsVisibleRow(listBounds, rowBounds))
                    continue;

                if (!string.Equals(_selectedId, Entries[i].Id, StringComparison.Ordinal))
                {
                    _selectedId = Entries[i].Id;
                    _nextBuildStateRefreshTick = 0;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f, Pitch = 0.08f });
                }
                _showCompactDetails = compact;
                return true;
            }
        }
        if (compact && !_showCompactDetails)
            return false;

        BlueprintDefinition selected = GetSelected();
        Rectangle detailsBounds = GetDetailsBounds(viewport, compact);
        Rectangle buildBounds = GetBuildButtonBounds(detailsBounds);
        if (selected == null || !buildBounds.Contains(mouse.ToPoint()))
            return false;
        if (_pendingRequest.HasValue)
            return true;

        RefreshBuildState(selected, force: true);
        if (_buildState != BlueprintBuildState.Ready)
        {
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f, Pitch = -0.28f });
            return true;
        }

        _requestBlueprint = selected.Id;
        _resultKey = null;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            int request = ++_nextRequestId;
            if (LuxNet.RequestTrackedBlueprintBuild(ModContent.GetInstance<Luxcinder>(), selected.Id, request))
            {
                _pendingRequest = request;
                _requestExpires = Main.GameUpdateCount + BuildResultTimeout;
            }
            else
                ShowBuildResult("BuildFailed");
        }
        else
            ShowBuildResult(BlueprintPlacementService.TryBuild(Main.LocalPlayer, selected.Id) ? "BuildAccepted" : "BuildFailed");

        _nextBuildStateRefreshTick = 0;
        return true;
    }

    internal static void ReceiveBuildResult(int request, bool success)
    {
        if (_pendingRequest != request)
            return;
        ShowBuildResult(success ? "BuildAccepted" : "BuildFailed");
        _nextBuildStateRefreshTick = 0;
    }

    private static void UpdateBuildFeedback()
    {
        if (_pendingRequest.HasValue && Main.GameUpdateCount >= _requestExpires)
            ShowBuildResult("BuildTimeout");
        if (_resultKey != null && Main.GameUpdateCount >= _resultExpires)
            _resultKey = null;
    }

    private static void ShowBuildResult(string key)
    {
        _pendingRequest = null;
        _resultKey = key;
        _resultExpires = Main.GameUpdateCount + 240;
        SoundEngine.PlaySound(key == "BuildAccepted"
            ? SoundID.MenuOpen with { Volume = .55f }
            : SoundID.MenuTick with { Volume = .42f, Pitch = -.28f });
    }

    internal static void Draw(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, Vector2 mouse, float uiScale)
    {
        RefreshEntries();
        EnsureSelection();
        UpdateBuildFeedback();
        if (Entries.Count == 0)
        {
            DrawText(spriteBatch, font,
                Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.Empty"),
                new Vector2(viewport.X + 4f, viewport.Y + 16f),
                new Color(174, 169, 188) * opacity, 0.74f);
            return;
        }

        bool compact = IsCompact(viewport, uiScale);
        Rectangle listBounds = GetListBounds(viewport, compact);
        _scroll = MathHelper.Clamp(_scroll, 0f, GetMaxScroll(listBounds));
        if (compact)
        {
            if (_showCompactDetails)
            {
                Rectangle back = GetBackBounds(viewport);
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, back, new Color(68, 56, 79) * (.7f * opacity));
                DrawText(spriteBatch, font, Language.GetTextValue(TextRoot + "Back"),
                    new Vector2(back.X + 6, back.Y + 1), Color.White * opacity, .66f);
                DrawDetails(spriteBatch, GetDetailsBounds(viewport, compact), font, opacity, mouse);
            }
            else
                DrawList(spriteBatch, viewport, font, opacity, mouse);
            return;
        }

        Rectangle detailsBounds = GetDetailsBounds(viewport, compact);
        DrawList(spriteBatch, listBounds, font, opacity, mouse);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(listBounds.Right + (int)(ColumnGap * 0.5f), viewport.Y, 1, viewport.Height),
            new Color(112, 99, 130) * (0.42f * opacity));
        DrawDetails(spriteBatch, detailsBounds, font, opacity, mouse);
    }

    private static void DrawList(SpriteBatch spriteBatch, Rectangle bounds,
        DynamicSpriteFont font, float opacity, Vector2 mouse)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            BlueprintDefinition entry = Entries[i];
            Rectangle row = GetEntryBounds(bounds, i);
            if (!IsVisibleRow(bounds, row))
                continue;

            bool hovered = bounds.Contains(mouse.ToPoint()) && row.Contains(mouse.ToPoint());
            bool selected = string.Equals(entry.Id, _selectedId, StringComparison.Ordinal);
            Color background = selected
                ? new Color(91, 70, 116)
                : hovered ? new Color(72, 57, 91) : new Color(49, 42, 59);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, row, background * (0.62f * opacity));
            if (selected || hovered)
            {
                spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                    new Rectangle(row.X, row.Y, 2, row.Height),
                    (selected ? new Color(205, 184, 247) : new Color(145, 126, 173)) * opacity);
            }

            Rectangle iconBounds = new(row.X + 5, row.Y + 3, 52, 52);
            DrawEntryIcon(spriteBatch, entry, iconBounds, hovered, opacity);
            string name = FitSingleLine(font, entry.GetDisplayName(), row.Width - 67f, 0.64f);
            DrawText(spriteBatch, font, name, new Vector2(row.X + 63f, row.Y + 18f),
                (selected ? Color.White : new Color(210, 205, 220)) * opacity, 0.64f);
        }
    }

    private static void DrawEntryIcon(SpriteBatch spriteBatch, BlueprintDefinition entry,
        Rectangle bounds, bool hovered, float opacity)
    {
        if (Icons.TryGetValue(entry.Id, out IconPair pair))
        {
            Texture2D texture = (hovered ? pair.Hover : pair.Normal).Value;
            Vector2 size = texture.Size() * EntryIconScale;
            Vector2 position = new(
                MathF.Round(bounds.Center.X - size.X * 0.5f),
                MathF.Round(bounds.Center.Y - size.Y * 0.5f));
            spriteBatch.Draw(texture, position, null, Color.White * opacity, 0f,
                Vector2.Zero, EntryIconScale, SpriteEffects.None, 0f);
            return;
        }

        DrawBlueprintPreview(spriteBatch, entry, bounds, opacity);
    }

    private static void DrawDetails(SpriteBatch spriteBatch, Rectangle bounds,
        DynamicSpriteFont font, float opacity, Vector2 mouse)
    {
        BlueprintDefinition selected = GetSelected();
        if (selected == null)
            return;

        RefreshBuildState(selected, force: false);
        string name = FitSingleLine(font, selected.GetDisplayName(), bounds.Width, 0.82f);
        DrawText(spriteBatch, font, name, bounds.Location.ToVector2(), Color.White * opacity, 0.82f);

        string size = selected.BuildAction.GetSummaryText(selected);
        DrawText(spriteBatch, font, size, new Vector2(bounds.X, bounds.Y + 21f),
            new Color(164, 157, 184) * opacity, 0.62f);

        Rectangle buildBounds = GetBuildButtonBounds(bounds);
        int footerTop = buildBounds.Y - 24;
        int previewTop = bounds.Y + 38;
        int previewHeight = Math.Clamp(footerTop - previewTop - 47, 0, 132);
        Rectangle previewBounds = new(bounds.X, previewTop, bounds.Width, previewHeight);
        if (previewHeight >= 24)
            DrawBlueprintPreview(spriteBatch, selected, previewBounds, opacity);

        float descriptionY = (previewHeight >= 24 ? previewBounds.Bottom + 7f : previewTop);
        string[] descriptionLines = Utils.WordwrapString(selected.GetDescription(), font,
            bounds.Width, 2, out int descriptionLineCount);
        for (int i = 0; i < descriptionLineCount && i < descriptionLines.Length; i++)
        {
            float y = descriptionY + i * 16f;
            if (y + 16 <= footerTop)
                DrawText(spriteBatch, font, descriptionLines[i],
                    new Vector2(bounds.X, y), new Color(198, 194, 207) * opacity, 0.62f);
        }

        string requirement = selected.BuildAction.GetRequirementText(selected);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(bounds.X, footerTop, bounds.Width, 1),
            new Color(124, 108, 146) * (.56f * opacity));
        DrawText(spriteBatch, font, FitSingleLine(font, requirement, bounds.Width, 0.65f),
            new Vector2(bounds.X, footerTop + 3), new Color(190, 183, 201) * opacity, 0.65f);

        bool canBuild = _buildState == BlueprintBuildState.Ready && !_pendingRequest.HasValue;
        bool buildHovered = canBuild && buildBounds.Contains(mouse.ToPoint());
        Color stateColor = GetBuildStateColor(_buildState);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, buildBounds,
            Color.Lerp(new Color(55, 46, 66), stateColor, buildHovered ? .55f : canBuild ? .30f : .09f) * (.90f * opacity));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(buildBounds.X, buildBounds.Y, 2, buildBounds.Height), stateColor * opacity);

        string buildText = _pendingRequest.HasValue ? "..." : selected.BuildAction.GetCommandText();
        Vector2 buildTextSize = font.MeasureString(buildText) * 0.68f;
        DrawText(spriteBatch, font, buildText,
            new Vector2(buildBounds.Center.X - buildTextSize.X * 0.5f,
                buildBounds.Center.Y - buildTextSize.Y * 0.5f),
            (canBuild ? Color.White : new Color(178, 170, 188)) * opacity, 0.68f);

        string stateText = _pendingRequest.HasValue ? Language.GetTextValue(TextRoot + "BuildPending")
            : _resultKey != null && _requestBlueprint == selected.Id ? Language.GetTextValue(TextRoot + _resultKey)
            : selected.BuildAction.GetStatusText(_buildState);
        DrawText(spriteBatch, font,
            FitSingleLine(font, stateText, bounds.Width - buildBounds.Width - 10f, .66f),
            new Vector2(bounds.X, buildBounds.Y + 6f), stateColor * opacity, .66f);
    }

    private static void DrawBlueprintPreview(SpriteBatch spriteBatch, BlueprintDefinition entry,
        Rectangle bounds, float opacity)
    {
        if (entry == null || entry.TileType <= 0 || entry.TileType >= TextureAssets.Tile.Length)
            return;

        Texture2D texture = TextureAssets.Tile[entry.TileType]?.Value;
        if (texture == null)
            return;

        const int tilePixels = 16;
        int stride = entry.GetFrameStridePixels();
        int baseX = entry.FrameStartXPixels;
        int baseY = entry.FrameStartYPixels + entry.PreviewFrameIndex * entry.GetFrameHeightPixels();
        float scale = MathF.Min(bounds.Width / Math.Max(1f, entry.WidthTiles * tilePixels),
            bounds.Height / Math.Max(1f, entry.HeightTiles * tilePixels));
        scale = MathHelper.Clamp(scale, 0.02f, 1f);
        float drawWidth = entry.WidthTiles * tilePixels * scale;
        float drawHeight = entry.HeightTiles * tilePixels * scale;
        Vector2 origin = new(
            MathF.Round(bounds.Center.X - drawWidth * 0.5f),
            MathF.Round(bounds.Center.Y - drawHeight * 0.5f));

        for (int y = 0; y < entry.HeightTiles; y++)
        {
            int sourceY = baseY + y * stride;
            if (sourceY + tilePixels > texture.Height)
                break;
            for (int x = 0; x < entry.WidthTiles; x++)
            {
                int sourceX = baseX + x * stride;
                if (sourceX + tilePixels > texture.Width)
                    break;
                spriteBatch.Draw(texture,
                    origin + new Vector2(x * tilePixels * scale, y * tilePixels * scale),
                    new Rectangle(sourceX, sourceY, tilePixels, tilePixels),
                    Color.White * opacity, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }
    }

    private static void RefreshEntries()
    {
        if (_registryRevision == BlueprintRegistry.Revision &&
            _unlockRevision == BlueprintWorldSystem.Revision)
            return;

        _registryRevision = BlueprintRegistry.Revision;
        _unlockRevision = BlueprintWorldSystem.Revision;
        Entries.Clear();
        Entries.AddRange(BlueprintRegistry.All
            .Where(entry => entry != null && BlueprintAPI.IsUnlocked(entry.Id))
            .OrderBy(entry => entry.Id, StringComparer.Ordinal));
        EnsureSelection();
    }

    private static void EnsureSelection()
    {
        if (Entries.Count == 0)
        {
            _selectedId = null;
            return;
        }

        if (Entries.Any(entry => string.Equals(entry.Id, _selectedId, StringComparison.Ordinal)))
            return;
        _selectedId = Entries[0].Id;
        _nextBuildStateRefreshTick = 0;
    }

    private static BlueprintDefinition GetSelected()
    {
        EnsureSelection();
        return Entries.FirstOrDefault(entry => string.Equals(entry.Id, _selectedId, StringComparison.Ordinal));
    }

    private static void RefreshBuildState(BlueprintDefinition selected, bool force)
    {
        if (!force && Main.GameUpdateCount < _nextBuildStateRefreshTick)
            return;
        _nextBuildStateRefreshTick = Main.GameUpdateCount + BuildStateRefreshTicks;

        if (!selected.CanBuild(Main.LocalPlayer))
        {
            _buildState = BlueprintBuildState.Locked;
            return;
        }

        _buildState = selected.EvaluateBuild(Main.LocalPlayer).State;
    }

    private static bool IsCompact(Rectangle viewport, float uiScale) =>
        viewport.Width < CompactWidth || viewport.Width * uiScale < CompactScreenWidth;

    private static bool IsVisibleRow(Rectangle list, Rectangle row) =>
        row.Top >= list.Top && row.Bottom <= list.Bottom;

    private static Rectangle GetBackBounds(Rectangle viewport) => new(viewport.X, viewport.Y, 100, 24);

    private static Rectangle GetListBounds(Rectangle viewport, bool compact) => compact ? viewport :
        new(viewport.X, viewport.Y, Math.Min((int)ListWidth, viewport.Width / 2), viewport.Height);

    private static Rectangle GetDetailsBounds(Rectangle viewport, bool compact)
    {
        if (compact)
            return new Rectangle(viewport.X, viewport.Y + 30, viewport.Width, Math.Max(1, viewport.Height - 30));

        Rectangle list = GetListBounds(viewport, compact);
        int x = list.Right + (int)ColumnGap;
        return new Rectangle(x, viewport.Y, Math.Max(1, viewport.Right - x), viewport.Height);
    }

    private static Rectangle GetEntryBounds(Rectangle listBounds, int index) =>
        new(listBounds.X, (int)MathF.Round(listBounds.Y + index * EntryHeight - _scroll),
            listBounds.Width, (int)EntryHeight - 2);

    private static Rectangle GetBuildButtonBounds(Rectangle detailsBounds)
    {
        int width = Math.Min(108, Math.Max(1, detailsBounds.Width / 2));
        return new Rectangle(detailsBounds.Right - width, detailsBounds.Bottom - 31, width, 30);
    }

    private static float GetMaxScroll(Rectangle list) => Math.Max(0f, Entries.Count * EntryHeight - list.Height);

    private static Color GetBuildStateColor(BlueprintBuildState state) => state switch
    {
        BlueprintBuildState.Ready => new Color(157, 220, 171),
        BlueprintBuildState.Blocked => new Color(222, 159, 142),
        BlueprintBuildState.Completed => new Color(155, 205, 184),
        BlueprintBuildState.Restoring => new Color(187, 168, 224),
        BlueprintBuildState.Locked => new Color(157, 153, 168),
        _ => new Color(202, 184, 132),
    };

    private static void DrawText(SpriteBatch spriteBatch, DynamicSpriteFont font,
        string text, Vector2 position, Color color, float scale)
    {
        Utils.DrawBorderStringFourWay(spriteBatch, font, text ?? string.Empty,
            position.X, position.Y, color, Color.Black * (0.65f * color.A / 255f),
            Vector2.Zero, scale);
    }

    private static string FitSingleLine(DynamicSpriteFont font, string text,
        float maxWidth, float scale)
    {
        text ??= string.Empty;
        if (font.MeasureString(text).X * scale <= maxWidth)
            return text;

        const string suffix = "...";
        float suffixWidth = font.MeasureString(suffix).X * scale;
        int length = text.Length;
        while (length > 0 && font.MeasureString(text[..length]).X * scale + suffixWidth > maxWidth)
            length--;
        return text[..length].TrimEnd() + suffix;
    }
}
