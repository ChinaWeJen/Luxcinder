using Mono.Cecil.Cil;
using MonoMod.Cil;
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

public sealed class DarkSeaWaterPressure : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Wet}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }
}

internal sealed class OlympusDarkSeaHazards : ModPlayer
{
    private const float RemainingFlight = .10f;
    private const float SinkSpeed = 1.25f;
    private const int BreathUnitsPerTick = 20;
    private const int ExtraBreathUnitsPerTick = 7;
    private const int NemoBreathUnitsPerTick = 32;
    private const int NemoDrowningDamage = 5;
    private const int UnlimitedHoverReferenceTicks = 320;
    private const int PressureStartDepth = 75;
    private const int FullPressureDepth = 300;
    private const int BaseBreath = 200;
    private const int BaseBreathCooldown = 7;
    private const int WaterBreathingCooldown = 49;

    private int _breathRemainder;
    private int _hoverTicks;
    private float _wingLimit;
    private float _flightOrigin;
    private float _flightHeight;
    private bool _heightLimited;

    private static bool InCrossing(Player player) => OlympusDarkSea.At(player.Center.X) && !player.dead;

    internal static bool InSea(Player player)
    {
        if (!InCrossing(player) || player.Center.Y < OlympusDarkSea.WaterY * 16f)
            return false;

        return IsWaterAt(player.Center);
    }

    private static bool IsWaterAt(Vector2 position)
    {
        Point point = position.ToTileCoordinates();
        Tile tile = Framing.GetTileSafely(point);
        return tile.LiquidType == LiquidID.Water && tile.LiquidAmount > 0 &&
            position.Y - point.Y * 16f >= (255 - tile.LiquidAmount) * (16f / 255f);
    }

    private static bool TryGetWaterPressure(Player player, out float pressure)
    {
        pressure = 0f;
        float depth = player.Center.Y / 16f - OlympusDarkSea.WaterY;
        if (depth < PressureStartDepth || player.shimmering || !InSea(player))
            return false;

        // Check the breathing point as well so air pockets can refill the breath meter.
        float headOffset = player.gravDir < 0f ? player.height * .5f : 6f;
        if (!IsWaterAt(new Vector2(player.Center.X, player.position.Y + headOffset)))
            return false;

        pressure = Math.Min(1f, (depth - PressureStartDepth) / (FullPressureDepth - PressureStartDepth));
        return true;
    }

    public override void Load()
    {
        On_Player.WingMovement += LimitWingMovement;
        On_Mount.ResetFlightTime += LimitMountFuel;
        On_Mount.Hover += LimitHover;
        On_Mount.SetMount += BlockNemoMount;
        On_Player.CheckDrowning += DrainBreath;
        IL_Player.CheckDrowning += PatchDrowning;
        On_Player.WaterCollision += SinkInWater;
        On_Player.DryCollision += SinkWithWaterMovement;
    }

    public override void Unload()
    {
        On_Player.WingMovement -= LimitWingMovement;
        On_Mount.ResetFlightTime -= LimitMountFuel;
        On_Mount.Hover -= LimitHover;
        On_Mount.SetMount -= BlockNemoMount;
        On_Player.CheckDrowning -= DrainBreath;
        IL_Player.CheckDrowning -= PatchDrowning;
        On_Player.WaterCollision -= SinkInWater;
        On_Player.DryCollision -= SinkWithWaterMovement;
    }

    public override void PreUpdateBuffs()
    {
        if (Main.myPlayer != Player.whoAmI)
            return;

        UpdateZoneBuff(BuffType<UnchartedDeepSea>(), InCrossing(Player));
        UpdateZoneBuff(BuffType<DeepSeaFear>(), InSea(Player));
        UpdateZoneBuff(BuffType<DarkSeaWaterPressure>(), TryGetWaterPressure(Player, out _));
        UpdateZoneBuff(BuffType<NemoPoint>(), OlympusNemoPoint.Active && !Player.dead);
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
        if (OlympusNemoPoint.Active)
        {
            Player.wingTime = Player.wingTimeMax = 0;
            Player.wingsLogic = 0;
            if (Player.mount.Active) Player.mount.Dismount(Player);
            return;
        }

        if (!InCrossing(Player))
            return;

        _wingLimit = Player.wingTimeMax * RemainingFlight;
        Player.wingTimeMax = (int)MathF.Ceiling(_wingLimit);
        Player.wingTime = Math.Min(Player.wingTime, _wingLimit);
    }

    public override bool CanUseItem(Item item) => !OlympusNemoPoint.Active || item.mountType < 0;

    public override void PostUpdateMiscEffects()
    {
        if (!TryGetWaterPressure(Player, out float pressure))
            return;

        Player.breathMax = LimitBreathBonus(Player.breathMax, BaseBreath, 50, 20, pressure);
        Player.breath = Math.Min(Player.breath, Player.breathMax);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (TryGetWaterPressure(Player, out float pressure))
        {
            bool bypassesWaterDrag = Player.ignoreWater || Player.merman || Player.trident;
            float speed = bypassesWaterDrag
                ? MathHelper.Lerp(.8f, .5f, pressure)
                : MathHelper.Lerp(.9f, .75f, pressure);
            Player.maxRunSpeed *= speed;
            Player.accRunSpeed *= speed;
            Player.runAcceleration *= speed;
        }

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
        OlympusDarkSeaHazards hazards = player.GetModPlayer<OlympusDarkSeaHazards>();
        if (hazards._heightLimited)
            return;

        hazards._heightLimited = true;
        hazards._flightOrigin = player.position.Y;
        hazards._flightHeight = height;
    }

