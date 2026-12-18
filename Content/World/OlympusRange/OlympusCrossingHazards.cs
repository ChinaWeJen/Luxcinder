using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class UnchartedDeepSea : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }
}

public sealed class DeepSeaFear : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }
}

internal sealed class OlympusCrossingHazards : ModPlayer
{
    private const float RemainingFlight = .10f;
    private const float SinkSpeed = 1.25f;
    private const int BreathUnitsPerTick = 20;
    private const int ExtraBreathUnitsPerTick = 7;
    private const int UnlimitedHoverReferenceTicks = 320;

    private int _breathRemainder;
    private int _hoverTicks;
    private float _wingLimit;
    private float _flightOrigin;
    private float _flightHeight;
    private bool _heightLimited;

    private static bool InCrossing(Player player) => OlympusCrossing.Active && !player.dead;

    internal static bool InSea(Player player)
    {
        if (!InCrossing(player) || player.Center.Y < OlympusCrossing.WaterY * 16f)
            return false;

        Point point = player.Center.ToTileCoordinates();
        Tile tile = Framing.GetTileSafely(point);
        return tile.LiquidType == LiquidID.Water && tile.LiquidAmount > 0 &&
            player.Center.Y - point.Y * 16f >= (255 - tile.LiquidAmount) * (16f / 255f);
    }

    public override void Load()
    {
        On_Player.WingMovement += LimitWingMovement;
        On_Mount.ResetFlightTime += LimitMountFuel;
        On_Mount.Hover += LimitHover;
        On_Player.CheckDrowning += DrainBreath;
        On_Player.WaterCollision += SinkInWater;
        On_Player.DryCollision += SinkWithWaterMovement;
    }

    public override void Unload()
    {
        On_Player.WingMovement -= LimitWingMovement;
        On_Mount.ResetFlightTime -= LimitMountFuel;
        On_Mount.Hover -= LimitHover;
        On_Player.CheckDrowning -= DrainBreath;
        On_Player.WaterCollision -= SinkInWater;
        On_Player.DryCollision -= SinkWithWaterMovement;
    }

    public override void PreUpdateBuffs()
    {
        if (Main.myPlayer != Player.whoAmI)
            return;

        UpdateZoneBuff(BuffType<UnchartedDeepSea>(), InCrossing(Player));
        UpdateZoneBuff(BuffType<DeepSeaFear>(), InSea(Player));
    }

    private void UpdateZoneBuff(int type, bool active)
    {
        if (active)
            Player.AddBuff(type, 2, quiet: true);
        else
            Player.ClearBuff(type);
    }

    public override void PostUpdateEquips()
    {
        if (!InCrossing(Player))
            return;

        _wingLimit = Player.wingTimeMax * RemainingFlight;
        Player.wingTimeMax = (int)MathF.Ceiling(_wingLimit);
        Player.wingTime = Math.Min(Player.wingTime, _wingLimit);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!InCrossing(Player) || Player.velocity.Y == 0f)
        {
            _heightLimited = false;
            _hoverTicks = 0;
        }

