using Luxcinder.Assets.Register;
using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusVoyageBoat
{
    internal static float DefaultWaterline => (OlympusIsland.Active ? OlympusIsland.SeaLevel : OlympusCrossing.WaterY) * 16f;
    internal static Color HullTint(float night) => Color.Lerp(Color.White, new Color(151, 150, 171), night);

    internal static float LanternIntensityAt(float x, float night) =>
        BoatMount.GetLanternIntensity(night, LanternRainAt(x, night));

    private static float LanternRainAt(float x, float night)
    {
        if (night <= 0f || Main.dedServ) return 0f;
        if (!OlympusCrossing.Active)
            return Main.raining ? Math.Clamp(Main.maxRaining, 0f, 1f) : 0f;

        float squall = Main.LocalPlayer.GetModPlayer<OlympusCrossingWeather>().GetRainEvent().Gust;
        OlympusCrossingIncidents.Current.TryStormWind(x, out _, out float gust);
        float downpour = MathHelper.Lerp(OlympusCrossingWeather.BaseDownpour(night, squall), 1f, gust);
        return OlympusCrossingWeather.StormAt(x) * downpour;
    }

    private static float Phase(float x) => Main.GlobalTimeWrappedHourly * 1.15f + x * .0045f;

    private static float ChopAt(float x) => OlympusCrossing.Active
        ? OlympusCrossingWeather.StormAt(x) : 0f;

    internal static float DeckWorldY(float x, float speed = 0f, float? waterline = null)
    {
        float storm = ChopAt(x);
        float lift = storm > 0f ? OlympusStormSea.LiftAt(x, OlympusStormSea.Phases, storm) : 0f;
        return CalmDeckWorldY(x, speed, waterline) - lift;
    }

    internal static float CalmDeckWorldY(float x, float speed, float? waterline)
    {
        float phase = Phase(x);
        float bowLift = Math.Clamp(speed * .09f, -1.2f, 1.2f);
        return (waterline ?? DefaultWaterline) - BoatMount.DeckHeightAboveWater + MathF.Sin(phase) * 2.2f +
            MathF.Sin(phase * .47f + 1.3f) * .9f - bowLift;
    }

    internal static float CalmRollAt(float x, float speed) =>
        Math.Clamp(-speed * .0035f, -.055f, .055f) + MathF.Sin(Phase(x)) * .018f;

    internal static float RollAt(float x, float speed)
    {
        float roll = CalmRollAt(x, speed);
        if (!OlympusCrossing.Active) return roll;

        const float halfSpan = BoatMount.WalkableDeckHalfWidth;
        Vector3 phases = OlympusStormSea.Phases;
        float left = OlympusStormSea.LiftAt(x - halfSpan, phases);
        float right = OlympusStormSea.LiftAt(x + halfSpan, phases);
        return roll + MathF.Atan2(left - right, halfSpan * 2f);
    }

    internal static float GangwayDeckY(float x)
    {
        float progress = (x - OlympusIsland.GangwayStartX) /
            (OlympusIsland.GangwayEndX - OlympusIsland.GangwayStartX);
        return MathHelper.Lerp(DeckWorldY(OlympusIsland.MooredBoatX), OlympusIsland.PierDeckY,
            Math.Clamp(progress, 0f, 1f));
    }

    internal static bool TryGetPlatformY(float x, float boatX, out float y, float? waterline)
    {
        if (OlympusIsland.Active && boatX == OlympusIsland.MooredBoatX &&
            x >= OlympusIsland.GangwayStartX && x < OlympusIsland.PierWestX)
        {
            y = GangwayDeckY(x);
            return true;
        }

        y = DeckWorldY(boatX, waterline: waterline);
        if (OlympusCrossing.Active)
            y += MathF.Tan(RollAt(boatX, 0f)) * (x - boatX);
        return Math.Abs(x - boatX) <= BoatMount.WalkableDeckHalfWidth;
    }

    internal static void UpdateLanternLights(Player localPlayer)
    {
        float night = OlympusCrossing.NightAmount();
        if (night <= 0f) return;

        BoatMount mount = BoatMount.Instance;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead) continue;

            BoatDriver driver = player.GetModPlayer<BoatDriver>();
            OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            if (driver.Mounted && driver.DrawMountedHull)
            {
                float depth = traveler.WaterspoutDrawDepth;
                mount.AddLanternLight(player.Bottom, driver.Roll, player.direction,
                    driver.LanternIntensity * OlympusWaterspoutBoatMotion.OpacityAtDepth(depth),
                    OlympusWaterspoutBoatMotion.ScaleAtDepth(depth));
            }
            else if (OlympusCrossing.Active && traveler.TryGetEjectedBoat(out var pose))
            {
                (Vector2 deck, float roll) = EjectedHullPose(pose);
                mount.AddLanternLight(deck, roll, pose.Heading,
                    LanternIntensityAt(deck.X, night) * OlympusWaterspoutBoatMotion.OpacityAtDepth(pose.Depth),
                    OlympusWaterspoutBoatMotion.ScaleAtDepth(pose.Depth));
            }
            else if (player == localPlayer && traveler.TryGetParkedBoat(out float x, out int direction))
            {
                Vector2 deck = new(x, DeckWorldY(x, waterline: traveler.MainlandWaterline));
                mount.AddLanternLight(deck, RollAt(x, 0f), direction, LanternIntensityAt(x, night));
            }
        }
    }

    internal static void DrawWorldEffects(SpriteBatch batch, Texture2D pixel)
    {
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead) return;

        OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
        float night = OlympusCrossing.NightAmount();
        if (traveler.WaterWake is BoatWaterWake wake && LuxShader.BoatWaterWake is Effect effect)
            wake.Draw(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
                Main.GameViewMatrix.TransformationMatrix, Main.screenPosition, Main.GameUpdateCount,
                Main.GlobalTimeWrappedHourly, night, ChopAt(player.Center.X),
                OlympusCrossing.Active ? OlympusStormSea.LiftAt : null);

        if (OlympusCrossing.Active)
            DrawEjectedBoats(batch, night);

        if (traveler.TryGetEjectedBoat(out _) || !traveler.TryGetParkedBoat(out float x, out int direction) ||
            x < Main.screenPosition.X - 256f || x > Main.screenPosition.X + Main.screenWidth + 256f)
            return;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            float deckY = DeckWorldY(x, waterline: traveler.MainlandWaterline);
            BoatMount.Instance.DrawHull(batch, (new Vector2(x, deckY) - Main.screenPosition).Floor(),
                HullTint(night), RollAt(x, 0f), direction, LanternIntensityAt(x, night));
            if (OlympusIsland.Active && x == OlympusIsland.MooredBoatX)
                DrawGangway(batch, pixel, deckY);
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawEjectedBoats(SpriteBatch batch, float night)
    {
        bool drawing = false;
        try
        {
            foreach (Player player in Main.ActivePlayers)
            {
                if (player.dead || !player.GetModPlayer<OlympusVoyagePlayer>().TryGetEjectedBoat(out var pose)) continue;
                if (pose.Deck.X < Main.screenPosition.X - 256f || pose.Deck.X > Main.screenPosition.X + Main.screenWidth + 256f)
                    continue;
                if (!drawing)
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                        DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
                    drawing = true;
                }
                (Vector2 deck, float roll) = EjectedHullPose(pose);
                Color tint = HullTint(night) * OlympusWaterspoutBoatMotion.OpacityAtDepth(pose.Depth);
                BoatMount.Instance.DrawHull(batch, (deck - Main.screenPosition).Floor(), tint, roll,
                    pose.Heading, LanternIntensityAt(deck.X, night), OlympusWaterspoutBoatMotion.ScaleAtDepth(pose.Depth));
            }
        }
        finally
        {
            if (drawing) batch.End();
        }
    }

    private static (Vector2 Deck, float Roll) EjectedHullPose(OlympusEjectedBoatPose pose) => pose.Settled
        ? (new Vector2(pose.Deck.X, DeckWorldY(pose.Deck.X)), RollAt(pose.Deck.X, 0f))
        : (pose.Deck, pose.HullRoll);

    internal static void DrawWaveImpacts(SpriteBatch batch)
    {
        if (LuxShader.BoatWaterWake is not Effect effect) return;
        if (OlympusStormSea.RecentBoatImpact is { } crest)
            DrawWaveImpact(batch, effect, crest);
        if (OlympusStormSea.RecentBoatLanding is { } landing)
            DrawWaveImpact(batch, effect, landing);
    }

    private static void DrawWaveImpact(SpriteBatch batch, Effect effect, OlympusStormSea.BoatImpact impact)
    {
        Vector2 screen = impact.Position - Main.screenPosition;
        if (screen.X < -370f || screen.X > Main.screenWidth + 370f) return;

        Vector3 phases = OlympusStormSea.Phases;
        float x = impact.Position.X;
        float originLift = OlympusCrossingWaterDepth.SurfaceWorldY - impact.Position.Y;
        float offset = impact.Heading * BoatWaterWake.ImpactWaterProbe;
        Vector3 waterLevels = new(originLift - OlympusStormSea.LiftAt(x - offset, phases),
            originLift - OlympusStormSea.LiftAt(x, phases), originLift - OlympusStormSea.LiftAt(x + offset, phases));
        BoatWaterWake.DrawImpact(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
            Main.GameViewMatrix.TransformationMatrix, screen, impact.Heading, impact.Age, impact.Strength,
            impact.BreaksCrest, OlympusCrossing.NightAmount(), waterLevels, impact.Ejection, impact.Current);
    }

    private static void DrawGangway(SpriteBatch batch, Texture2D pixel, float deckY)
    {
        Vector2 start = new(OlympusIsland.GangwayStartX, deckY);
        Vector2 end = new(OlympusIsland.GangwayEndX, OlympusIsland.PierDeckY);
        Vector2 ramp = end - start;
        Color wood = Color.Lerp(new(172, 127, 78), new(103, 88, 105), OlympusCrossing.NightAmount());
        batch.Draw(pixel, start - Main.screenPosition, new Rectangle(0, 0, 1, 1), wood, ramp.ToRotation(),
            Vector2.Zero, new Vector2(ramp.Length(), 5f), SpriteEffects.None, 0f);
        batch.Draw(pixel, end - Main.screenPosition, new Rectangle(0, 0, 1, 1), wood, 0f,
            Vector2.Zero, new Vector2(OlympusIsland.PierWestX - end.X, 5f), SpriteEffects.None, 0f);
    }
}
