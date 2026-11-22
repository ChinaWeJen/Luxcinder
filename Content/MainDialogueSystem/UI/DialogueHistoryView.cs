using System;
using System.Collections.Generic;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.UI;

internal sealed class DialogueHistoryView
{
    private const int PanelCornerSize = 32;
    private const float SlideRate = 8f;
    private readonly LuxUIContainer _container;
    private readonly List<Entry> _entries = new();

    private sealed class Entry
    {
        public LuxUIPanel Panel;
        public LuxUIText Text;
        public float TargetTop;
        public float CurrentTop;
        public bool IsInitialized;
    }

    internal DialogueHistoryView(LuxUIContainer container)
    {
        _container = container;
    }

    internal void Add(string text, int maxCount, DialogueLayoutStyle layoutStyle, Rectangle panelBounds, float panelWidth)
    {
        if (string.IsNullOrWhiteSpace(text) || !layoutStyle.UseFixedScreenComposition)
            return;

        while (_entries.Count >= Math.Max(1, maxCount))
            RemoveOldest();

        LuxUIPanel panel = new(
            ModContent.Request<Texture2D>(DialogueAssetPaths.DialoguePanel, AssetRequestMode.AsyncLoad),
            PanelCornerSize, PanelCornerSize, PanelCornerSize, PanelCornerSize)
        {
            UseCenterStretch = true,
            CenterStretchPixels = 2,
            AssetScale = layoutStyle.PanelAssetScale,
            HorizontalEndCapPixels = layoutStyle.PanelHorizontalEndCapPixels,
            IgnoresMouseInteraction = true,
            OverflowHidden = true,
        };
        panel.SetPadding(layoutStyle.PanelPadding);

        LuxUIText textView = new(text)
        {
            CustomFont = DialogueFontSystem.Font,
            SamplerStateOverride = DialogueFontSystem.TextSampler,
            TextLayout = TextLayout.AutoWrap,
            IgnoresMouseInteraction = true,
            TextScale = DialogueFontSystem.UiScale * layoutStyle.DialogueTextScale,
            TextColor = Color.White * 0.92f,
        };

        float screenWidth = Main.screenWidth / Main.UIScale;
        float width = MathF.Round(Math.Clamp(screenWidth * 0.3f, 80f, Math.Max(80f, screenWidth - 20f)));
        panel.Width.Set(panelWidth > 0f ? panelWidth : width, 0f);
        panel.Height.SetAuto(true);
        textView.Width.Set(-panel.PaddingLeft - panel.PaddingRight, 1f);
        panel.AddChild(textView);

        panel.Left.Set(panelBounds.X, 0f);
        panel.Top.Set(panelBounds.Y, 0f);
        panel.Visible = false;
        _container.AddChild(panel);
        _entries.Add(new Entry
        {
            Panel = panel,
            Text = textView,
            CurrentTop = panelBounds.Y,
            IsInitialized = true,
        });
    }

    internal void Update(Rectangle panelBounds, float spacing, float dt)
    {
        if (_entries.Count == 0 || (panelBounds.X <= 1 && panelBounds.Y <= 1))
            return;

        spacing = Math.Max(2f, spacing);
        float currentY = panelBounds.Y - spacing;
        int removeCount = 0;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            float height = entry.Panel.ResolvedOuterHeight;
            if (height <= 0f)
                height = entry.Panel.GetDimensions().Height;
            if (height <= 0f)
                height = 46f;

            float top = currentY - height;
            if (top < 8f)
            {
                removeCount = i + 1;
                break;
            }

            if (!entry.IsInitialized)
            {
                entry.CurrentTop = top;
                entry.IsInitialized = true;
            }

            entry.TargetTop = top;
            currentY = top - spacing;
        }

        for (int i = 0; i < removeCount; i++)
            RemoveOldest();

        float interpolation = 1f - MathF.Exp(-SlideRate * Math.Max(dt, 0f));
        foreach (Entry entry in _entries)
        {
            entry.CurrentTop += (entry.TargetTop - entry.CurrentTop) * interpolation;
            if (entry.CurrentTop < -2f)
                entry.CurrentTop = entry.TargetTop;
            entry.Panel.Left.Set(panelBounds.X, 0f);
            entry.Panel.Top.Set(entry.CurrentTop, 0f);
            entry.Panel.Visible = true;
        }
    }

    internal void SetAlpha(float alpha)
    {
        foreach (Entry entry in _entries)
        {
            entry.Panel.Alpha = alpha;
            entry.Text.TextColor = Color.White * (alpha * 0.92f);
        }
    }

    internal void SetFont(DynamicSpriteFont font)
    {
        foreach (Entry entry in _entries)
            entry.Text.CustomFont = font;
    }

    internal void Clear()
    {
        for (int i = _container.Children.Count - 1; i >= 0; i--)
            _container.RemoveChild(_container.Children[i]);
        _entries.Clear();
    }

    private void RemoveOldest()
    {
        if (_entries.Count == 0)
            return;
        Entry entry = _entries[0];
        _entries.RemoveAt(0);
        _container.RemoveChild(entry.Panel);
    }
}