        if (InCrossing(Player) && Player.mount.CanFly() && !Player.mount.CanHover() &&
            Player.controlJump && Player.jump == 0 && Player.mount.FlyTime > 0)
        {
            LimitHeight(Player, Player.mount.FlyTime * Player.jumpSpeed * 1.5f);
        }
    }

    public override void PreUpdateMovement()
    {
        if (!_heightLimited || !InCrossing(Player))
            return;

        // Leave ordinary jumps alone. Once thrust starts, its height ceiling also applies to coasting.
        float heightLeft = Math.Max(0f, _flightHeight - (_flightOrigin - Player.position.Y) * Player.gravDir);
        if (Player.velocity.Y * Player.gravDir < -heightLeft)
            Player.velocity.Y = (heightLeft > 0f ? -heightLeft : .001f) * Player.gravDir;
    }

    public override void UpdateDead()
    {
        _heightLimited = false;
        _hoverTicks = 0;
        _breathRemainder = 0;
    }

    private static void LimitHeight(Player player, float height)
    {
        OlympusCrossingHazards hazards = player.GetModPlayer<OlympusCrossingHazards>();
        if (hazards._heightLimited)
            return;

        hazards._heightLimited = true;
        hazards._flightOrigin = player.position.Y;
        hazards._flightHeight = height;
    }

    private static void LimitWingMovement(On_Player.orig_WingMovement orig, Player player)
    {
        if (!InCrossing(player))
        {
            orig(player);
            return;
        }

        float limit = player.GetModPlayer<OlympusCrossingHazards>()._wingLimit;
        player.wingTime = Math.Min(player.wingTime, limit);
        if (player.wingTime <= 0f)
            return;

        bool brooch = player.empressBrooch;
        player.empressBrooch = false;
        try
        {
            orig(player);
        }
        finally
        {
            player.empressBrooch = brooch;
        }

        player.wingTime = Math.Max(0f, player.wingTime);
        float ascentSpeed = Math.Max(Player.jumpSpeed * 1.5f, -player.velocity.Y * player.gravDir);
        LimitHeight(player, limit * ascentSpeed);
    }

    private static void LimitMountFuel(On_Mount.orig_ResetFlightTime orig, Mount mount, float speed)
    {
        orig(mount, speed);
        if (OlympusCrossing.Active && mount.CanFly() && !Mount.mounts[mount.Type].usesHover)
            mount._flyTime = (int)MathF.Ceiling(mount.FlyTime * RemainingFlight);
    }

    private static bool LimitHover(On_Mount.orig_Hover orig, Mount mount, Player player)
    {
        if (!InCrossing(player) || mount._frameState is not (2 or 4))
            return orig(mount, player);

        Mount.MountData data = Mount.mounts[mount.Type];
        int normalTicks = data.flightTimeMax;
        // Vanilla unlimited mounts ignore fatigue. Use their nominal reserve for this crossing.
        if (mount.Type is not (7 or 8 or 12 or 23 or 44 or 49))
        {
            float fatigueRate = player.gravity / Player.defaultGravity;
            if (player.slowFall)
                fatigueRate /= 3f;
            normalTicks += (int)MathF.Ceiling(data.fatigueMax / Math.Max(.25f, fatigueRate));
        }

        int flightTicks = normalTicks > 0 ? normalTicks : UnlimitedHoverReferenceTicks;
        int limit = (int)MathF.Ceiling(flightTicks * RemainingFlight);
        OlympusCrossingHazards hazards = player.GetModPlayer<OlympusCrossingHazards>();
        if (hazards._hoverTicks >= limit)
        {
            player.velocity.Y += player.gravity * player.gravDir;
            return false;
        }

        hazards._hoverTicks++;
        LimitHeight(player, limit * 8f);
        return orig(mount, player);
    }

    private static void DrainBreath(On_Player.orig_CheckDrowning orig, Player player)
    {
        OlympusCrossingHazards hazards = player.GetModPlayer<OlympusCrossingHazards>();
        if (Main.myPlayer != player.whoAmI || !InSea(player))
        {
            hazards._breathRemainder = 0;
            orig(player);
            return;
        }

        // Keep fractional cooldown progress across breath losses while using vanilla drowning and immunity.
        int breath = player.breath;
        int life = player.statLife;
        int threshold = Math.Max(1, player.breathCDMax) * BreathUnitsPerTick;
        int progress = player.breathCD * BreathUnitsPerTick + hazards._breathRemainder +
            BreathUnitsPerTick + ExtraBreathUnitsPerTick;
        player.breathCD = Math.Min(progress, threshold) / BreathUnitsPerTick - 1;
        orig(player);
        if (player.breath < breath || player.statLife < life)
        {
            int carry = Math.Clamp(progress - threshold, 0, threshold - 1);
            player.breathCD = carry / BreathUnitsPerTick;
            hazards._breathRemainder = carry % BreathUnitsPerTick;
        }
        else
        {
            hazards._breathRemainder = player.breathCD > 0 ? progress % BreathUnitsPerTick : 0;
        }
    }

    private static void SinkInWater(On_Player.orig_WaterCollision orig, Player player, bool fallThrough, bool ignorePlats)
    {
        float speed = AccelerateSinking(player);
        orig(player, fallThrough, ignorePlats);
        if (speed > 0f && player.ShouldFloatInWater && player.velocity.Y == speed * SinkSpeed - .4f)
            player.velocity.Y = speed - .4f;
        else
            RestoreFallVelocity(player, speed);
    }

    private static void SinkWithWaterMovement(On_Player.orig_DryCollision orig, Player player, bool fallThrough, bool ignorePlats)
    {
        float speed = AccelerateSinking(player);
        orig(player, fallThrough, ignorePlats);
        RestoreFallVelocity(player, speed);
    }

    private static float AccelerateSinking(Player player)
    {
        float speed = player.velocity.Y;
        if (speed <= 0f || !InSea(player))
            return 0f;

        player.velocity.Y = speed * SinkSpeed;
        return speed;
    }

    private static void RestoreFallVelocity(Player player, float speed)
    {
        // Scale displacement once per tick. Keep collision responses, including a landing, intact.
        if (speed > 0f && player.velocity.Y == speed * SinkSpeed)
            player.velocity.Y = speed;
    }
}
