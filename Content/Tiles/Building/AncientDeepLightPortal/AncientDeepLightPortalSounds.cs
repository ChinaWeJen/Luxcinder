#nullable enable
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalSounds
{
    private const string RepairSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalRepairSoundEffect";
    private const string ActivationSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalActivationSoundEffect";
    private const string MaskStartSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/MaskStartSound";
    private const string AmbientSoundPath =
        "Luxcinder/Assets/Sounds/Building/AncientDeepLightPortal/PortalAmbient";

    private static readonly SoundStyle RepairSound = new(RepairSoundPath);
    private static readonly SoundStyle ActivationSound = new(ActivationSoundPath);
    private static readonly SoundStyle MaskStartSound = new(MaskStartSoundPath);
    private static readonly System.Collections.Generic.Dictionary<Point, SlotId> MaskSlots = new();
    private static readonly System.Collections.Generic.Dictionary<Point, SlotId> ActivationSlots = new();
    private static readonly System.Collections.Generic.Dictionary<Point, SlotId> RepairSlots = new();
    private static SlotId? _ambientSlot;
    internal static readonly SoundStyle AmbientSound = new(AmbientSoundPath)
    {
        Volume = 0.62f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    public static void PlayRepair(Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 soundPosition = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        SlotId slot = SoundEngine.PlaySound(RepairSound, soundPosition);
        if (slot != SlotId.Invalid)
            RepairSlots[topLeft] = slot;
    }

    public static void PlayActivation(Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 soundPosition = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        SlotId slot = SoundEngine.PlaySound(ActivationSound, soundPosition);
        if (slot != SlotId.Invalid)
            ActivationSlots[topLeft] = slot;
    }

    public static void PlayMaskStart(Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 soundPosition = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        SlotId slot = SoundEngine.PlaySound(MaskStartSound, soundPosition);
        if (slot != SlotId.Invalid)
            MaskSlots[topLeft] = slot;
    }

    public static void UpdateMaskPause()
    {
        UpdateSlots(MaskSlots);
        UpdateSlots(ActivationSlots);
        UpdateSlots(RepairSlots);
        UpdateAmbientPause();
    }

    public static void SetAmbientSlot(SlotId slot)
    {
        _ambientSlot = slot;
    }

    public static void ClearAmbientSlot()
    {
        _ambientSlot = null;
    }

    private static void UpdateAmbientPause()
    {
        if (!_ambientSlot.HasValue)
            return;
        if (!SoundEngine.TryGetActiveSound(_ambientSlot.Value, out var active))
        {
            _ambientSlot = null;
            return;
        }
        bool shouldPause = Main.gamePaused || !Main.hasFocus || Main.gameMenu;
        if (shouldPause)
        {
            if (active.IsPlaying)
                active.Pause();
            return;
        }
        else
        {
            if (!active.IsPlaying)
            {
                try { active.Resume(); } catch { }
            }
        }
        if (Main.LocalPlayer.active)
        {
            if (!LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int tx, out int ty))
                return;
            Point topLeft = new(tx, ty);
            Vector2 pos = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
            if (Vector2.Distance(Main.LocalPlayer.Center, pos) > 3000f)
            {
                active.Stop();
                _ambientSlot = null;
            }
        }
    }

    private static void UpdateSlots(System.Collections.Generic.Dictionary<Point, SlotId> dict)
    {
        if (dict.Count == 0)
            return;
        bool shouldPause = Main.gamePaused || !Main.hasFocus || Main.gameMenu;
        bool shouldStopFar = false;
        if (Main.LocalPlayer.active)
        {
            shouldStopFar = false;
        }
        var keys = new System.Collections.Generic.List<Point>(dict.Keys);
        foreach (Point k in keys)
        {
            if (!dict.TryGetValue(k, out SlotId slot))
                continue;
            if (!SoundEngine.TryGetActiveSound(slot, out var active))
            {
                dict.Remove(k);
                continue;
            }
            if (shouldPause)
            {
                if (active.IsPlaying)
                    active.Pause();
                continue;
            }
            else
            {
                if (!active.IsPlaying)
                {
                    try { active.Resume(); } catch { }
                }
            }
            if (Main.LocalPlayer.active)
            {
                Vector2 pos = AncientDeepLightPortalShared.GetApertureWorldCenter(k);
                if (Vector2.Distance(Main.LocalPlayer.Center, pos) > 3000f)
                {
                    active.Stop();
                    dict.Remove(k);
                    continue;
                }
            }
            if (!active.IsPlaying && !shouldPause)
            {
                if (!SoundEngine.TryGetActiveSound(slot, out _))
                    dict.Remove(k);
            }
        }
    }

    private static void Play(SoundStyle sound, Point topLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        Vector2 soundPosition = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        SoundEngine.PlaySound(sound, soundPosition);
    }
}
