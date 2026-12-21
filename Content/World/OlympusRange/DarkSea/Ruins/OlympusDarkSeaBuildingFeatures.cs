using Luxcinder.Content.World.WholeBuildings;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaBuildingFeatures : ModSystem
{
    private static readonly float[] BellPitch = [-.34f, -.06f, .24f];
    private static readonly Point HighLamp = new(1, 3);
    private static readonly Point LowLamp = new(5, 5);
    private static readonly Color HighColor = new(255, 179, 80);
    private static readonly Color LowColor = new(97, 199, 255);
    private static readonly Color LighthouseColor = new(255, 176, 79);
    private int _ringPosition;

    public override void OnWorldUnload() => _ringPosition = 0;

    internal bool Interact(Player player, WholeBuilding body, BuildingPose pose, Point target)
    {
        var plan = PlanOf(body);
        if (plan == null || Vector2.DistanceSquared(player.Center, pose.ToWorld(target.ToWorldCoordinates())) > 112f * 112f)
            return false;

        Point local = target - body.Bounds.Location;
        local.X -= plan.OverhangAtWidth(body.Bounds.Width);
        int feature = plan.Features.IndexOf(local);
        if (feature < 0)
            return false;

        switch (plan.Id)
        {
            case "wave-organ":
                PlayBell(pose.ToWorld(target.ToWorldCoordinates()), BellPitch[feature]);
                break;
            case "observatory-ship":
                _ringPosition = (_ringPosition + 1) % 3;
                PlayBell(pose.ToWorld(target.ToWorldCoordinates()), -.18f + _ringPosition * .15f);
                break;
            default:
                return false;
        }
        return true;
    }

    public override void PostUpdatePlayers()
    {
        if (!OlympusDarkSea.Local || Main.gameMenu)
            return;

        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            WholeBuilding body = motion.Body;
            var plan = PlanOf(body);
            if (plan == null || Math.Abs(Main.LocalPlayer.Center.X - motion.Pose.Pivot.X) > 720f)
                continue;

            uint tick = Main.GameUpdateCount;
            switch (plan.Id)
            {
                case "two-faced-beacon":
                    float night = OlympusDarkSea.NightAmount();
                    if (HasFeature(body, HighLamp))
                        Lighting.AddLight(At(HighLamp.X, HighLamp.Y), HighColor.ToVector3() * LampStrength(night, .20f));
                    if (HasFeature(body, LowLamp))
                        Lighting.AddLight(At(LowLamp.X, LowLamp.Y), LowColor.ToVector3() * LampStrength(night, .62f));
                    break;
                case OlympusDarkSeaAncientRuins.BrokenCrownLighthouseId:
                    Point lens = OlympusDarkSeaAncientRuins.BrokenCrownLens(body.Bounds.Width);
                    if (HasLighthouseLens(body, lens))
                        Lighting.AddLight(At(lens.X, lens.Y), LighthouseColor.ToVector3() *
                            (.55f + .70f * LampStrength(OlympusDarkSea.NightAmount(), .15f)));
                    break;
                case "tide-gauge":
                    Point spout = plan.Features[0];
                    float lift = OlympusStormSea.LiftAt(motion.Pose.Pivot.X);
                    if (tick % 8 == 0 && lift > 3f && HasFeature(body, spout))
                    {
                        Vector2 at = motion.Pose.ToWorld((body.Bounds.Location + spout).ToWorldCoordinates()) + new Vector2(12, 6);
                        for (int i = 0; i < 3; i++)
                            Dust.NewDustPerfect(at, DustID.Water, new Vector2(1.2f + i * .36f, -1.2f + i * .3f)).noGravity = true;
                    }
                    break;
                case "rain-raft":
                    float x = motion.Pose.Pivot.X;
                    float rain = OlympusDarkSeaWeather.StormAt(x) *
                        OlympusDarkSeaWeather.DownpourAt(x, Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Gust);
                    if (rain > .12f && HasFeature(body, plan.Features[0]))
                    {
                        if (tick % 126 == 0) PlayBell(At(3, 3), .36f, .14f);
                        if (tick % 126 == 29)
                        {
                            Dust.NewDustPerfect(At(6, 4), DustID.Water, new Vector2(1.4f, .8f)).noGravity = true;
                            PlayBell(At(8, 4), -.30f, .19f);
                        }
                    }
                    break;
                case "wave-organ":
                    int overhang = plan.OverhangAtWidth(body.Bounds.Width);
                    for (int i = 0; i < plan.Features.Count; i++)
                    {
                        Point bell = plan.Features[i] + new Point(overhang, 0);
                        if ((tick + (uint)i * 19) % 160 != 0 || !HasFeature(body, bell))
                            continue;
                        Vector2 at = At(bell.X, bell.Y);
                        if (OlympusStormSea.LiftAt(at.X) > 2f)
                            PlayBell(at, BellPitch[i], .24f);
                    }
                    break;
            }

            Vector2 At(int col, int row) => motion.Pose.ToWorld((body.Bounds.Location + new Point(col, row)).ToWorldCoordinates());
        }
    }

    internal void Draw(SpriteBatch batch, WholeBuilding body)
    {
        var plan = PlanOf(body);
        if (plan?.Id == OlympusDarkSeaAncientRuins.BrokenCrownLighthouseId)
        {
            Point lens = OlympusDarkSeaAncientRuins.BrokenCrownLens(body.Bounds.Width);
            if (!HasLighthouseLens(body, lens))
                return;

            Vector2 point = (body.Bounds.Location + lens).ToWorldCoordinates();
            float strength = .48f + .52f * LampStrength(OlympusDarkSea.NightAmount(), .15f);
            Texture2D beam = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/OlympusDarkSea/LighthouseBeam",
                AssetRequestMode.ImmediateLoad).Value;
            batch.Draw(beam, point, beam.Bounds, Color.White * strength, 0f,
                new Vector2(0f, beam.Height * .5f), 1.0f, SpriteEffects.None, 0f);
            DrawLight(batch, point, LighthouseColor * .92f, 7);
            DrawLight(batch, point, new Color(255, 235, 172), 3);
            return;
        }

        if (plan?.Id == "two-faced-beacon")
        {
            float night = OlympusDarkSea.NightAmount();
            DrawLamp(HighLamp, HighColor, .20f);
            DrawLamp(LowLamp, LowColor, .62f);
            return;

            void DrawLamp(Point local, Color color, float threshold)
            {
                if (HasFeature(body, local))
                    DrawLight(batch, (body.Bounds.Location + local).ToWorldCoordinates(),
                        color * (.37f + .63f * LampStrength(night, threshold)), 4);
            }
        }
        if (plan?.Id != "observatory-ship" || !HasFeature(body, plan.Features[0]))
            return;

        Color color = new Color(255, 209, 114) * (_ringPosition == 2 ? .90f : .53f);
        for (int i = 0; i < 3; i++)
        {
            float x = body.Bounds.Left * 16f + 377 + i * 51 + (_ringPosition - 2) * 7;
            float y = body.Bounds.Top * 16f + 192 + (_ringPosition == 2 ? 0 : i * 6);
            DrawLight(batch, new Vector2(x, y), color, 2);
        }
    }

    private static float LampStrength(float night, float threshold) =>
        Math.Clamp((night - threshold) / .32f, 0f, 1f);

    private static void DrawLight(SpriteBatch batch, Vector2 point, Color color, int radius)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new(0, 0, 1, 1);
        for (int row = -radius; row <= radius; row++)
        for (int col = -radius; col <= radius; col++)
            if (Math.Abs(row) + Math.Abs(col) <= radius + 1)
                batch.Draw(pixel, point + new Vector2(col, row), source, color, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
    }

    private static bool HasFeature(WholeBuilding body, Point local)
    {
        Point world = body.Bounds.Location + local;
        return body.OwnsBlock(world.X, world.Y, Main.tile[world.X, world.Y]);
    }

    private static bool HasLighthouseLens(WholeBuilding body, Point local)
    {
        Point world = body.Bounds.Location + local;
        Tile tile = Main.tile[world.X, world.Y];
        // Older lighthouse blueprints used copper for the lens.
        return tile.TileType is TileID.AmberGemspark or TileID.CopperBrick && body.OwnsBlock(world.X, world.Y, tile);
    }

    private static OlympusDarkSeaBuildings.Plan PlanOf(WholeBuilding body) =>
        body.Key.StartsWith(OlympusDarkSeaBuildings.Prefix, StringComparison.Ordinal)
            ? OlympusDarkSeaBuildings.ById(body.Key[OlympusDarkSeaBuildings.Prefix.Length..]) : null;

    private static void PlayBell(Vector2 position, float pitch, float volume = .48f) =>
        SoundEngine.PlaySound(SoundID.Item35 with { Pitch = pitch, Volume = volume }, position);
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaBuildingFeatureTile : GlobalTile
{
    public override void RightClick(int i, int j, int type)
    {
        Point point = new(i, j);
        var motion = OlympusDarkSeaRuinMotion.Near(point, 0, 0);
        if (motion != null && motion.Body.OwnsBlock(i, j, Main.tile[i, j]))
            ModContent.GetInstance<OlympusDarkSeaBuildingFeatures>().Interact(Main.LocalPlayer, motion.Body, motion.Pose, point);
    }
}
