using ReLogic.Content;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Vehicles.Boats;

public sealed class BoatMount : ModMount
{
    // The 352 x 72 sprite uses two texture pixels per artwork pixel and draws at scale 1.
    internal const float ArtPixelSize = 2f;
    internal const float HullHalfWidth = 88f * ArtPixelSize;
    internal const float WalkableDeckHalfWidth = 54f * ArtPixelSize;
    internal const float DeckHeightAboveWater = 16f * ArtPixelSize;
    private const float DeckOriginY = 16f * ArtPixelSize;
    private static readonly Vector2 LanternCenter = new(48f, 17f);

    private Texture2D _lanternGlow;

    internal static BoatMount Instance => ModContent.GetInstance<BoatMount>();

    public override void SetStaticDefaults()
    {
        MountData.runSpeed = BoatDriver.BoostSpeed;
        MountData.totalFrames = 1;
        MountData.playerYOffsets = [0];
        MountData.yOffset = 21; // Draw at the feet of the 42-pixel-tall rider.
        if (Main.dedServ) return;

        MountData.backTexture = ModContent.Request<Texture2D>(Texture + "_Back", AssetRequestMode.ImmediateLoad);
        _lanternGlow = ModContent.Request<Texture2D>(Texture + "_LanternGlow", AssetRequestMode.ImmediateLoad).Value;
        MountData.textureWidth = MountData.backTexture.Width();
        MountData.textureHeight = MountData.backTexture.Height();
    }

    public override bool UpdateFrame(Player mountedPlayer, int state, Vector2 velocity) => false;

    public override void SetMount(Player player, ref bool skipDust) => skipDust = true;

    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;

    public override bool Draw(List<DrawData> playerDrawData, int drawType, Player drawPlayer,
        ref Texture2D texture, ref Texture2D glowTexture, ref Vector2 drawPosition, ref Rectangle frame,
        ref Color drawColor, ref Color glowColor, ref float rotation, ref SpriteEffects spriteEffects,
        ref Vector2 drawOrigin, ref float drawScale, float shadow)
    {
        BoatDriver driver = drawPlayer.GetModPlayer<BoatDriver>();
        if (shadow != 0f || !driver.DrawMountedHull || drawType != 0)
            return false;

        frame = texture.Bounds;
        drawOrigin = HullOrigin(texture);
        drawColor = driver.HullColor;
        rotation = driver.Roll - driver.RiderRoll;
        spriteEffects = Facing(drawPlayer.direction);
        drawScale = 1.0f;
        glowTexture = _lanternGlow;
        glowColor = LanternGlowColor(driver.LanternIntensity);
        return true;
    }

    internal void DrawHull(SpriteBatch batch, Vector2 deck, Color color, float roll, int direction,
        float lanternIntensity = 0f, float scale = 1.0f)
    {
        Texture2D hull = MountData.backTexture.Value;
        Vector2 origin = HullOrigin(hull);
        SpriteEffects facing = Facing(direction);
        batch.Draw(hull, deck, hull.Bounds, color, roll, origin, scale, facing, 0f);

        if (lanternIntensity > 0f)
            batch.Draw(_lanternGlow, deck, hull.Bounds, LanternGlowColor(lanternIntensity) * (color.A / 255f),
                roll, origin, scale, facing, 0f);
    }

    internal void AddLanternLight(Vector2 deck, float roll, int direction, float intensity, float scale = 1.0f)
    {
        if (intensity <= 0f) return;

        Vector2 offset = LanternCenter - HullOrigin(MountData.backTexture.Value);
        if (direction < 0)
            offset.X = -offset.X;

        Lighting.AddLight(deck + (offset * scale).RotatedBy(roll), new Vector3(.36f, .23f, .12f) * intensity);
    }

    internal bool HoveringHull(Vector2 deck, float roll)
    {
        Texture2D hull = MountData.backTexture.Value;
        Vector2 spritePoint = (Main.MouseWorld - deck).RotatedBy(-roll) + HullOrigin(hull);
        return spritePoint.X >= 0f && spritePoint.X < hull.Width &&
            spritePoint.Y >= 0f && spritePoint.Y < hull.Height;
    }

    internal static float GetLanternIntensity(float night, float rain)
    {
        if (night <= 0f) return 0f;

        float time = Main.GlobalTimeWrappedHourly;
        float storm = MathHelper.SmoothStep(0f, 1f, (rain - .35f) / .65f);
        float flicker = .5f + .30f * MathF.Sin(time * 5.1f) + .20f * MathF.Sin(time * 8.3f + 1.4f);
        return MathHelper.SmoothStep(0f, 1f, night) * (1f - storm * (.12f + .16f * flicker));
    }

    // The texture stores RGB light increments on opaque hull pixels. Zero tint alpha makes the pass additive.
    private static Color LanternGlowColor(float intensity) => new Color(255, 255, 255, 0) * intensity;

    private static Vector2 HullOrigin(Texture2D texture) => new(texture.Width / 2f, DeckOriginY);

    private static SpriteEffects Facing(int direction) =>
        direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
}
