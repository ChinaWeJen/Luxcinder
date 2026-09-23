using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

public sealed class DialogueZoomSystem : ModSystem
{
    private const float TargetZoomFraction = 0.5f;
    private const float BlendApproachSpeed = 0.08f;

    private static float _blend;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void OnWorldUnload()
    {
        _blend = 0f;
    }

    public override void Unload()
    {
        _blend = 0f;
    }

    private bool IsZoomActive => DialogueAPI.IsActive;

    public override void PreUpdateEntities()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        bool active = IsZoomActive;
        float target = active ? 1f : 0f;
        _blend = MathHelper.Lerp(_blend, target, BlendApproachSpeed);
        if (_blend < 0.001f) _blend = 0f;
        if (_blend > 0.999f) _blend = 1f;
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || Main.gameMenu)
            return;
        if (_blend <= 0f)
            return;

        float eased = SmootherStep(_blend);
        transform.Zoom *= 1f + TargetZoomFraction * eased;
    }

    private static float SmootherStep(float v)
    {
        v = MathHelper.Clamp(v, 0f, 1f);
        return v * v * v * (v * (v * 6f - 15f) + 10f);
    }
}