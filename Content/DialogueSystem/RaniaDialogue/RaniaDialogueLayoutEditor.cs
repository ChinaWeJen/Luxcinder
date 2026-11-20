using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.DialogueSystem.RaniaDialogue;

internal sealed class RaniaDialogueLayoutEditor : IDialogueLayoutEditStrategy
{
    internal static RaniaDialogueLayoutEditor Instance { get; } = new();

    private float _dragStartOffsetX;
    private float _dragStartOffsetY;

    public bool IsEnabled => LuxcinderClientConfig.Instance?.RaniaEnableDrag == true;

    public void BeginDrag(DialogueLayoutEditTarget target)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null)
            return;

        _dragStartOffsetX = config.RaniaCompositionOffsetX;
        _dragStartOffsetY = config.RaniaCompositionOffsetY;
    }

    public void Drag(
        DialogueLayoutEditTarget target,
        Vector2 pointerDelta,
        Vector2 uiRootSize,
        Vector2 screenSize)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null)
            return;

        // Move the complete composition so the screenshot's internal alignment remains intact.
        config.RaniaCompositionOffsetX = _dragStartOffsetX + pointerDelta.X;
        config.RaniaCompositionOffsetY = _dragStartOffsetY + pointerDelta.Y;
    }

    public void Scale(DialogueLayoutEditTarget target, float factor)
    {
        LuxcinderClientConfig config = LuxcinderClientConfig.Instance;
        if (config == null)
            return;

        config.RaniaCompositionScale = MathHelper.Clamp(config.RaniaCompositionScale * factor, 0.5f, 1.5f);
    }
}
#nullable enable

