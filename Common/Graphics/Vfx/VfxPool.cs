using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>Bounded local playback state, independent of Terraria and graphics resources.</summary>
internal sealed class VfxPool
{
    private readonly VfxInstance[] _items = new VfxInstance[128];
    private long _nextId;
    internal int Count { get; private set; }
    internal int Rejected { get; private set; }
    internal ReadOnlySpan<VfxInstance> Items => _items.AsSpan(0, Count);

    internal long Emit(VfxPreset preset, Vector2 position, VfxOptions options, int budget, bool sustained = false)
    {
        budget = Math.Clamp(budget, 1, _items.Length);
        if (!VfxMath.Valid(preset, position, options) || options.Intensity <= 0f)
        { Rejected++; return 0; }
        Trim(budget);
        if (Count >= budget)
        {
            int victim = LowestPriority();
            // Equal-priority bursts may replace an old burst; live handles remain stable.
            if (_items[victim].Options.Priority > options.Priority ||
                _items[victim].Sustained && _items[victim].Options.Priority == options.Priority)
            { Rejected++; return 0; }
            Remove(victim);
        }
        long id = ++_nextId;
        _items[Count++] = new VfxInstance { Id = id, Preset = preset, Position = position,
            Options = options, Sustained = sustained };
        return id;
    }

    internal bool Active(long id) => Find(id) >= 0;
    internal bool TryGet(long id,out VfxState state)
    {
        int index=Find(id); state=default;
        if (index<0) return false;
        ref readonly VfxInstance item=ref _items[index];
        state=new(item.Position,item.Preset,item.Options,item.Progress,item.Sustained,item.StopDuration>0);
        return true;
    }
    internal bool Patch(long id,VfxUpdate update)
    {
        int index=Find(id);
        if (index<0) return false;
        VfxInstance next=_items[index];
        next.Position=update.Position??next.Position;
        next.Preset=next.Preset with { Radius=update.Radius??next.Preset.Radius,Primary=update.Primary??next.Preset.Primary,
            Secondary=update.Secondary??next.Preset.Secondary,NoiseScale=update.NoiseScale??next.Preset.NoiseScale,
            FlowSpeed=update.FlowSpeed??next.Preset.FlowSpeed,Glow=update.Glow??next.Preset.Glow,Distortion=update.Distortion??next.Preset.Distortion };
        next.Options=next.Options with { Scale=update.Scale??next.Options.Scale,Intensity=update.Intensity??next.Options.Intensity,
            Rotation=update.Rotation??next.Options.Rotation,ScreenDistortion=update.ScreenDistortion??next.Options.ScreenDistortion,
            Layer=update.Layer??next.Options.Layer,Mask=update.Mask??next.Options.Mask,Beam=update.Beam??next.Options.Beam,
            SpriteSource=update.SpriteSource??next.Options.SpriteSource,SpriteSize=update.SpriteSize??next.Options.SpriteSize,
            Animation=update.Animation??next.Options.Animation,Surface=update.Surface??next.Options.Surface };
        if (!VfxMath.Valid(next.Preset,next.Position,next.Options)) return false;
        if (next.Options.Animation.LoopTicks!=_items[index].Options.Animation.LoopTicks) next.AnimationAge=0;
        _items[index]=next; return true;
    }
    internal bool Move(long id, Vector2 position)
    {
        int index = Find(id);
        if (index < 0 || !VfxMath.Finite(position)) return false;
        _items[index].Position = position;
        return true;
    }
    internal bool SetExternalAge(long id, int age)
    {
        int index = Find(id);
        if (index < 0) return false;
        ref VfxInstance item = ref _items[index];
        item.ExternalAge = true;
        item.Age = Math.Clamp(age, 0, item.Preset.DurationTicks);
        return true;
    }

    internal bool Stop(long id, int fadeTicks)
    {
        int index = Find(id);
        if (index < 0) return false;
        if (fadeTicks <= 0) Remove(index);
        else if (_items[index].StopDuration == 0)
        {
            _items[index].StopOpacity = _items[index].Opacity;
            _items[index].StopAnimationTime = _items[index].CurveTime;
            _items[index].StopDuration = Math.Clamp(fadeTicks, 1, 120);
            if (!_items[index].Sustained) _items[index].StopDuration = Math.Min(_items[index].StopDuration,
                _items[index].Preset.DurationTicks - _items[index].Age);
            _items[index].StopRemaining = _items[index].StopDuration;
        }
        return true;
    }
    internal void Update(int budget)
    {
        Trim(Math.Clamp(budget, 1, _items.Length));
        for (int i = Count - 1; i >= 0; i--)
        {
            ref VfxInstance item = ref _items[i];
            // Sustained effects settle at their final pose; shader time continues independently.
            if (!item.ExternalAge)
                item.Age = Math.Min(item.Age + 1, item.Preset.DurationTicks);
            if (item.Options.Animation.LoopTicks>0) item.AnimationAge=(item.AnimationAge+1)%item.Options.Animation.LoopTicks;
            if (item.StopDuration > 0 && --item.StopRemaining <= 0
                || !item.Sustained && item.Age >= item.Preset.DurationTicks) Remove(i);
        }
    }
    internal void Clear() { Array.Clear(_items); Count = 0; Rejected = 0; }
    private int Find(long id)
    {
        if (id == 0) return -1;
        for (int i = 0; i < Count; i++) if (_items[i].Id == id) return i;
        return -1;
    }
    private int LowestPriority()
    {
        int victim = 0;
        for (int i = 1; i < Count; i++)
            if (_items[i].Options.Priority < _items[victim].Options.Priority ||
                _items[i].Options.Priority == _items[victim].Options.Priority &&
                (_items[victim].Sustained && !_items[i].Sustained ||
                    _items[i].Sustained == _items[victim].Sustained && _items[i].Id < _items[victim].Id)) victim = i;
        return victim;
    }
    private void Trim(int budget) { while (Count > budget) Remove(LowestPriority()); }
    private void Remove(int index)
    {
        _items[index] = _items[--Count];
        _items[Count] = default;
    }
}
