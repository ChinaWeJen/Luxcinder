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

    private static readonly List<BlueprintDefinition> Entries = new();
    private static readonly Dictionary<string, IconPair> Icons = new(StringComparer.Ordinal);
    private static int _registryRevision = -1;
    private static int _unlockRevision = -1;
    private static string _selectedId;
    private static float _scroll;
    private static BlueprintBuildState _buildState;
    private static ulong _nextBuildStateRefreshTick;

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
    }

    internal static void Open()
    {
        RefreshEntries();
        EnsureSelection();
        _scroll = 0f;
        _nextBuildStateRefreshTick = 0;
    }

    internal static void HandleScroll(Rectangle viewport)
    {
        int wheel = PlayerInput.ScrollWheelDeltaForUI;
        if (wheel == 0)
            return;

        float maxScroll = GetMaxScroll(viewport);
        _scroll = MathHelper.Clamp(
            _scroll + (wheel < 0 ? ScrollStep : -ScrollStep), 0f, maxScroll);
        PlayerInput.ScrollWheelDeltaForUI = 0;
    }

    internal static bool HandleLeftClick(Vector2 mouse, Rectangle viewport)
    {
        RefreshEntries();
        Rectangle listBounds = GetListBounds(viewport);
        if (listBounds.Contains(mouse.ToPoint()))
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                Rectangle rowBounds = GetEntryBounds(listBounds, i);
                if (!rowBounds.Contains(mouse.ToPoint()))
                    continue;

                if (!string.Equals(_selectedId, Entries[i].Id, StringComparison.Ordinal))
                {
                    _selectedId = Entries[i].Id;
                    _nextBuildStateRefreshTick = 0;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f, Pitch = 0.08f });
                }
                return true;
            }
        }

        BlueprintDefinition selected = GetSelected();
        Rectangle detailsBounds = GetDetailsBounds(viewport);
        Rectangle buildBounds = GetBuildButtonBounds(detailsBounds);
        if (selected == null || !buildBounds.Contains(mouse.ToPoint()))
            return false;

        RefreshBuildState(selected, force: true);
        if (_buildState != BlueprintBuildState.Ready)
        {
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f, Pitch = -0.28f });
            return true;
        }

        // 状态只是界面提示，不能作为建造请求的唯一闸门；服务层会再次校验，避免 UI 与世界状态短暂不同步时点击无反应。
        if (Main.netMode == NetmodeID.MultiplayerClient)
            LuxNet.RequestBlueprintBuild(ModContent.GetInstance<Luxcinder>(), selected.Id);
        else
        {
            bool built = BlueprintPlacementService.TryBuild(Main.LocalPlayer, selected.Id);
            if (!built)
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f, Pitch = -0.28f });
        }

        _nextBuildStateRefreshTick = 0;
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f, Pitch = -0.04f });
        return true;
    }

    internal static void Draw(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, Vector2 mouse)
    {
        RefreshEntries();
        EnsureSelection();
        if (Entries.Count == 0)
        {
            DrawText(spriteBatch, font,
                Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Construction.Empty"),
                new Vector2(viewport.X + 4f, viewport.Y + 16f),
                new Color(174, 169, 188) * opacity, 0.74f);
            return;
        }

        Rectangle listBounds = GetListBounds(viewport);
        Rectangle detailsBounds = GetDetailsBounds(viewport);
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
            if (row.Bottom <= bounds.Top || row.Top >= bounds.Bottom)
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

        int previewHeight = Math.Max(32, Math.Min(132, bounds.Height - 134));
        Rectangle previewBounds = new(bounds.X, bounds.Y + 42, bounds.Width, previewHeight);
        DrawBlueprintPreview(spriteBatch, selected, previewBounds, opacity);

        float descriptionY = previewBounds.Bottom + 7f;
        string[] descriptionLines = Utils.WordwrapString(selected.GetDescription(), font,
            bounds.Width, 2, out int descriptionLineCount);
        for (int i = 0; i < descriptionLineCount && i < descriptionLines.Length; i++)
        {
            DrawText(spriteBatch, font, descriptionLines[i],
                new Vector2(bounds.X, descriptionY + i * 16f),
                new Color(198, 194, 207) * opacity, 0.62f);
        }

        Rectangle buildBounds = GetBuildButtonBounds(bounds);
        string requirement = selected.BuildAction.GetRequirementText(selected);
        DrawText(spriteBatch, font, FitSingleLine(font, requirement, bounds.Width - buildBounds.Width - 12f, 0.6f),
            new Vector2(bounds.X, buildBounds.Y - 17f), new Color(168, 164, 180) * opacity, 0.6f);

        bool buildHovered = buildBounds.Contains(mouse.ToPoint());
        Color stateColor = GetBuildStateColor(_buildState);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, buildBounds,
            Color.Lerp(new Color(55, 46, 66), stateColor, buildHovered ? 0.42f : 0.18f) * (0.82f * opacity));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(buildBounds.X, buildBounds.Y, 2, buildBounds.Height), stateColor * opacity);

        string buildText = selected.BuildAction.GetCommandText();
        Vector2 buildTextSize = font.MeasureString(buildText) * 0.68f;
        DrawText(spriteBatch, font, buildText,
            new Vector2(buildBounds.Center.X - buildTextSize.X * 0.5f,
                buildBounds.Center.Y - buildTextSize.Y * 0.5f),
            Color.White * opacity, 0.68f);

        string stateText = selected.BuildAction.GetStatusText(_buildState);
        DrawText(spriteBatch, font,
            FitSingleLine(font, stateText, bounds.Width - buildBounds.Width - 12f, 0.64f),
            new Vector2(bounds.X, buildBounds.Y + 5f), stateColor * opacity, 0.64f);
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

    private static Rectangle GetListBounds(Rectangle viewport) =>
        new(viewport.X, viewport.Y, Math.Min((int)ListWidth, viewport.Width / 2), viewport.Height);

    private static Rectangle GetDetailsBounds(Rectangle viewport)
    {
        Rectangle list = GetListBounds(viewport);
        int x = list.Right + (int)ColumnGap;
        return new Rectangle(x, viewport.Y, Math.Max(1, viewport.Right - x), viewport.Height);
    }

    private static Rectangle GetEntryBounds(Rectangle listBounds, int index) =>
        new(listBounds.X, (int)MathF.Round(listBounds.Y + index * EntryHeight - _scroll),
            listBounds.Width, (int)EntryHeight - 2);

    private static Rectangle GetBuildButtonBounds(Rectangle detailsBounds) =>
        new(detailsBounds.Right - 108, detailsBounds.Bottom - 29, 108, 27);

    private static float GetMaxScroll(Rectangle viewport)
    {
        Rectangle list = GetListBounds(viewport);
        return Math.Max(0f, Entries.Count * EntryHeight - list.Height);
    }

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
