namespace Luxcinder.Content.Items.Debug;

internal sealed class RuinsPickerInputGate
{
    private bool _wasDown;
    internal bool Pressed(bool down)
    {
        bool pressed = down && !_wasDown;
        _wasDown = down;
        return pressed;
    }
}
