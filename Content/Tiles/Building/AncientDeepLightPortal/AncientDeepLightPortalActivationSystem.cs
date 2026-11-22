#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Projectiles.Mission;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalActivationSystem : ModSystem
{
    internal const int ActivationFrameCount = 26;
    internal const int ActivationFramesPerStrip = 13;
    internal const int ActivationFrameWidth = 864;
    internal const int ActivationFrameHeight = 450;
    internal const int ActivationStripWidth = ActivationFrameWidth * ActivationFramesPerStrip;
    internal const int ActivationFlightTicks = 120;
    internal const int ActivationSoundLeadTicks = 18;
    private const int MaskSoundLeadTicks = 6;
    internal const int ActivationTicksPerFrame = 8;
    internal const int LightEffectStartFrame = 18;
    internal const int LightEffectFadeFrames = 4;
    internal const float AmbientLightStrength = 0.20f;

    internal const string ActivationTexturePathStrip1To13 =
        "Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalActivationAnimation1-13";
    internal const string ActivationTexturePathStrip14To26 =
        "Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalActivationAnimation14-26";

    private struct AnimState
    {
        public int Tick;
        public bool MaskStartSoundPlayed;
    }

    private struct BusyState
    {
        public int RemainingTicks;
    }

    private static readonly Dictionary<Point, BusyState> Busy = new();
    private static readonly Dictionary<Point, AnimState> Animations = new();

    private static bool texturesTried;
    private static Texture2D? stripA;
    private static Texture2D? stripB;
    private static bool loadFailureLogged;
    private static ReLogic.Content.Asset<Texture2D>? pendingStripA;
    private static ReLogic.Content.Asset<Texture2D>? pendingStripB;

    public static bool IsAnimating(Point topLeft) => Busy.ContainsKey(topLeft) || Animations.ContainsKey(topLeft);

    public static void Reset(Point topLeft)
    {
        Busy.Remove(topLeft);
        Animations.Remove(topLeft);
    }

    internal static void ResetAll()
    {
        Busy.Clear();
        Animations.Clear();
    }

    public static bool TryBeginActivation(Point topLeft)
    {
        if (global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
            global::Luxcinder.LuxcinderWorld.raniaArrived ||
            global::Luxcinder.LuxcinderWorld.IsRaniaArrivalPending ||
            IsAnimating(topLeft))
            return false;

        Busy[topLeft] = new BusyState { RemainingTicks = ActivationFlightTicks + 30 };

        if (!texturesTried)
            _ = TryLoadStrips();

        return true;
    }

    public static void StartAnimation(Point topLeft)
    {
        if (global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
            global::Luxcinder.LuxcinderWorld.raniaArrived ||
            global::Luxcinder.LuxcinderWorld.IsRaniaArrivalPending ||
            !AncientDeepLightPortalShared.TryGetTopLeft(
                topLeft.X,
                topLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) ||
            actualTopLeft != topLeft ||
            Animations.ContainsKey(topLeft))
            return;

        Busy.Remove(topLeft);
        Animations[topLeft] = new AnimState { Tick = 0 };
    }

    public static bool TryGetAnimationFrame(Point topLeft, out Texture2D texture, out int frameOffsetX, out int frameOffsetY)
    {
        texture = null!;
        frameOffsetX = 0;
        frameOffsetY = 0;

        if (!Animations.TryGetValue(topLeft, out AnimState state) || !TryLoadStrips())
            return false;

        int frame = Math.Clamp(state.Tick / ActivationTicksPerFrame, 0, ActivationFrameCount - 1);
        if (frame < ActivationFramesPerStrip)
        {
            texture = stripA!;
            frameOffsetX = frame * ActivationFrameWidth;
        }
        else
        {
            texture = stripB!;
            frameOffsetX = (frame - ActivationFramesPerStrip) * ActivationFrameWidth;
        }

        return true;
    }

    public static bool TryGetAnimationProgress(Point topLeft, out float progress)
    {
        progress = 0f;
        if (!Animations.TryGetValue(topLeft, out AnimState state))
            return false;

        int totalTicks = ActivationFrameCount * ActivationTicksPerFrame;
        progress = MathHelper.Clamp(state.Tick / (float)Math.Max(1, totalTicks - 1), 0f, 1f);
        return true;
    }

    internal static float GetLightEffectOpacity(Point topLeft)
    {
        if (!Animations.TryGetValue(topLeft, out AnimState state))
            return 0f;

        int startTick = (LightEffectStartFrame - 1) * ActivationTicksPerFrame;
        int fadeTicks = LightEffectFadeFrames * ActivationTicksPerFrame;
        float progress = (state.Tick - startTick) / (float)Math.Max(1, fadeTicks);
        return SmootherStep(progress);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        AncientDeepLightPortalSounds.UpdateMaskPause();
    }

    public override void PostUpdateWorld()
    {
        if (Busy.Count > 0)
        {
            var busyKeys = new List<Point>(Busy.Keys);
            foreach (Point key in busyKeys)
            {
                if (!Busy.TryGetValue(key, out BusyState state))
                    continue;

                state.RemainingTicks--;
                if (state.RemainingTicks <= 0)
                    Busy.Remove(key);
                else
                    Busy[key] = state;
            }
        }

        if (Animations.Count == 0)
            return;

        if (Main.gamePaused || !Main.hasFocus)
            return;

        int totalTicks = ActivationFrameCount * ActivationTicksPerFrame;
        var animationKeys = new List<Point>(Animations.Keys);
        foreach (Point key in animationKeys)
        {
            if (!Animations.TryGetValue(key, out AnimState state))
                continue;

            if (!AncientDeepLightPortalShared.TryGetTopLeft(
                    key.X,
                    key.Y,
                    AncientDeepLightPortalShared.RepairedTileType,
                    out Point actualTopLeft) ||
                actualTopLeft != key)
            {
                Animations.Remove(key);
                continue;
            }

            state.Tick++;
            if (!state.MaskStartSoundPlayed && state.Tick >= totalTicks - MaskSoundLeadTicks)
            {
                state.MaskStartSoundPlayed = true;
                AncientDeepLightPortalSounds.PlayMaskStart(key);
            }

            if (state.Tick < totalTicks)
            {
                Animations[key] = state;
                continue;
            }

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                if (global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
                    RaniaPortalArrivalProjectile.IsActiveForPortal(key))
                    Animations.Remove(key);
                else
                {
                    state.Tick = totalTicks - 1;
                    Animations[key] = state;
                }
                continue;
            }

            if (RaniaArrivalService.BeginPortalArrival(key))
                Animations.Remove(key);
            else
            {
                state.Tick = totalTicks - 1;
                Animations[key] = state;
            }
        }
    }

    public override void OnWorldUnload()
    {
        Busy.Clear();
        Animations.Clear();
        texturesTried = false;
        stripA = null;
        stripB = null;
        loadFailureLogged = false;
        pendingStripA = null;
        pendingStripB = null;
    }

    public override void Unload()
    {
        Busy.Clear();
        Animations.Clear();
        texturesTried = false;
        stripA = null;
        stripB = null;
        loadFailureLogged = false;
        pendingStripA = null;
        pendingStripB = null;
    }

    // Preload the activation strips on the background asset-loading thread as soon
    // as a world loads, so activating the portal does not stall the render thread
    // with two huge ImmediateLoad calls that spike VRAM on low-end hardware.
    public override void OnWorldLoad()
    {
        if (Main.dedServ || texturesTried)
            return;

        try
        {
            pendingStripA = ModContent.Request<Texture2D>("Luxcinder/" + ActivationTexturePathStrip1To13, AssetRequestMode.AsyncLoad);
            pendingStripB = ModContent.Request<Texture2D>("Luxcinder/" + ActivationTexturePathStrip14To26, AssetRequestMode.AsyncLoad);
        }
        catch
        {
            pendingStripA = null;
            pendingStripB = null;
        }
    }

    private static bool TryLoadStrips()
    {
        if (Main.dedServ)
            return false;

        if (texturesTried)
            return stripA != null && stripB != null;

        // Prefer the async-loaded assets if they finished; otherwise fall back to
        // a synchronous load once (still avoids re-allocating on later frames).
        if (pendingStripA != null && pendingStripA.IsLoaded)
            stripA = pendingStripA.Value;
        if (pendingStripB != null && pendingStripB.IsLoaded)
            stripB = pendingStripB.Value;

        texturesTried = true;
        string fullA = "Luxcinder/" + ActivationTexturePathStrip1To13;
        string fullB = "Luxcinder/" + ActivationTexturePathStrip14To26;

        if (stripA == null)
        {
            try { stripA = ModContent.Request<Texture2D>(fullA, AssetRequestMode.ImmediateLoad).Value; }
            catch { stripA = null; }
        }
        if (stripB == null)
        {
            try { stripB = ModContent.Request<Texture2D>(fullB, AssetRequestMode.ImmediateLoad).Value; }
            catch { stripB = null; }
        }

        if (!IsValidStrip(stripA) || !IsValidStrip(stripB))
        {
            stripA = null;
            stripB = null;
            LogLoadFailure();
            return false;
        }

        return true;
    }

    private static bool IsValidStrip(Texture2D? texture)
        => texture != null && texture.Width == ActivationStripWidth && texture.Height == ActivationFrameHeight;

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }

    private static void LogLoadFailure()
    {
        if (loadFailureLogged)
            return;

        loadFailureLogged = true;
        try
        {
            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Error(
                $"[AncientDeepLightPortal] Activation strips must each be {ActivationStripWidth}x{ActivationFrameHeight}: " +
                $"'{ActivationTexturePathStrip1To13}' and '{ActivationTexturePathStrip14To26}'.");
        }
        catch
        {
        }
    }
}
