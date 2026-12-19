using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Content.Projectiles.Mission;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    // Second opening attack: 冰雷天闪.
    // After 冰然刺骨 the worm flies to a portal at the player's upper-left, teleports through it,
    // bursts out of a portal 40 tiles to the player's right, charges horizontally across the player
    // and leaves a zigzag trail of checkerboard lightning-zone squares behind it. Each square warns
    // with a "[!]" box before a sky bolt strikes it (Asriel's Shocker Breaker boxes).
    internal const int FrostSkyFlyTicks = 32;
    // Slower entry (48 px/tick) keeps the trailing chain from whipping around the portal corner;
    // 74 ticks travels ~3552 px, enough for the ~3222 px head-to-tail chain plus margin.
    internal const int FrostSkyEntryTicks = 74;
    internal const int FrostSkyHiddenTicks = 76;
    internal const int FrostSkyChargeStartTick =
        FrostSkyFlyTicks + FrostSkyEntryTicks + FrostSkyHiddenTicks + 1; // 183 nominal (plus extra orbit delay)
    internal const int FrostSkyCorridorMaxTiles = 500;
    internal const float FrostSkyCorridorTileSize = 16f;
    internal const int FrostSkyCorridorProbeSize = 16;
    internal const int FrostSkyZoneSequenceIntervalTicks = 5; // one [!] every 5 ticks in rounds 1/2
    internal const int FrostSkyRound12WarningTicks = 30; // 0.5s from each [!] to its lightning strike
    internal const int FrostSkyRoundGapTicks = 6;
    // Round 2's [!] sequence continues in the very next 5-tick slot after round 1's last [!],
    // so the lightning waves stay on the same 5-tick cadence across the round boundary.
    internal const int FrostSkyRound2DelayAfterRound1 = FrostSkyZoneSequenceIntervalTicks; // 5
    internal const int FrostSkyRound2ToRound3GapTicks = 15; // 0.25s between round 2 and round 3
    // Round 3 starts its sweep warning so its first strike lands 0.25s after round 2 ends.
    internal const int FrostSkyRound3DelayAfterRound2 = FrostSkyRound12WarningTicks + FrostSkyLightning.ActiveTicks
        + FrostSkyRound2ToRound3GapTicks - FrostSkyZoneWarningTicks; // 30 + 14 + 15 - 42 = 17
    internal const int FrostSkyRound4DelayAfterRound3FirstStrikeTicks = 18; // 0.3s
    // Since sweep warnings are 42 ticks, starting round 4 warning at round 3 warning + 18 makes
    // round 4's first strike land 0.3s after round 3's first strike.
    internal const int FrostSkyRound4DelayAfterRound3 = FrostSkyRound4DelayAfterRound3FirstStrikeTicks; // 18
    internal const int FrostSkyOutroTailTicks = 18;
    internal const int FrostSkyChargeWarningTicks = FrostWormIceSpike.WarningTicks;
    // Infernum DoGChargeGate: idealDestination = target.Center + target.velocity * (36, 27),
    // then Lerp(0.1) + MoveTowards(5px) during the first 80% of the telegraph; last 20% locks.
    internal const float FrostSkyChargePredictLeadX = 36f;
    internal const float FrostSkyChargePredictLeadY = 27f;
    internal const float FrostSkyChargeAimFraction = 0.8f;
    internal const float FrostSkyChargeAimLerp = 0.1f;
    internal const float FrostSkyChargeAimMaxStep = 5f;
    internal const float FrostSkyFlySpeed = 80f;
    internal const float FrostSkyEntrySpeed = 48f;
    internal const float FrostSkyChargeSpeed = 42f;
    internal const float FrostSkyHiddenTravelSpeed = 98f;
    internal const float FrostSkyHiddenReturnSpeed = 90f;
    internal const int FrostSkyPortalEnterTicks = 8;
    internal const float FrostSkyChargeTravel = 1602f;
    internal const int FrostSkyMaxApproachWaitTicks = 110;
    internal const float FrostSkyPortalApproachDot = 0.95f; // ~cos(18 deg)
    internal const float FrostSkyDeparturePortalExtraHoldTicks = 160f;

    internal const float FrostSkyPortalInOffsetX = 70f * 16f;
    internal const float FrostSkyPortalDiameter = 240f;
    internal const float FrostSkyPortalScreenPadding = 24f;
    internal const float FrostSkyPortalCoreRadius = 32f;
    internal const float FrostSkyPortalFadeRadius = 140f;
    internal static readonly Vector2 FrostSkyEntryDirection = Vector2.Normalize(new Vector2(-1f, -1f));

    internal static Vector2 ComputeFrostSkyPortalOut(Vector2 targetCenter, Vector2 screenTopLeft)
    {
        // In singleplayer/client the portal hugs the actual screen top-left corner; a dedicated
        // server has no camera, so it mirrors the same spot from the player's center.
        Vector2 topLeft = Main.netMode == Terraria.ID.NetmodeID.Server
            ? targetCenter - new Vector2(960f, 540f)
            : screenTopLeft;
        float inset = FrostSkyPortalDiameter * 0.5f + FrostSkyPortalScreenPadding;
        return topLeft + new Vector2(inset, inset);
    }

    internal static bool IsFrostSkyPortalApproachAligned(Vector2 headCenter, float heading, Vector2 portalCenter)
    {
        Vector2 toPortal = portalCenter - headCenter;
        float distance = toPortal.Length();
        if (distance <= FrostSkyPortalDiameter * 0.5f)
            return true;
        return Vector2.Dot(heading.ToRotationVector2(), toPortal / distance) >= FrostSkyPortalApproachDot;
    }

    // Lightning zones: 10-tile squares with 10-tile gaps (20-tile pitch) in two checkerboard rows
    // around the charge line. The ~100-tile charge crosses five grid columns.
    internal const float FrostSkyZoneCellSize = 10f * 16f;
    internal const float FrostSkyZoneGap = 10f * 16f;
    internal const float FrostSkyZonePitch = FrostSkyZoneCellSize + FrostSkyZoneGap;
    internal const int FrostSkyZoneWarningTicks = FrostSkyLightning.WarningTicks;
    internal const int FrostSkyZoneActiveTicks = FrostSkyLightning.ActiveTicks;
    internal const int FrostSkyZoneDamage = 26;

    // Rounds 3 & 4: 5-tile cells with 5-tile gaps (10-tile pitch), 10 columns in two checkerboard
    // rows. Round 3 sweeps right-to-left; round 4 is its inverse and sweeps left-to-right.
    internal const float FrostSkySweepCellSize = 5f * 16f;
    // All lightning zones (rounds 1-4) sit on the same horizontal line as the charge path.
    internal const float FrostSkySweepGap = 5f * 16f;
    internal const float FrostSkySweepPitch = FrostSkySweepCellSize + FrostSkySweepGap;
    internal const int FrostSkySweepActiveTicks = 12;
    internal const int FrostSkySweepWindowTicks = 30; // 0.5s from first strike start to last end
    internal const int FrostSkySweepTotalTicks =
        FrostSkySweepWindowTicks;

    internal static float MeasureFrostSkyCorridorLength(Vector2 start, float lineY)
        => MeasureFrostSkyCorridorLength(new Vector2(start.X, lineY), -Vector2.UnitX);

    internal static float MeasureFrostSkyCorridorLength(Vector2 start, Vector2 direction)
    {
        direction = direction.SafeNormalize(-Vector2.UnitX);
        float length = 0f;
        for (int tile = 0; tile < FrostSkyCorridorMaxTiles; tile++)
        {
            float sample = (tile + 0.5f) * FrostSkyCorridorTileSize;
            Vector2 point = start + direction * sample;
            Vector2 probe = point - new Vector2(
                FrostSkyCorridorProbeSize * 0.5f,
                FrostSkyCorridorProbeSize * 0.5f);
            if (Collision.SolidCollision(probe, FrostSkyCorridorProbeSize, FrostSkyCorridorProbeSize))
                break;
            length += FrostSkyCorridorTileSize;
        }
        return length;
    }

    internal static int GetFrostSkyChargeTicks(float corridorLength)
    {
        int ticks = 0;
        float speed = 0f;
        float distance = 0f;
        while (ticks < 400)
        {
            float nextSpeed = MathF.Min(FrostSkyChargeSpeed, speed + 9f);
            if (ticks > 0 && distance + nextSpeed > corridorLength + 0.001f)
                break;
            speed = nextSpeed;
            distance += speed;
            ticks++;
            if (distance >= corridorLength)
                break;
        }
        return Math.Max(1, ticks);
    }

    internal static float GetFrostSkyChargeTravel(float corridorLength)
    {
        int ticks = GetFrostSkyChargeTicks(corridorLength);
        float speed = 0f;
        float distance = 0f;
        for (int i = 0; i < ticks; i++)
        {
            speed = MathF.Min(FrostSkyChargeSpeed, speed + 9f);
            distance += speed;
        }
        return distance;
    }

    internal static int GetFrostSkyZoneColumnCount(float travel)
        => travel >= FrostSkyZoneCellSize
            ? (int)MathF.Floor((travel - FrostSkyZoneCellSize) / FrostSkyZonePitch) + 1
            : 0;

    internal static int GetFrostSkyOppositeZoneColumnCount(float travel)
    {
        float start = FrostSkyZonePitch * 0.5f;
        return travel >= start + FrostSkyZoneCellSize
            ? (int)MathF.Floor((travel - start - FrostSkyZoneCellSize) / FrostSkyZonePitch) + 1
            : 0;
    }

    internal static int GetFrostSkySweepColumnCount(float travel)
        => travel >= FrostSkySweepCellSize
            ? (int)MathF.Floor((travel - FrostSkySweepCellSize) / FrostSkySweepPitch) + 1
            : 0;

    internal static int GetFrostSkyOppositeSweepColumnCount(float travel)
    {
        float start = FrostSkySweepPitch * 0.5f;
        return travel >= start + FrostSkySweepCellSize
            ? (int)MathF.Floor((travel - start - FrostSkySweepCellSize) / FrostSkySweepPitch) + 1
            : 0;
    }

    internal static int GetFrostSkyRound1LastSpawnTick(int chargeStartTick, int round1Columns)
        => chargeStartTick + Math.Max(0, round1Columns - 1) * FrostSkyZoneSequenceIntervalTicks;

    internal static int GetFrostSkySecondRoundTick(int chargeStartTick, int round1Columns)
        => GetFrostSkyRound1LastSpawnTick(chargeStartTick, round1Columns) + FrostSkyRound2DelayAfterRound1;

    internal static int GetFrostSkyRound2LastSpawnTick(int round2StartTick, int round2Columns)
        => round2StartTick + Math.Max(0, round2Columns - 1) * FrostSkyZoneSequenceIntervalTicks;

    internal static int GetFrostSkyRound3WarningStartTick(int round2LastSpawnTick)
        => round2LastSpawnTick + FrostSkyRound3DelayAfterRound2;

    internal static Vector2 PredictFrostSkyChargeTarget(Vector2 targetCenter, Vector2 targetVelocity)
        => targetCenter + targetVelocity * new Vector2(FrostSkyChargePredictLeadX, FrostSkyChargePredictLeadY);

    internal static Vector2 SmoothFrostSkyChargeTarget(Vector2 current, Vector2 ideal)
    {
        Vector2 lerped = Vector2.Lerp(current, ideal, FrostSkyChargeAimLerp);
        Vector2 delta = ideal - lerped;
        float distance = delta.Length();
        if (distance <= FrostSkyChargeAimMaxStep || distance <= 0.0001f)
            return ideal;
        return lerped + delta / distance * FrostSkyChargeAimMaxStep;
    }

    internal static int GetFrostSkyRound4WarningStartTick(int round3WarningStartTick)
        => round3WarningStartTick + FrostSkyRound4DelayAfterRound3;

    internal static int GetFrostSkyStrikeDurationTick(int round4WarningStartTick)
        => round4WarningStartTick + FrostSkyLightning.WarningTicks + FrostSkySweepWindowTicks
            + FrostSkyOutroTailTicks;

    internal static int GetFrostSkySweepStrikeOffset(int order, int totalColumns)
    {
        if (totalColumns <= 1)
            return 0;
        int span = FrostSkySweepWindowTicks - FrostSkySweepActiveTicks;
        return (int)MathF.Round(order * span / (float)(totalColumns - 1));
    }

    private Vector2 _skyPortalOut;
    private Vector2 _skyPortalIn;
    private Vector2 _skyChargeStart;
    private Vector2 _skyChargeAimTarget;
    private Vector2 _skyEntryDirection = FrostSkyEntryDirection;
    private float _skyCorridorLength;
    private int _skyZoneSpawned;
    private int _skyFlyStartTick;

    private int CurrentSkyFlyEndTick => _skyFlyStartTick + FrostSkyFlyTicks - 1;
    private int CurrentSkyEntryEndTick => CurrentSkyFlyEndTick + FrostSkyEntryTicks;
    private int CurrentSkyChargeStartTick => CurrentSkyEntryEndTick + FrostSkyHiddenTicks + 1;
    private int CurrentSkyChargeWarningStartTick => CurrentSkyChargeStartTick - FrostSkyChargeWarningTicks;
    private int CurrentSkyChargeEndTick
        => CurrentSkyChargeStartTick + GetFrostSkyChargeTicks(_skyCorridorLength) - 1;
    private float CurrentSkyChargeTravel => GetFrostSkyChargeTravel(_skyCorridorLength);
    private int CurrentSkyRound1Columns => GetFrostSkyZoneColumnCount(CurrentSkyChargeTravel);
    private int CurrentSkyRound2Columns => GetFrostSkyOppositeZoneColumnCount(CurrentSkyChargeTravel);
    private int CurrentSkySecondRoundTick => GetFrostSkySecondRoundTick(CurrentSkyChargeStartTick, CurrentSkyRound1Columns);
    private int CurrentSkyRound2LastSpawnTick => GetFrostSkyRound2LastSpawnTick(CurrentSkySecondRoundTick, CurrentSkyRound2Columns);
    private int CurrentSkyRound3WarningStartTick => GetFrostSkyRound3WarningStartTick(CurrentSkyRound2LastSpawnTick);
    private int CurrentSkyRound4WarningStartTick => GetFrostSkyRound4WarningStartTick(CurrentSkyRound3WarningStartTick);
    private int CurrentSkyStrikeDurationTick => GetFrostSkyStrikeDurationTick(CurrentSkyRound4WarningStartTick);

    private void UpdateFrostSkyStrike(Player target)
    {
        _headContact = false;
        int timer = _stateTimer;
        if (timer <= 0)
        {
            NPC.alpha = 0;
            return;
        }

        if (timer == 1)
        {
            _frostOrbitCenter = target.Center;
            _skyPortalOut = ComputeFrostSkyPortalOut(target.Center, Main.screenPosition);
            _skyCorridorLength = 0f;
            _skyZoneSpawned = 0;
            _skyFlyStartTick = 0;
            _pathNeedsRebase = false;
            bool aligned = IsFrostSkyPortalApproachAligned(NPC.Center, _turn.Heading, _skyPortalOut);
            if (IsAuthority)
                SpawnFrostSkyPortal(_skyPortalOut, FrostSkyDeparturePortalExtraHoldTicks);
            if (aligned)
            {
                _skyFlyStartTick = timer;
                if (IsAuthority)
                    NPC.netUpdate = true;
            }
        }

        if (_skyFlyStartTick <= 0)
        {
            // The top-left portal is open, but the head has already passed its approach window.
            // Keep orbiting another pass instead of snapping the head around; launch only once the
            // orbit tangent points naturally at the portal (or the safety wait cap expires).
            bool aligned = IsFrostSkyPortalApproachAligned(NPC.Center, _turn.Heading, _skyPortalOut);
            bool timedOut = timer >= FrostSkyMaxApproachWaitTicks;
            if (aligned || timedOut)
            {
                _skyFlyStartTick = timer;
                if (IsAuthority)
                    NPC.netUpdate = true;
            }
            else
            {
                NPC.alpha = 0;
                float radius = GetFrostOrbitRadius(FrostOrbitDurationTicks);
                float speed = GetFrostOrbitSpeed(FrostOrbitDurationTicks);
                SteerFrostOrbit(target, radius, speed);
                return;
            }
        }

        if (timer <= CurrentSkyFlyEndTick)
        {
            NPC.alpha = 0;
            return;
        }

        if (timer <= CurrentSkyEntryEndTick)
        {
            // Head passes through the departure portal; invisible from here on while the body
            // segments stream into the portal one by one (per-segment opacity in Body AI).
            NPC.alpha = 255;
            return;
        }

        if (timer < CurrentSkyChargeStartTick)
        {
            NPC.alpha = 255;
            Vector2 ideal = PredictFrostSkyChargeTarget(target.Center, target.velocity);
            if (timer == CurrentSkyEntryEndTick + 1)
            {
                _skyCorridorLength = 0f;
                _skyZoneSpawned = 0;
                _skyChargeAimTarget = ideal;
                _skyPortalIn = _skyChargeStart = _skyChargeAimTarget + new Vector2(FrostSkyPortalInOffsetX, 0f);
                _steering.Reset();
                _pathNeedsRebase = false;
                if (IsAuthority)
                {
                    CloseFrostSkyDeparturePortals();
                    NPC.netUpdate = true;
                }
            }
            else if (timer < CurrentSkyChargeWarningStartTick)
            {
                _skyChargeAimTarget = ideal;
                _skyPortalIn = _skyChargeStart = _skyChargeAimTarget + new Vector2(FrostSkyPortalInOffsetX, 0f);
            }
            else if (timer == CurrentSkyChargeWarningStartTick)
            {
                // Infernum DoGChargeGate: the charge portal is spawned once at a FIXED position.
                // Only Destination (_skyChargeAimTarget) follows the player's predicted position;
                // the portal itself never moves.
                _skyChargeStart = _skyPortalIn = target.Center + new Vector2(FrostSkyPortalInOffsetX, 0f);
                _skyChargeAimTarget = ideal;
                if (IsAuthority)
                {
                    SpawnFrostSkyPortal(_skyChargeStart, FrostSkyChargeWarningTicks);
                    NPC.netUpdate = true;
                }
            }
            else
            {
                int warningElapsed = timer - CurrentSkyChargeWarningStartTick;
                int aimTicks = (int)MathF.Floor(FrostSkyChargeWarningTicks * FrostSkyChargeAimFraction);
                // DoGChargeGate: aim for the first 80% of the telegraph, freeze the last 20%.
                if (warningElapsed < aimTicks)
                    _skyChargeAimTarget = SmoothFrostSkyChargeTarget(_skyChargeAimTarget, ideal);
            }
            Vector2 toPortal = _skyChargeStart - NPC.Center;
            float distance = toPortal.Length();
            if (distance > 0.5f)
            {
                float travel = MathF.Min(FrostSkyHiddenTravelSpeed, distance);
                NPC.velocity = toPortal / distance * travel;
            }
            else
            {
                NPC.velocity = Vector2.Zero;
                Vector2 hiddenForward = (_skyChargeAimTarget - _skyChargeStart).SafeNormalize(-Vector2.UnitX);
                _bodyTrail.Reset(NPC.Center, hiddenForward, TrailCoverage);
            }
            return;
        }

        if (timer == CurrentSkyChargeStartTick)
        {
            _chargeDirection = (_skyChargeAimTarget - _skyChargeStart).SafeNormalize(-Vector2.UnitX);
            _skyCorridorLength = MeasureFrostSkyCorridorLength(_skyChargeStart, _chargeDirection);
            _skyZoneSpawned = 0;
            _turn.Reset(_chargeDirection.ToRotation(), _turn.AngularVelocity);
            _steering.Reset();
            _bodyTrail.Reset(NPC.Center, _chargeDirection, TrailCoverage);
            if (IsAuthority)
                SpawnFrostSkyPortal(_skyChargeStart + _chargeDirection * CurrentSkyChargeTravel);
            NPC.netUpdate = true;
        }

        if (IsAuthority && timer >= CurrentSkyChargeStartTick)
            SpawnFrostSkyZoneSequenceWarnings(timer);

        if (timer <= CurrentSkyChargeEndTick)
        {
            int chargeEnd = CurrentSkyChargeEndTick;
            int enterStart = chargeEnd - FrostSkyPortalEnterTicks + 1;
            if (timer >= enterStart)
            {
                float enterProgress = MathHelper.Clamp(
                    (timer - enterStart + 1f) / FrostSkyPortalEnterTicks, 0f, 1f);
                NPC.alpha = (int)(255f * enterProgress);
            }
            else
            {
                NPC.alpha = 0;
            }
            _headContact = true;
            // DoGChargeGate emergence: burst straight out of the fixed portal toward the locked
            // destination, so the charge line can be diagonal instead of a fixed horizontal sweep.
            NPC.velocity = _chargeDirection * FrostSkyChargeSpeed;
            return;
        }

        // The worm has vanished into the end portal: while the lightning barrage runs it is
        // temporarily off the field (head and body invisible/frozen, no contact). It slips
        // invisibly under the player and reappears only when the attack ends.
        NPC.alpha = 255;
        Vector2 returnTarget = target.Center + new Vector2(0f, 480f);
        Vector2 returnOffset = returnTarget - NPC.Center;
        float returnDistance = returnOffset.Length();
        NPC.velocity = returnDistance > 1f
            ? returnOffset / returnDistance * MathF.Min(FrostSkyHiddenReturnSpeed, returnDistance)
            : Vector2.Zero;
        // Keep the invisible body straight behind the head so it never coils while off-field.
        _bodyTrail.Reset(NPC.Center, -Vector2.UnitX, TrailCoverage);
        if (timer >= CurrentSkyStrikeDurationTick && IsAuthority)
        {
            NPC.alpha = 0;
            _steering.Reset();
            SetState(AttackState.Burrowing);
        }
    }

    /// <summary>
    /// Per-segment portal opacity, mirroring DoG's EnteringPortal / ApproachAheadSegmentOpacity:
    /// segments fade as they touch the portal they are entering and fade back in as they emerge.
    /// </summary>
    internal float GetBodySegmentOpacity(NPC segment)
    {
        if (_encounterRetreated)
            return 0f;
        if (_state == AttackState.FrostArcDive)
            return _stateTimer <= FrostArcDiveEmergeHiddenTicks || _stateTimer > FrostArcDiveFlightTicks
                ? 0f : NPC.Opacity;
        if (_state != AttackState.FrostSkyStrike)
            return NPC.Opacity;
        int timer = _stateTimer;
        if (_skyFlyStartTick <= 0 || timer <= CurrentSkyFlyEndTick)
            return NPC.Opacity;
        if (timer <= CurrentSkyEntryEndTick)
            return EntryPortalOpacity(segment.Center, _skyPortalOut);
        int chargeEnd = CurrentSkyChargeEndTick;
        if (timer < CurrentSkyChargeStartTick || timer > chargeEnd)
            return 0f;
        float exitAlong = Vector2.Dot(segment.Center - _skyChargeStart, _chargeDirection);
        float exitOpacity = MathHelper.Clamp(exitAlong / FrostSkyPortalFadeRadius, 0f, 1f);
        int enterStart = chargeEnd - FrostSkyPortalEnterTicks + 1;
        float enterProgress = timer >= enterStart
            ? MathHelper.Clamp((timer - enterStart + 1f) / FrostSkyPortalEnterTicks, 0f, 1f)
            : 0f;
        return exitOpacity * (1f - enterProgress);
    }

    private float EntryPortalOpacity(Vector2 position, Vector2 portal)
    {
        Vector2 offset = position - portal;
        float along = Vector2.Dot(offset, _skyEntryDirection);
        if (along >= 0f)
            return 0f;
        float distance = offset.Length();
        return MathHelper.Clamp(
            (distance - FrostSkyPortalCoreRadius) / (FrostSkyPortalFadeRadius - FrostSkyPortalCoreRadius),
            0f, 1f);
    }

    private void SpawnFrostSkyZoneSequenceWarnings(int timer)
    {
        // Round 1: one 10-tile zone every 0.5s, right -> left.
        int round1Columns = CurrentSkyRound1Columns;
        int round1Elapsed = timer - CurrentSkyChargeStartTick;
        if (round1Columns > 0 && round1Elapsed >= 0 && round1Elapsed % FrostSkyZoneSequenceIntervalTicks == 0)
        {
            int order = round1Elapsed / FrostSkyZoneSequenceIntervalTicks;
            if (order < round1Columns)
                SpawnFrostSkyZone(order, opposite: false);
        }
        // Round 2: opposite gaps, one every 0.5s, left -> right.
        int round2Columns = CurrentSkyRound2Columns;
        int round2Start = CurrentSkySecondRoundTick;
        if (round2Columns > 0 && timer >= round2Start)
        {
            int elapsed = timer - round2Start;
            if (elapsed % FrostSkyZoneSequenceIntervalTicks == 0)
            {
                int order = elapsed / FrostSkyZoneSequenceIntervalTicks;
                if (order < round2Columns)
                    SpawnFrostSkyZone(round2Columns - 1 - order, opposite: true);
            }
        }
        SpawnFrostSkySweepWarnings(timer);
    }

    private void SpawnFrostSkySweepWarnings(int timer)
    {
        float travel = CurrentSkyChargeTravel;
        int round3Columns = GetFrostSkySweepColumnCount(travel);
        SpawnFrostSkySweepWave(timer, CurrentSkyRound3WarningStartTick, round3Columns, opposite: false);
        int round4Columns = GetFrostSkyOppositeSweepColumnCount(travel);
        SpawnFrostSkySweepWave(timer, CurrentSkyRound4WarningStartTick, round4Columns, opposite: true);
    }

    private void SpawnFrostSkySweepWave(int timer, int warningStartTick, int columns, bool opposite)
    {
        if (columns <= 0)
            return;
        int elapsed = timer - warningStartTick;
        if (elapsed < 0)
            return;
        for (int order = 0; order < columns; order++)
        {
            if (GetFrostSkySweepStrikeOffset(order, columns) == elapsed)
                SpawnFrostSkySweepZone(order, columns, opposite);
        }
    }

    private void SpawnFrostSkySweepZone(int order, int totalColumns, bool opposite)
    {
        // Lightning zones always stay on the horizontal row; only the worm's predictive charge
        // may angle away from the portal toward the locked destination.
        int column = opposite ? totalColumns - 1 - order : order;
        float x = _skyChargeStart.X - FrostSkySweepCellSize * 0.5f
            - (opposite ? FrostSkySweepPitch * 0.5f : 0f)
            - column * FrostSkySweepPitch;
        SpawnFrostSkyZoneAt(x, _skyChargeStart.Y, FrostSkySweepCellSize, FrostSkySweepActiveTicks);
    }

    private void SpawnFrostSkyPortal(Vector2 point, float extraHoldTicks = 0f)
    {
        int type = ModContent.ProjectileType<IceRiftPortalFx>();
        for (int side = 0; side < 2; side++)
        {
            int index = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                point,
                Vector2.Zero,
                type,
                0,
                0f,
                Main.myPlayer,
                0f,
                side,
                extraHoldTicks);
            if (index < 0 || index >= Main.maxProjectiles)
                continue;
            Projectile portal = Main.projectile[index];
            Vector2 center = portal.Center;
            int diameter = (int)FrostSkyPortalDiameter;
            portal.width = diameter;
            portal.height = diameter;
            portal.position = center - portal.Size * 0.5f;
            portal.netUpdate = true;
        }
    }

    private void CloseFrostSkyDeparturePortals()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile portal = Main.projectile[i];
            if (portal == null || !portal.active || portal.ModProjectile is not IceRiftPortalFx)
                continue;
            if (Vector2.DistanceSquared(portal.Center, _skyPortalOut) > 4f)
                continue;
            if (portal.ai[0] == 0f)
            {
                portal.ai[0] = 2f; // IceRiftPortalFx closing mode: shrink/fade over ClosingFadeTicks
                portal.netUpdate = true;
            }
        }
    }

    private void SpawnFrostSkyZone(int column, bool opposite)
    {
        // Round 1 hits every other 10-tile interval; round 2 is the exact inverse: its zones sit
        // in round 1's gaps (shifted half a pitch) on the same horizontal row, never tilted.
        float x = _skyChargeStart.X - FrostSkyZoneCellSize * 0.5f
            - (opposite ? FrostSkyZonePitch * 0.5f : 0f)
            - column * FrostSkyZonePitch;
        SpawnFrostSkyZoneAt(x, _skyChargeStart.Y, FrostSkyZoneCellSize, FrostSkyZoneActiveTicks, FrostSkyRound12WarningTicks);
    }

    private void SpawnFrostSkyZoneAt(float x, float y, float size, int activeTicks, int warningTicks = FrostSkyZoneWarningTicks)
    {
        int type = ModContent.ProjectileType<FrostSkyLightning>();
        int index = Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            new Vector2(x, y),
            Vector2.Zero,
            type,
            FrostSkyZoneDamage,
            1.5f,
            Main.myPlayer,
            warningTicks + 1,
            size,
            activeTicks);
        if (index >= 0 && index < Main.maxProjectiles)
            Main.projectile[index].netUpdate = true;
    }
}
