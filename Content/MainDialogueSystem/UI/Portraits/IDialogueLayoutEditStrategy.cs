using Microsoft.Xna.Framework;

namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

public interface IDialogueLayoutEditStrategy
{
    bool IsEnabled { get; }

    void BeginDrag(DialogueLayoutEditTarget target);

    void Drag(
        DialogueLayoutEditTarget target,
        Vector2 pointerDelta,
        Vector2 uiRootSize,
        Vector2 screenSize);

    void Scale(DialogueLayoutEditTarget target, float factor);
}
