using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal struct GloomMessengerMenuGesture
{
    private const float RevealDelay = .14f;
    private const float DragThreshold = 10f;
    private Vector2 _origin;
    private float _heldTime;

    internal bool HasDragged { get; private set; }
    internal bool ShouldReveal => HasDragged || _heldTime >= RevealDelay;

    internal GloomMessengerMenuGesture(Vector2 origin) => _origin = origin;

    internal void Update(float elapsed, Vector2 mouse, bool overIcon)
    {
        _heldTime += elapsed;
        HasDragged |= !overIcon || Vector2.DistanceSquared(_origin, mouse) >= DragThreshold * DragThreshold;
    }
}
