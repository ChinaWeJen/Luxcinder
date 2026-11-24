using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>Client-local world effects. Call from the game thread; no draw hook or network packet is required.</summary>
public static class LuxVfx
{
    public const int ApiVersion = 1;
    public static VfxHandle Play(VfxRecipe recipe,Vector2 position,bool sustained=false)
    {
        if (!Available || !VfxRecipeCodec.Valid(recipe)) return default;
        VfxOptions options=recipe.Options;
        if (recipe.Preset.Kind is VfxKind.Dissolve or VfxKind.Reassemble)
        {
            try
            {
                Texture2D sprite=ModContent.Request<Texture2D>(recipe.SpriteAsset,AssetRequestMode.ImmediateLoad).Value;
                options=options with { Sprite=sprite,SpriteSource=options.SpriteSource==Rectangle.Empty?sprite.Bounds:options.SpriteSource };
            }
            catch (System.Exception ex) when (ex is not System.OutOfMemoryException)
            { return default; }
        }
        return sustained?Start(recipe.Preset,position,options):Emit(recipe.Preset,position,options);
    }
    public static VfxHandle Emit(VfxPreset preset, Vector2 worldPosition, float scale = 1f, float intensity = 1f)
        => Emit(preset, worldPosition, new VfxOptions { Scale = scale, Intensity = intensity });

    public static VfxHandle Emit(VfxPreset preset, Vector2 worldPosition, VfxOptions options)
        => Create(preset, worldPosition, options, false);

    /// <summary>Holds a charge, rift, barrier, sigil or explicitly configured beam until Stop is called.</summary>
    public static VfxHandle Start(VfxPreset preset, Vector2 worldPosition, VfxOptions? options = null)
        => preset.Kind is not (VfxKind.Charge or VfxKind.Rift or VfxKind.CurveBeam or VfxKind.ForkBeam or VfxKind.Barrier or VfxKind.Sigil) ? default
            : Create(preset, worldPosition, options ?? new VfxOptions(), true);

    public static VfxHandle EmitBeam(VfxPreset preset, Vector2 from, Vector2 control, Vector2 to,
        float width = 12f, float spread = 90f, VfxOptions? options = null)
    {
        if (!Available || preset.Kind is not (VfxKind.CurveBeam or VfxKind.ForkBeam)) return default;
        Vector2 center = Vector2.Min(from, Vector2.Min(control, to)) * 0.5f + Vector2.Max(from, Vector2.Max(control, to)) * 0.5f;
        var path = new VfxBeamPath(from - center, control - center, to - center, width, preset.Kind == VfxKind.ForkBeam ? spread : 0);
        float radius = System.Math.Max(path.Start.Length(), System.Math.Max(path.Control.Length(), path.End.Length())) + width + path.Spread;
        return Create(preset with { Radius = radius }, center, (options ?? new VfxOptions()) with { Beam = path }, false);
    }

    public static VfxHandle Dissolve(Texture2D texture, Vector2 position, Vector2 size, bool reassemble = false,
        int durationTicks = 75, Rectangle? source = null, VfxOptions? options = null)
    {
        if (!Available || texture == null || texture.IsDisposed) return default;
        VfxPreset preset = VfxPresets.PhaseDissolve with { Kind = reassemble ? VfxKind.Reassemble : VfxKind.Dissolve,
            Radius = size.Length() * 0.5f + 8, DurationTicks = durationTicks };
        return EmitSprite(preset,texture,position,size,source,options??new VfxOptions());
    }
    internal static VfxHandle EmitSprite(VfxPreset preset,Texture2D texture,Vector2 position,Vector2 size,Rectangle? source,VfxOptions options)
        => !Available || texture==null || texture.IsDisposed ? default : Create(preset,position,options with {
            Sprite=texture,SpriteSource=source??texture.Bounds,SpriteSize=size },false);

    public static int ActiveCount => VfxSystem.Instance?.Pool.Count ?? 0;
    public static int RejectedCount => VfxSystem.Instance?.Pool.Rejected ?? 0;

    /// <summary>Draw in the same primitive-compatible hook as an existing projectile trail. This does not begin or end a batch.</summary>
    public static void DrawTrail(Projectile projectile, Asset<Texture2D> texture, FlowTrailMaterial material)
        => FlowTrailRenderer.Draw(projectile, texture, material.Color, material.Width,
            material.Opacity, material.Offset, material.TextureLength);

    private static bool Available => !Main.dedServ && !Main.gameMenu && Terraria.Program.IsMainThread
        && VfxSystem.Instance != null;
    private static VfxHandle Create(VfxPreset preset, Vector2 position, VfxOptions options, bool sustained)
        => !Available || VfxSystem.Settings.Intensity <= 0f ? default
            : new VfxHandle(VfxSystem.Instance.Pool.Emit(preset, position, options, VfxSystem.Settings.Budget, sustained));
    internal static bool IsActive(VfxHandle handle) => Available && VfxSystem.Instance.Pool.Active(handle.Id);
    internal static bool Move(VfxHandle handle, Vector2 position) => Available && VfxSystem.Instance.Pool.Move(handle.Id, position);
    internal static bool SetExternalAge(VfxHandle handle, int age) => Available && VfxSystem.Instance.Pool.SetExternalAge(handle.Id, age);
    internal static bool Stop(VfxHandle handle, int fadeTicks) => Available && VfxSystem.Instance.Pool.Stop(handle.Id, fadeTicks);
    internal static bool Update(VfxHandle handle,VfxUpdate update) => Available && VfxSystem.Instance.Pool.Patch(handle.Id,update);
    internal static bool TryGet(VfxHandle handle,out VfxState state)
    { state=default; return Available && VfxSystem.Instance.Pool.TryGet(handle.Id,out state); }
    internal static bool UpdateBeam(VfxHandle handle,Vector2 from,Vector2 control,Vector2 to,float width,float spread)
    {
        if (!TryGet(handle,out var state) || state.Preset.Kind is not (VfxKind.CurveBeam or VfxKind.ForkBeam)) return false;
        Vector2 center=Vector2.Min(from,Vector2.Min(control,to))*0.5f+Vector2.Max(from,Vector2.Max(control,to))*0.5f;
        var path=new VfxBeamPath(from-center,control-center,to-center,width,state.Preset.Kind==VfxKind.ForkBeam?spread:0);
        float radius=Math.Max(path.Start.Length(),Math.Max(path.Control.Length(),path.End.Length()))+width+path.Spread;
        return Update(handle,new VfxUpdate { Position=center,Radius=radius,Beam=path });
    }
}

public readonly record struct VfxHandle
{
    internal long Id { get; }
    internal VfxHandle(long id) => Id = id;
    public bool IsActive => LuxVfx.IsActive(this);
    public bool MoveTo(Vector2 worldPosition) => LuxVfx.Move(this, worldPosition);
    public bool Stop(int fadeTicks = 8) => LuxVfx.Stop(this, fadeTicks);
    public bool Update(VfxUpdate update) => LuxVfx.Update(this,update);
    public bool TryGet(out VfxState state) => LuxVfx.TryGet(this,out state);
    public bool UpdateBeam(Vector2 from,Vector2 control,Vector2 to,float width=12,float spread=90)
        => LuxVfx.UpdateBeam(this,from,control,to,width,spread);
}
