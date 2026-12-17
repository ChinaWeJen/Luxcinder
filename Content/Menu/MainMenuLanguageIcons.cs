#nullable enable
using System.Collections.Generic;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal static class MainMenuLanguageIcons
{
    internal const int Width = 64;
    internal const int Height = 40;
    internal static readonly Vector2 Size = new(Width, Height);
    internal static readonly Vector2 CompactSize = Size * 0.5f;
    private static readonly Dictionary<string, Asset<Texture2D>> Flags = new();

    internal static void Load(Mod mod)
    {
        foreach (var (code, _) in LuxcinderLanguageSystem.Languages)
        {
            string asset = code == LuxcinderLanguageSystem.TraditionalChinese
                ? LuxcinderLanguageSystem.SimplifiedChinese : code;
            Flags.Add(code, ModContent.Request<Texture2D>($"{mod.Name}/Content/Menu/MainMenuUI/Flags/{asset}", AssetRequestMode.ImmediateLoad));
        }
    }

    internal static void Unload() => Flags.Clear();

    internal static Vector2 Fit(int width, int height, bool enlarged = true)
    {
        if (enlarged && width >= Width && height >= Height)
            return Size;

        return width >= CompactSize.X && height >= CompactSize.Y ? CompactSize : Vector2.Zero;
    }

    internal static void Draw(SpriteBatch batch, string culture, Vector2 position, Vector2 size, float opacity)
    {
        if (size == Vector2.Zero)
            return;

        Texture2D texture = Flags[culture].Value;
        Color color = Color.White * opacity;
        if (size == Size)
            batch.Draw(texture, position, null, color, 0f, Vector2.Zero, scale: 1.0f, SpriteEffects.None, 0f);
        else
            batch.Draw(texture, new Rectangle((int)position.X, (int)position.Y, (int)size.X, (int)size.Y), color);
    }
}
