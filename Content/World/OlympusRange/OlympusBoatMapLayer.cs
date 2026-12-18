using ReLogic.Content;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusBoatMapLayer : ModMapLayer
{
    private Asset<Texture2D> _icon;

    public override void Load()
    {
        if (!Main.dedServ)
            _icon = ModContent.Request<Texture2D>($"{Mod.Name}/Content/World/OlympusRange/OlympusBoatMapIcon");
    }

    public override Position GetDefaultPosition() => AfterLastVanillaLayer;

    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (!Main.mapFullscreen) return;

        var traveler = Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>();
        if (!traveler.TryGetBoatMapPosition(out Vector2 worldPosition)) return;

        Texture2D icon = _icon.Value;
        Vector2 tilePosition = worldPosition / 16f;
        // Leave room for the player's portrait when the boat is moving with its rider.
        if (traveler.AtHelm && !traveler.OnGangway)
            tilePosition.Y += 10f * context.DrawScale / context.MapScale;

        if (context.Draw(icon, tilePosition, Color.White, new SpriteFrame(1, 1), 1f, 1f, Alignment.Top).IsMouseOver)
            text = Language.GetTextValue("Mods.Luxcinder.Items.OlympusBoatItem.DisplayName");
    }
}
