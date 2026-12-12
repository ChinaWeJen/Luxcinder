#nullable enable
using System;
using Luxcinder.Common.Systems;
using System.Reflection;
using Luxcinder.Common.Hooking;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Menu;

public sealed class WorldStoryProgressIndicatorSystem : ModSystem
{
    private const float TextScale = 0.78f;
    private const float RightPadding = 14f;
    private const float TopPadding = 7f;

    private static FieldInfo? _worldDataField;
    private static MethodInfo? _drawSelfMethod;
    private static Action<Action<UIWorldListItem, SpriteBatch>, UIWorldListItem, SpriteBatch>? _drawSelfHook;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _worldDataField = typeof(AWorldListItem).GetField(
            "_data",
            BindingFlags.Instance | BindingFlags.NonPublic);
        _drawSelfMethod = typeof(UIWorldListItem).GetMethod(
            "DrawSelf",
            BindingFlags.Instance | BindingFlags.NonPublic);

        if (_worldDataField == null || _drawSelfMethod == null)
        {
            Mod.Logger.Warn("Unable to install the world story progress indicator hook.");
            return;
        }

        _drawSelfHook = DrawWorldStoryIndicator;
        MonoModHooks.Add(_drawSelfMethod, _drawSelfHook);
    }

    public override void Unload()
    {
        MonoModHookLifecycle.TryRemove(_drawSelfMethod, _drawSelfHook, Mod, "WorldStoryProgressIndicator: UIWorldListItem.DrawSelf");

        _worldDataField = null;
        _drawSelfMethod = null;
        _drawSelfHook = null;
    }

    private static void DrawWorldStoryIndicator(
        Action<UIWorldListItem, SpriteBatch> original,
        UIWorldListItem worldItem,
        SpriteBatch spriteBatch)
    {
        original(worldItem, spriteBatch);

        if (!TryGetWorldData(worldItem, out WorldFileData worldData) ||
            !HasStartedStory(worldData))
        {
            return;
        }

        string text = Language.GetTextValue("Mods.Luxcinder.UI.WorldSelect.StoryInProgress");
        if (string.IsNullOrWhiteSpace(text) ||
            string.Equals(text, "Mods.Luxcinder.UI.WorldSelect.StoryInProgress", StringComparison.Ordinal))
        {
            text = LuxcinderLanguageSystem.CultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? "正在经历故事发展"
                : "Story in Progress";
        }

        var dimensions = worldItem.GetInnerDimensions();
        var position = new Vector2(
            dimensions.X + dimensions.Width - RightPadding,
            dimensions.Y + TopPadding);
        float pulse = UIPulseEffect.Sample(Main.GlobalTimeWrappedHourly, 0f, 1f, MathHelper.TwoPi / 1.35f);
        Color color = Color.Lerp(new Color(218, 187, 125), new Color(255, 238, 190), pulse * 0.35f);

        Utils.DrawBorderString(
            spriteBatch,
            text,
            position,
            color,
            TextScale,
            anchorx: 1f,
            anchory: 0f);
    }

    private static bool TryGetWorldData(UIWorldListItem worldItem, out WorldFileData worldData)
    {
        worldData = null!;

        try
        {
            if (_worldDataField?.GetValue(worldItem) is not WorldFileData data)
                return false;

            worldData = data;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasStartedStory(WorldFileData worldData)
    {
        try
        {
            var missionSystem = ModContent.GetInstance<MissionWorldSystem>();
            return worldData.TryGetHeaderData(missionSystem, out TagCompound header) &&
                   header.GetBool(MissionWorldSystem.StoryHeaderKey);
        }
        catch
        {
            return false;
        }
    }
}
