using Luxcinder.Assets.Register;
using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusVoyageBoat
{
    internal static float DefaultWaterline => OlympusDarkSea.Active ? OlympusDarkSeaWaterDepth.SurfaceWorldY :
        (OlympusIsland.Active ? OlympusIsland.SeaLevel : OlympusDarkSea.WaterY) * 16f;
    internal static Color HullTintAt(Vector2 deck, float roll)
    {
        // Sample the air just above deck so a wave below the hull does not black it out.
        Vector2 center = deck + new Vector2(0f, -16f).RotatedBy(roll);
        Vector2 span = new Vector2(BoatMount.WalkableDeckHalfWidth * .65f, 0f).RotatedBy(roll);
        Vector3 light = Lighting.GetSubLight(center) * .5f +
            (Lighting.GetSubLight(center - span) + Lighting.GetSubLight(center + span)) * .25f;
        return new Color(light * OlympusDarkSeaLighting.AmbientTintAt(deck.X).ToVector3());
    }

    internal static float LanternIntensityAt(float x, float night) =>
        BoatMount.GetLanternIntensity(night, LanternRainAt(x));

    private static float LanternRainAt(float x)
    {
        if (Main.dedServ) return 0f;
        if (!OlympusDarkSea.At(x))
            return Main.raining ? Math.Clamp(Main.maxRaining, 0f, 1f) : 0f;

        float squall = Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Gust;
        return OlympusDarkSeaWeather.StormAt(x) * OlympusDarkSeaWeather.DownpourAt(x, squall);
    }

    private static float Phase(float x) => Main.GlobalTimeWrappedHourly * 1.15f + x * .0045f;

    private static float ChopAt(float x) => OlympusDarkSea.At(x)
        ? OlympusDarkSeaWeather.StormAt(x) : 0f;

    internal static float DeckWorldY(float x, float speed = 0f, float? waterline = null)
    {
        float storm = ChopAt(x);
        float lift = storm > 0f ? OlympusStormSea.LiftAt(x, OlympusStormSea.Phases, storm) : 0f;
        return CalmDeckWorldY(x, speed, waterline) - lift;
    }

    internal static float CalmDeckWorldY(float x, float speed, float? waterline)
    {
        float phase = Phase(x);
        return (waterline ?? DefaultWaterline) - BoatMount.DeckHeightAboveWater + MathF.Sin(phase) * 2.2f +
            MathF.Sin(phase * .47f + 1.3f) * .9f - BoatDriver.RunningLiftAt(speed);
    }

    internal static float CalmRollAt(float x, float speed) =>
        BoatDriver.RunningTrimAt(speed) + MathF.Sin(Phase(x)) * .018f;

    internal static float RollAt(float x, float speed)
    {
        float roll = CalmRollAt(x, speed);
        if (!OlympusDarkSea.At(x)) return roll;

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
        if (OlympusDarkSea.At(boatX))
            y += MathF.Tan(RollAt(boatX, 0f)) * (x - boatX);
        return Math.Abs(x - boatX) <= BoatMount.WalkableDeckHalfWidth;
    }

    internal static void UpdateLanternLights(Player localPlayer)
    {
        float night = OlympusDarkSea.NightAmount();
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead) continue;

            BoatDriver driver = player.GetModPlayer<BoatDriver>();
            OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            if (driver.Mounted && driver.DrawMountedHull)
            {
                float depth = traveler.WaterspoutDrawDepth;
                BoatMount.AddLanternLight(player.Bottom, driver.Roll, player.direction,
                    driver.LanternIntensity * OlympusWaterspoutBoatMotion.OpacityAtDepth(depth),
                    OlympusWaterspoutBoatMotion.ScaleAtDepth(depth));
            }
            else if (OlympusDarkSea.Active && traveler.TryGetEjectedBoat(out var pose))
            {
                (Vector2 deck, float roll) = EjectedHullPose(pose);
                BoatMount.AddLanternLight(deck, roll, pose.Heading,
                    LanternIntensityAt(deck.X, night) * OlympusWaterspoutBoatMotion.OpacityAtDepth(pose.Depth),
                    OlympusWaterspoutBoatMotion.ScaleAtDepth(pose.Depth));
            }
            else if (player == localPlayer && traveler.TryGetParkedBoat(out float x, out int direction))
            {
                Vector2 deck = new(x, DeckWorldY(x, waterline: traveler.ParkedWaterline));
                BoatMount.AddLanternLight(deck, RollAt(x, 0f), direction, LanternIntensityAt(x, night));
            }
        }
    }

    internal static void DrawWorldEffects(SpriteBatch batch)
    {
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead) return;

        OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
        float night = OlympusDarkSea.NightAmount();
        if (traveler.WaterWake is BoatWaterWake wake && LuxShader.BoatWaterWake is Effect effect)
            wake.Draw(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
                Main.GameViewMatrix.TransformationMatrix, Main.screenPosition, Main.GameUpdateCount,
                Main.GlobalTimeWrappedHourly, night, ChopAt(player.Center.X),
                GetInstance<OlympusSeaReflectionSystem>().WakeProjectionAt(player.Center.X),
                OlympusDarkSea.Active ? WakeLiftAt : null,
                !OlympusVoyagePlayer.InVoyageWorld ? OlympusMainlandSea.WakeSurfaceAt : null, WakeHitsTerrain);

        if (OlympusDarkSea.Active)
            DrawEjectedBoats(batch, night);
    }

    private static float WakeLiftAt(float x)
    {
        if (!OlympusDarkSea.At(x)) return 0f;
        float lift = OlympusStormSea.LiftAt(x);
        return lift > 0f && OlympusDarkSeaWaterDepth.OpenWater(x, OlympusDarkSeaWaterDepth.SurfaceWorldY,
            ignoreFloatingBuildings: true) ? lift : 0f;
    }

    private static bool WakeHitsTerrain(Vector2 position, int width, int height) => OlympusDarkSea.Active
        ? OlympusDarkSeaRuinPlayerCollision.HitsTerrainAtFeet(position + new Vector2(width * .5f, height), width, height)
        : Collision.SolidCollision(position, width, height);

    internal static void DrawParkedBoat(SpriteBatch batch, Texture2D pixel, bool inCrossing)
    {
        if (!TryGetVisibleParkedDeck(out Vector2 deck, out int direction) ||
            OlympusDarkSea.At(deck.X) != inCrossing)
            return;

        float roll = RollAt(deck.X, 0f);
        float lantern = LanternIntensityAt(deck.X, OlympusDarkSea.NightAmount());
        float? waterline = Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().ParkedWaterline;
        GetInstance<OlympusBoatWaterDrawing>().DrawWorldHull(batch, deck, HullTintAt(deck, roll), roll, direction, lantern, waterline);
        if (!OlympusIsland.Active || deck.X != OlympusIsland.MooredBoatX)
            return;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try { DrawGangway(batch, pixel, deck.Y); }
        finally { batch.End(); }
    }

    private static bool TryGetVisibleParkedDeck(out Vector2 deck, out int direction)
    {
        deck = Vector2.Zero;
        direction = 0;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead) return false;

        OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
        if (traveler.TryGetEjectedBoat(out _) || !traveler.TryGetParkedBoat(out float x, out direction) ||
            x < Main.screenPosition.X - 256f || x > Main.screenPosition.X + Main.screenWidth + 256f)
            return false;

        deck = new Vector2(x, DeckWorldY(x, waterline: traveler.ParkedWaterline));
        return true;
    }

    private static void DrawEjectedBoats(SpriteBatch batch, float night)
    {
        var material = GetInstance<OlympusBoatWaterDrawing>();
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || !player.GetModPlayer<OlympusVoyagePlayer>().TryGetEjectedBoat(out var pose)) continue;
            if (pose.Deck.X < Main.screenPosition.X - 256f || pose.Deck.X > Main.screenPosition.X + Main.screenWidth + 256f)
                continue;

            (Vector2 deck, float roll) = EjectedHullPose(pose);
            Color tint = HullTintAt(deck, roll) * OlympusWaterspoutBoatMotion.OpacityAtDepth(pose.Depth);
            material.DrawWorldHull(batch, deck, tint, roll, pose.Heading, LanternIntensityAt(deck.X, night),
                scale: OlympusWaterspoutBoatMotion.ScaleAtDepth(pose.Depth));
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
        float originLift = OlympusDarkSeaWaterDepth.SurfaceWorldY - impact.Position.Y;
        float offset = impact.Heading * BoatWaterWake.ImpactWaterProbe;
        Vector3 waterLevels = new(originLift - OlympusStormSea.LiftAt(x - offset, phases),
            originLift - OlympusStormSea.LiftAt(x, phases), originLift - OlympusStormSea.LiftAt(x + offset, phases));
        BoatWaterWake.DrawImpact(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
            Main.GameViewMatrix.TransformationMatrix, screen, impact.Heading, impact.Age, impact.Strength,
            impact.BreaksCrest, OlympusDarkSea.NightAmount(), waterLevels, impact.Ejection, impact.Current);
    }

    private static void DrawGangway(SpriteBatch batch, Texture2D pixel, float deckY)
    {
        Vector2 start = new(OlympusIsland.GangwayStartX, deckY);
        Vector2 end = new(OlympusIsland.GangwayEndX, OlympusIsland.PierDeckY);
        Vector2 ramp = end - start;
        Vector2 midpoint = (start + end) * .5f - new Vector2(0f, 8f);
        Color wood = new Color(172, 127, 78).MultiplyRGB(new Color(
            Lighting.GetSubLight(midpoint) * OlympusDarkSeaLighting.AmbientTintAt(midpoint.X).ToVector3()));
        batch.Draw(pixel, start - Main.screenPosition, new Rectangle(0, 0, 1, 1), wood, ramp.ToRotation(),
            Vector2.Zero, new Vector2(ramp.Length(), 5f), SpriteEffects.None, 0f);
        batch.Draw(pixel, end - Main.screenPosition, new Rectangle(0, 0, 1, 1), wood, 0f,
            Vector2.Zero, new Vector2(OlympusIsland.PierWestX - end.X, 5f), SpriteEffects.None, 0f);
    }
}
