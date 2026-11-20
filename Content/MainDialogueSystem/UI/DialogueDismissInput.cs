namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>Dismisses on a fresh outside press, preserving the opening gesture and drags from inside.</summary>
public sealed class DialogueDismissInput
{
    private bool _wasLeftDown = true;

    public void Reset() => _wasLeftDown = true;

    public bool Update(bool leftDown, bool focused, bool overDialogue)
    {
        if (!focused)
        {
            _wasLeftDown = true;
            return false;
        }

        bool pressed = leftDown && !_wasLeftDown;
        _wasLeftDown = leftDown;
        return pressed && !overDialogue;
    }
}