    private static void LimitWingMovement(On_Player.orig_WingMovement orig, Player player)
    {
        if (OlympusNemoPoint.Active)
        {
            player.wingTime = 0f;
            return;
        }

        if (!InCrossing(player))
        {
            orig(player);
            return;
        }

        float limit = player.GetModPlayer<OlympusDarkSeaHazards>()._wingLimit;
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
        bool crossing = OlympusDarkSea.LegacyActive || (!Main.dedServ && Main.LocalPlayer.mount == mount && InCrossing(Main.LocalPlayer));
        if (crossing && mount.CanFly() && !Mount.mounts[mount.Type].usesHover)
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
        OlympusDarkSeaHazards hazards = player.GetModPlayer<OlympusDarkSeaHazards>();
        if (hazards._hoverTicks >= limit)
        {
            player.velocity.Y += player.gravity * player.gravDir;
            return false;
        }

        hazards._hoverTicks++;
        LimitHeight(player, limit * 8f);
        return orig(mount, player);
    }

    private static void BlockNemoMount(On_Mount.orig_SetMount orig, Mount mount, int type, Player player, bool faceLeft)
    {
        if (!OlympusNemoPoint.Active) orig(mount, type, player, faceLeft);
    }

    private static void PatchDrowning(ILContext il)
    {
        var cursor = new ILCursor(il);
        // Keep transformations and swimming abilities. Apply pressure to the final drowning check.
        if (!cursor.TryGotoNext(MoveType.Before,
            i => i.MatchLdloc(out _), i => i.MatchBrfalse(out _), i => i.MatchLdarg(0), i => i.MatchLdarg(0),
            i => i.MatchLdfld<Player>(nameof(Player.breathCD)), i => i.MatchLdcI4(1), i => i.MatchAdd()))
            throw new InvalidOperationException("Cannot locate the breathing branch in Player.CheckDrowning.");

        cursor.Index++;
        cursor.Emit(OpCodes.Ldarg_0);
        cursor.EmitDelegate((bool drowning, Player player) => drowning || TryGetWaterPressure(player, out _));

        if (!cursor.TryGotoNext(MoveType.After, i => i.MatchCall<Player>("get_breathCDMax")))
            throw new InvalidOperationException("Cannot locate the breath cooldown in Player.CheckDrowning.");

        cursor.Emit(OpCodes.Ldarg_0);
        cursor.EmitDelegate(PressureBreathCooldown);

        if (!cursor.TryGotoNext(MoveType.Before,
            i => i.MatchLdfld<Player>(nameof(Player.statLife)), i => i.MatchLdcI4(2), i => i.MatchSub(),
            i => i.MatchStfld<Player>(nameof(Player.statLife))))
            throw new InvalidOperationException("Cannot locate vanilla drowning damage in Player.CheckDrowning.");

        cursor.Index += 2;
        cursor.EmitDelegate((int damage) => OlympusNemoPoint.Active ? NemoDrowningDamage : damage);
    }

    private static int PressureBreathCooldown(int cooldown, Player player)
    {
        if (!TryGetWaterPressure(player, out float pressure))
            return cooldown;

        // Native water breathing becomes a finite reserve. Stacked effects share the same cap.
        if (player.gills || player.accMerman || player.mount.Active && player.mount.Type == MountID.Turtle)
            cooldown = Math.Max(cooldown, WaterBreathingCooldown);

        return LimitBreathBonus(cooldown, BaseBreathCooldown, 21, 10, pressure);
    }

    private static int LimitBreathBonus(int value, int baseline, int entryCap, int deepCap, float pressure)
    {
        if (value <= baseline)
            return value;

        float retained = (value - baseline) * (.5f * (1f - pressure) + .2f * pressure);
        float cap = MathHelper.Lerp(entryCap, deepCap, pressure);
        return baseline + (int)Math.Min(retained, cap);
    }

    private static void DrainBreath(On_Player.orig_CheckDrowning orig, Player player)
    {
        OlympusDarkSeaHazards hazards = player.GetModPlayer<OlympusDarkSeaHazards>();
        bool nemo = OlympusNemoPoint.Active;
        if (Main.myPlayer != player.whoAmI || (nemo ? player.breath <= 0 : !InSea(player)))
        {
            hazards._breathRemainder = 0;
            orig(player);
            return;
        }

        // Keep fractional progress across breath losses using the same cooldown as the drowning check.
        int breath = player.breath;
        int life = player.statLife;
        int threshold = Math.Max(1, PressureBreathCooldown(player.breathCDMax, player)) * BreathUnitsPerTick;
        int rate = nemo ? NemoBreathUnitsPerTick : BreathUnitsPerTick + ExtraBreathUnitsPerTick;
        if (!nemo && TryGetWaterPressure(player, out float pressure))
            rate += (int)MathF.Round(MathHelper.Lerp(3f, 13f, pressure));
        int progress = player.breathCD * BreathUnitsPerTick + hazards._breathRemainder + rate;
        player.breathCD = Math.Min(progress, threshold) / BreathUnitsPerTick - 1;
        orig(player);
        if (player.breath < breath || player.statLife < life)
        {
            int carry = nemo && player.breath == 0 ? 0 : Math.Clamp(progress - threshold, 0, threshold - 1);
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
