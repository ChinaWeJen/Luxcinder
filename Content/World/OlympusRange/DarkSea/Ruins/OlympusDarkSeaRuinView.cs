namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusDarkSeaRuinView
{
    private const int LeadPixels = 320;
    private const int TileOverhang = 16;
    private const int ServerHalfWidth = 1920;

    internal static bool InDrawRange(Rectangle tiles, Matrix worldToScreen, Vector2 viewport)
    {
        float left = tiles.Left * 16f - TileOverhang;
        float top = tiles.Top * 16f - TileOverhang;
        float right = tiles.Right * 16f + TileOverhang;
        float bottom = tiles.Bottom * 16f + TileOverhang;
        Vector2 a = Vector2.Transform(new Vector2(left, top), worldToScreen);
        Vector2 b = Vector2.Transform(new Vector2(right, top), worldToScreen);
        Vector2 c = Vector2.Transform(new Vector2(left, bottom), worldToScreen);
        Vector2 d = Vector2.Transform(new Vector2(right, bottom), worldToScreen);
        Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
        Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
        return max.X >= -LeadPixels && max.Y >= -LeadPixels &&
            min.X <= viewport.X + LeadPixels && min.Y <= viewport.Y + LeadPixels;
    }

    internal static bool CanPlaceOutsideView(Rectangle tiles)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            // Placement is decided during update using the last camera position. Leave room
            // for the next camera update, and for the hull to start rocking as it enters view.
            Matrix transform = Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0f) *
                Main.GameViewMatrix.TransformationMatrix;
            return !InDrawRange(tiles, transform, new Vector2(Main.screenWidth, Main.screenHeight));
        }

        // The server has no client camera. Keep clear of both horizontal view edges even
        // for a 3840 px view at native zoom. The ruin stays near the sailing waterline.
        float clearance = ServerHalfWidth + LeadPixels + TileOverhang;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player.active && !player.dead &&
                player.Center.X + clearance >= tiles.Left * 16f &&
                player.Center.X - clearance <= tiles.Right * 16f)
                return false;
        }
        return true;
    }
}
