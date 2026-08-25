using System;
using System.Collections.Generic;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Composition;

public readonly struct UIElementFadeBinding
{
    public UIElementFadeBinding(Func<Color> readColor, Action<Color> writeColor)
    {
        ReadColor = readColor;
        WriteColor = writeColor;
    }

    internal Func<Color> ReadColor { get; }
    internal Action<Color> WriteColor { get; }
}

public sealed class UIElementTreeFadeEffect
{
    private readonly List<Target> _targets = new();

    public int TargetCount => _targets.Count;

    public void Capture(
        LuxUIContainer root,
        Func<LuxUIContainer, UIElementFadeBinding?> customBinding = null)
    {
        _targets.Clear();
        CaptureRecursive(root, customBinding);
    }

    public void Apply(float opacity)
    {
        float alpha = MathHelper.Clamp(opacity, 0f, 1f);
        foreach (Target target in _targets)
            target.WriteColor(target.BaseColor * alpha);
    }

    public void Clear() => _targets.Clear();

    private void CaptureRecursive(
        LuxUIContainer element,
        Func<LuxUIContainer, UIElementFadeBinding?> customBinding)
    {
        if (element == null)
            return;

        UIElementFadeBinding? binding = customBinding?.Invoke(element) ?? GetDefaultBinding(element);
        if (binding.HasValue)
        {
            UIElementFadeBinding value = binding.Value;
            _targets.Add(new Target(value.ReadColor(), value.WriteColor));
        }

        foreach (LuxUIContainer child in element.Children)
            CaptureRecursive(child, customBinding);
    }

    private static UIElementFadeBinding? GetDefaultBinding(LuxUIContainer element)
    {
        return element switch
        {
            LuxUIText text => new UIElementFadeBinding(() => text.TextColor, color => text.TextColor = color),
            LuxUIImage image => new UIElementFadeBinding(() => image.Color, color => image.Color = color),
            LuxUIFramedImage image => new UIElementFadeBinding(() => image.Color, color => image.Color = color),
            LuxUIPanel panel => new UIElementFadeBinding(() => panel.Color, color => panel.Color = color),
            _ => null
        };
    }

    private readonly struct Target
    {
        public Target(Color baseColor, Action<Color> writeColor)
        {
            BaseColor = baseColor;
            WriteColor = writeColor;
        }

        public Color BaseColor { get; }
        public Action<Color> WriteColor { get; }
    }
}
