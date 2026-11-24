#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

public sealed class PortalCollapseSystem : ModSystem
{
    private const string WarningKey = "Mods.Luxcinder.World.AncientDeepLightPortal.CollapseWarning";
    private const float AudienceRange = 2400f;
    private static readonly Color WarningColor = new(192, 155, 245);
    private static readonly VfxPreset AirWave = new(VfxKind.PressureWave, PortalCollapseTimeline.WaveExtent,
        PortalCollapseTimeline.WaveTicks, new Color(122, 146, 167), new Color(83, 97, 128), Glow: 0.34f, Distortion: 0.7f);

    private enum Phase : byte { Powered, Warning, Collapsing, Spent }

    private static Phase _phase;
    private static double _remainingDay, _remainingWarning;
    private static long _lastTimestamp;
    private static double _collapseSeconds;
    private static int _lastPresented;
    private static Point _portal;
    private static VfxHandle _wave;
    private static SlotId _burstSound = SlotId.Invalid;

    internal static Vector2 CrystalLocal => new(PortalActivationTimeline.HoverX, PortalActivationTimeline.HoverY);
    internal static bool IsSpent => _phase == Phase.Spent;
    internal static bool HasPower => LuxcinderWorld.ancientDeepLightPortalActivated && !IsSpent;
    internal static bool AllowsRebound => HasPower && _phase != Phase.Collapsing;
    internal static bool IsCollapsing => _phase == Phase.Collapsing;
    private static int Age => Math.Min(PortalCollapseTimeline.End, (int)(_collapseSeconds * 60.0 + 0.000001));
    internal static int AgeAt(Point portal) => IsCollapsing && portal == _portal ? Age : -1;
    internal static Vector2 ApertureOrigin(Point portal) => new(portal.X * 16f + AncientDeepLightPortalShared.InteriorOffsetX,
        portal.Y * 16f + AncientDeepLightPortalShared.InteriorOffsetY);

    internal static float AmbientGain
    {
        get
        {
            if (IsSpent) return 0f;
            if (!IsCollapsing || Age < PortalCollapseTimeline.Crack) return 1f;
            int age = Age;
            float duck = MathHelper.Lerp(1f, 0.24f, PortalActivationTimeline.Ease(
                (age - PortalCollapseTimeline.Crack) / 20f));
            return duck * PortalCollapseTimeline.RemainingPower(age);
        }
    }

    public override void ClearWorld() => Reset();
    public override void OnWorldLoad() => ClearWorld();
    public override void OnWorldUnload() => Reset();

