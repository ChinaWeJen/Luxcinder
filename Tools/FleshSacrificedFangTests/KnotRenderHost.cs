using Microsoft.Xna.Framework.Graphics;

namespace Terraria.ModLoader
{
    public enum ModSide { Client }
    public sealed class AutoloadAttribute : Attribute { public ModSide Side { get; set; } }
    public class ModSystem
    {
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void PostUpdateDusts() { }
        public virtual void PostDrawTiles() { }
        public virtual void PostDrawInterface(SpriteBatch batch) { }
    }
}
namespace Terraria.Localization
{
    internal static class Language { internal static string GetTextValue(string key) => key; }
}
namespace Terraria.GameContent
{
    internal static class FontAssets
    {
        internal sealed class TestFont { internal Vector2 MeasureString(string text) => new(text.Length * 9f, 22f); }
        internal static readonly ReLogic.Content.Asset<TestFont> MouseText = new(new());
    }
}
