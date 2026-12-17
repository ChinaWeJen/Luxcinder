using Luxcinder.Common.Graphics.Vfx;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
public sealed class OlympusCrossingWeather : ModPlayer
{
    private const int BreakerX = 304;
    private const int WarningTicks = 72;
    private const int BreakerTicks = 38;
    private const int SquallTicks = 180;
    private int _eventTimer;
    private bool _eventPassed;
    private bool _squall;
    private int _travelDirection;
    private Guid _crossingWorld;

    private float TileX => Player.Center.X / 16f;
    private static float StormAt(float x) => Ramp(x, 147, 233) * (1 - Ramp(x, 367, 457));
    private static float FogAt(float x) => 1 - Ramp(x, 78, 185);

    public override void PreUpdateMovement()
    {
        if (!OlympusCrossing.Active || Player.whoAmI != Main.myPlayer || Player.dead ||
            GetInstance<OlympusVoyage>().Leaving(Player)) return;

        Guid world = Main.ActiveWorldFileData.UniqueId;
        if (_crossingWorld != world)
        {
            _crossingWorld = world;
            _eventTimer = 0;
            _eventPassed = false;
        }
        float x = TileX;
        if (_eventPassed)
        {
            if (x < 190 || x > 418)
                _eventPassed = false;
            return;
        }

        if (_eventTimer == 0)
        {
            if (x is >= 261 and <= 343 && Math.Abs(Player.velocity.X) >= 1f)
            {
                _travelDirection = Math.Sign(Player.velocity.X);
                _squall = Main.rand.NextBool();
                _eventTimer = 1;
                Main.NewText(OlympusCrossing.Text(_squall ? "SquallWarning" : "BreakerWarning"), new Color(177, 217, 230));
            }
            return;
        }

        int impact = ++_eventTimer - WarningTicks;
        if (_squall)
        {
            if (impact >= 0 && x is >= 218 and <= 390 && Player.velocity.X * _travelDirection > 0)
                Player.velocity.X *= .94f;
        }
        else if (impact == 0)
        {
            SoundEngine.PlaySound(SoundID.Thunder, Player.Center);
            if (Math.Abs(x - BreakerX) <= 83 && Player.Bottom.Y >= (OlympusCrossing.DeckY - 4) * 16 &&
                Player.Top.Y <= (OlympusCrossing.WaterY + 6) * 16)
            {
                Player.velocity.X = -_travelDirection * 4.4f;
                Player.velocity.Y = Math.Min(Player.velocity.Y, -3.1f);
            }
        }
        if (impact >= (_squall ? SquallTicks : BreakerTicks))
        {
            _eventTimer = 0;
            _eventPassed = true;
        }
    }

    internal void Draw(SpriteBatch batch)
    {
        float storm = StormAt(TileX);
        float fog = FogAt(TileX) * (1f - OlympusSeawaterSystem.NightAmount());
        float sun = Ramp(TileX, 397, 507);
        int width = Main.screenWidth;
        int height = Main.screenHeight;
        if (width <= 0 || height <= 0) return;
        var texture = TextureAssets.MagicPixel.Value;
        float waterline = Vector2.Transform(
            new Vector2(0f, OlympusCrossing.WaterY * 16f) - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix).Y;
        int airHeight = Math.Clamp((int)MathF.Ceiling(waterline), 0, height);
        Rectangle air = new(0, 0, width, airHeight);
        Rectangle pixel = new(0, 0, 1, 1);
        double time = Main.GlobalTimeWrappedHourly;
        int impact = _eventTimer - WarningTicks;
        float gust = _squall && impact >= 0 && impact < SquallTicks
            ? Ramp(impact, 0, 22) * (1 - Ramp(impact, SquallTicks - 50, SquallTicks))
            : 0f;

        batch.Draw(texture, air, pixel, new Color(14, 38, 67) * (.40f * storm));
        batch.Draw(texture, air, pixel, new Color(195, 216, 223) * (.28f * gust));
        batch.Draw(texture, air, pixel, new Color(255, 194, 115) * (.12f * sun));
        for (int band = 0; band < 11; band++)
        {
            int top = height * band / 11;
            if (top >= airHeight) break;
            int bottom = Math.Min(airHeight, height * (band + 1) / 11);
            float drift = .66f + .34f * MathF.Sin((float)time * 1.15f + band * .58f);
            batch.Draw(texture, new Rectangle(0, top, width, bottom - top), pixel,
                new Color(178, 207, 212) * (fog * drift * .31f));
        }

        if (storm > 0f && airHeight > 0)
        {
            float angle = -.45f - gust * .54f;
            float vertical = MathF.Cos(angle);
            for (int i = 0; i < 128; i++)
            {
                float x = (float)((i * 787 + time * 330 + Math.Max(0, impact) * gust * 17) % (width + 45)) - 20;
                float y = (float)((i * 977 + time * 640) % (height + 35)) - 20;
                if (y >= airHeight) continue;
                float length = Math.Min(10f + i % 14, (airHeight - y) / vertical);
                batch.Draw(texture, new Vector2(x, y), pixel, new Color(179, 214, 238) * (.45f * storm),
                    angle, Vector2.Zero, new Vector2(1f, length), SpriteEffects.None, 0f);
            }
        }

        if (!_squall && impact >= 0 && impact < BreakerTicks)
        {
            float flash = Math.Max(0f, 1f - impact / 13f);
            batch.Draw(texture, air, pixel, new Color(219, 234, 255) * (.26f * flash * VfxSystem.Settings.FlashGain));
            Vector2 world = new((BreakerX + impact * -.72f * _travelDirection) * 16f, OlympusCrossing.WaterY * 16f);
            Vector2 center = Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            for (int i = 0; i < 31; i++)
            {
                float life = 1f - (float)impact / BreakerTicks;
                Vector2 splash = center + new Vector2((i - 15) * 7f + (i % 3) * impact, -MathF.Sin(i * 1.63f) * 21f - 42f * life);
                batch.Draw(texture, new Rectangle((int)splash.X, (int)splash.Y, 4 + i % 5, 2 + i % 4), pixel,
                    new Color(213, 241, 242) * life);
            }
        }
    }

    private static float Ramp(float value, float start, float end) =>
        MathHelper.SmoothStep(0f, 1f, (value - start) / (end - start));
}