    internal static void Reset()
    {
        StopPresentation();
        _phase = Phase.Powered;
        _remainingDay = PortalCollapseTimeline.WorldDay;
        _remainingWarning = PortalCollapseTimeline.WarningSeconds;
        _lastTimestamp = 0;
        _collapseSeconds = 0;
        _lastPresented = -1;
        _portal = default;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!LuxcinderWorld.ancientDeepLightPortalActivated) return;
        tag["portalPowerPhase"] = (int)_phase;
        tag["portalPowerDay"] = _remainingDay;
        if (_phase == Phase.Warning) tag["portalPowerWarning"] = _remainingWarning;
        if (IsCollapsing)
        {
            tag["portalPowerAge"] = Age;
            tag["portalPowerX"] = _portal.X;
            tag["portalPowerY"] = _portal.Y;
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (!tag.ContainsKey("portalPowerPhase")) return;
        _phase = (Phase)Math.Clamp(tag.GetInt("portalPowerPhase"), 0, (int)Phase.Spent);
        _remainingDay = Math.Clamp(tag.GetDouble("portalPowerDay"), 0, PortalCollapseTimeline.WorldDay);
        if (_phase == Phase.Warning)
            _remainingWarning = Math.Clamp(tag.GetDouble("portalPowerWarning"), 0, PortalCollapseTimeline.WarningSeconds);
        if (IsCollapsing)
            RestoreCollapse(new Point(tag.GetInt("portalPowerX"), tag.GetInt("portalPowerY")), tag.GetInt("portalPowerAge"));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((byte)_phase);
        if (IsCollapsing)
        {
            writer.Write((short)_portal.X);
            writer.Write((short)_portal.Y);
            writer.Write((byte)Math.Clamp(Age, 0, PortalCollapseTimeline.End));
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        Phase phase = (Phase)reader.ReadByte();
        if (phase == Phase.Collapsing)
        {
            Point portal = new(reader.ReadInt16(), reader.ReadInt16());
            int age = reader.ReadByte();
            if (!IsCollapsing || portal != _portal) RestoreCollapse(portal, age);
        }
        _phase = phase;
        if (!IsCollapsing) StopPresentation();
    }

    private static void RestoreCollapse(Point portal, int age)
    {
        _portal = portal;
        _collapseSeconds = Math.Clamp(age, 0, PortalCollapseTimeline.End) / 60.0;
        _lastTimestamp = 0;
        _lastPresented = Age > 0 ? Age : -1;
    }

    public override void PostUpdateTime()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _phase != Phase.Powered || !HasPower) return;
        _remainingDay = Math.Max(0, _remainingDay - Main.dayRate);
        if (_remainingDay > 0 || !TryGetPortal(out Point portal)) return;
        _phase = Phase.Warning;
        _lastTimestamp = Stopwatch.GetTimestamp();
        WarnPlayers(ApertureOrigin(portal) + CrystalLocal);
        Sync();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gamePaused || Main.gameMenu) _lastTimestamp = 0;
    }

    public override void PostUpdateEverything()
    {
        if (!LuxcinderWorld.ancientDeepLightPortalActivated) return;
        if (Main.netMode == NetmodeID.SinglePlayer && (Main.gamePaused || Main.gameMenu)) return;
        if (IsCollapsing)
            _collapseSeconds += ElapsedSeconds();
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (_phase == Phase.Warning) UpdateWarning();
            if (IsCollapsing && (Age >= PortalCollapseTimeline.End || !IsValidPortal(_portal)))
            {
                _phase = Phase.Spent;
                StopPresentation();
                Sync();
            }
        }
        if (!Main.dedServ && IsCollapsing) Present(Age);
    }

    private static void UpdateWarning()
    {
        _remainingWarning -= ElapsedSeconds();
        double prelude = PortalCollapseTimeline.Burst / 60.0;
        if (_remainingWarning > prelude) return;
        if (TryGetPortal(out Point portal))
        {
            _phase = Phase.Collapsing;
            RestoreCollapse(portal, 0);
            _collapseSeconds = prelude - _remainingWarning;
            _lastTimestamp = Stopwatch.GetTimestamp();
        }
        else _phase = Phase.Spent;
        Sync();
    }

    private static double ElapsedSeconds()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = _lastTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_lastTimestamp, now).TotalSeconds;
        _lastTimestamp = now;
        return elapsed;
    }

    private static bool TryGetPortal(out Point portal)
    {
        portal = default;
        if (!LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int x, out int y)) return false;
        portal = new Point(x, y);
        return IsValidPortal(portal);
    }

    private static bool IsValidPortal(Point portal) => AncientDeepLightPortalShared.TryGetTopLeft(
        portal.X, portal.Y, AncientDeepLightPortalShared.RepairedTileType, out Point resolved) && resolved == portal;

    private static void WarnPlayers(Vector2 crystal)
    {
        foreach (Player player in Main.ActivePlayers)
        {
            if (Vector2.DistanceSquared(player.Center, crystal) > AudienceRange * AudienceRange) continue;
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.SendChatMessageToClient(NetworkText.FromKey(WarningKey), WarningColor, player.whoAmI);
            else if (player.whoAmI == Main.myPlayer)
                Main.NewText(Language.GetTextValue(WarningKey), WarningColor);
        }
    }

    private static void Sync()
    {
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    private static void Present(int age)
    {
        Vector2 crystal = ApertureOrigin(_portal) + CrystalLocal;
        bool nearby = Main.LocalPlayer.active &&
            Vector2.DistanceSquared(Main.LocalPlayer.Center, crystal) <= AudienceRange * AudienceRange;
        if (nearby && _lastPresented < PortalCollapseTimeline.Crack && age >= PortalCollapseTimeline.Crack &&
            age < PortalCollapseTimeline.Crack + 6)
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = 0.12f }, crystal);
        if (nearby && _lastPresented < PortalCollapseTimeline.Burst && age >= PortalCollapseTimeline.Burst &&
            age < PortalCollapseTimeline.Burst + 6)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.85f, Pitch = -0.17f }, crystal);
            _burstSound = SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.8f, Pitch = -0.36f }, crystal);
            ScreenShakeSystem.ShakeAt(crystal, 11f, 1250f);
        }
        int waveAge = age - PortalCollapseTimeline.Burst;
        if (nearby && waveAge is >= 0 and < PortalCollapseTimeline.WaveTicks)
        {
            if (!_wave.IsActive)
                _wave = LuxVfx.Emit(AirWave, crystal, new VfxOptions
                {
                    Intensity = 0.66f, ScreenDistortion = 1.75f, Priority = 9, Layer = VfxLayer.OverWorld
                });
            LuxVfx.SetExternalAge(_wave, waveAge);
        }
        else
        {
            _wave.Stop(0);
            _wave = default;
        }
        if (_burstSound != SlotId.Invalid &&
            SoundEngine.TryGetActiveSound(_burstSound, out ActiveSound? burst) && burst != null)
        {
            burst.Volume = 0.8f * (1f - PortalActivationTimeline.Ease((waveAge - 23) / 22f));
            if (waveAge >= PortalCollapseTimeline.WaveTicks) burst.Stop();
        }
        _lastPresented = age;
    }

    private static void StopPresentation()
    {
        _wave.Stop(0);
        _wave = default;
        if (_burstSound != SlotId.Invalid &&
            SoundEngine.TryGetActiveSound(_burstSound, out ActiveSound? burst) && burst != null)
            burst.Stop();
        _burstSound = SlotId.Invalid;
    }
}
