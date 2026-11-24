using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Terraria.GameInput;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState
{
    private sealed class DialogueTransformContainer : LuxUIContainer
    {
        public Vector2 Pivot { get; set; }
        public float Rotation { get; set; }
        public Vector2 Translation { get; set; }
        public float? ClipLeft { get; set; }
        private static readonly RasterizerState RetractRasterizer = new()
        {
            CullMode = CullMode.None,
            ScissorTestEnable = true,
        };

        public override bool ContainsPoint(Vector2 point)
        {
            foreach (LuxUIContainer child in Children)
                if (child.Visible && !child.IgnoresMouseInteraction && child.ContainsPoint(point))
                    return true;
            return false;
        }

        public override void Draw(SpriteBatchX spriteBatch)
        {
            if (!Visible)
                return;

            if (MathF.Abs(Rotation) < 0.0001f && Translation == Vector2.Zero && ClipLeft == null)
            {
                base.Draw(spriteBatch);
                return;
            }

            SpriteBatchXState state = spriteBatch.CurrentState;
            Matrix transform = Matrix.CreateTranslation(-Pivot.X, -Pivot.Y, 0f) *
                Matrix.CreateRotationZ(Rotation) *
                Matrix.CreateTranslation(Pivot.X + Translation.X, Pivot.Y + Translation.Y, 0f) *
                state.TransformMatrix;

            Rectangle clip = state.ScissorRectangle;
            if (ClipLeft is float clipLeft)
            {
                // Keep the drawer opening fixed in the parent coordinate space while its contents slide.
                int left = (int)MathF.Floor(Vector2.Transform(new Vector2(clipLeft, 0f), state.TransformMatrix).X);
                left = Math.Clamp(left, clip.Left, clip.Right);
                clip = new Rectangle(left, clip.Top, clip.Right - left, clip.Height);
            }

            spriteBatch.Push(
                state.SpriteSortMode,
                state.BlendState,
                state.SamplerState,
                state.DepthStencilState,
                ClipLeft.HasValue ? RetractRasterizer : state.RasterizerState,
                state.Effect,
                transform,
                clip);
            try
            {
                base.Draw(spriteBatch);
            }
            finally
            {
                spriteBatch.Pop();
            }
        }
    }

    private bool _dragCandidate;
    private readonly DialogueDismissInput _dismissInput = new();
    private readonly DialogueElasticDrag _elasticDrag = new();
    private bool _isDragging;
    private DialogueLayoutEditTarget _dragTarget;
    private Vector2 _dragMouseStart;

    private void UpdateDragAndZoom(float dt)
    {
        string scriptSourcePath = GetCurrentScriptSourcePath();
        IDialogueLayoutEditStrategy editor = PortraitResolver.GetLayoutEditStrategy(_targetNPC, scriptSourcePath);
        if (editor == null || !editor.IsEnabled)
        {
            _dragCandidate = false;
            _isDragging = false;
            _elasticDrag.Release();
            _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
            return;
        }

        if (_fadeOutRequested || _targetNPC == null || (_useEntryAnimation && !_entryFrame.IsComplete))
        {
            _dragCandidate = false;
            _isDragging = false;
            _elasticDrag.Release();
            _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
            return;
        }

        LuxUI ui = LuxUI.ActiveInstance;
        Vector2 mouse = ui.MousePosition;
        bool leftPressed = PlayerInput.Triggers.JustPressed.MouseLeft;
        bool leftDown = Main.mouseLeft && Main.hasFocus;

        bool elastic = GetLayoutStyle().ReferenceComposition != null;
        Rectangle avatarRect = _avatarClip.GetDimensions().ToRectangle();

        bool overOption = false;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            if (!_optionUIRefs[i].Container.Visible)
                continue;
            if (_optionUIRefs[i].Container.ContainsPoint(mouse))
            {
                overOption = true;
                break;
            }
        }

        bool overAvatar = avatarRect.Contains(mouse.ToPoint());
        bool overPanel = _panel.ContainsPoint(mouse) && !overOption;

        if (!_dragCandidate && !_isDragging && leftPressed)
        {
            if (overAvatar)
            {
                _dragCandidate = true;
                _dragTarget = DialogueLayoutEditTarget.Avatar;
                _dragMouseStart = mouse;
                if (elastic)
                    _elasticDrag.Begin(Math.Clamp(ui.GetDimensions().Width * 0.055f, 40f, 140f));
                else
                    editor.BeginDrag(_dragTarget);
            }
            else if (overPanel)
            {
                _dragCandidate = true;
                _dragTarget = DialogueLayoutEditTarget.Panel;
                _dragMouseStart = mouse;
                if (elastic)
                    _elasticDrag.Begin(Math.Clamp(ui.GetDimensions().Width * 0.055f, 40f, 140f));
                else
                    editor.BeginDrag(_dragTarget);
            }
        }

        if (_dragCandidate || _isDragging)
        {
            if (!leftDown)
            {
                _dragCandidate = false;
                _isDragging = false;
                _elasticDrag.Release();
            }
            else
            {
                Vector2 delta = mouse - _dragMouseStart;
                if (!_isDragging && (Math.Abs(delta.X) > 4f || Math.Abs(delta.Y) > 4f))
                    _isDragging = true;

                if (_isDragging)
                {
                    if (elastic)
                        _elasticDrag.Pull(delta.X, delta.Y);
                    else
                    {
                        Vector2 rootSize = new(ui.GetDimensions().Width, ui.GetDimensions().Height);
                        Vector2 screenSize = new(Main.screenWidth / Main.UIScale, Main.screenHeight / Main.UIScale);
                        editor.Drag(_dragTarget, delta, rootSize, screenSize);
                    }
                }
            }
        }

        _elasticDrag.Update(_animationTiming.ScaleDelta(dt));
        int scroll = PlayerInput.ScrollWheelDeltaForUI;
        bool controlHeld = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftControl) ||
            Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightControl);
        if (Main.hasFocus && controlHeld && scroll != 0 && !_isDragging && !_dragCandidate)
        {
            if (overAvatar)
            {
                float f = scroll > 0 ? 1.05f : 1f / 1.05f;
                editor.Scale(DialogueLayoutEditTarget.Avatar, f);
            }
            else if (overPanel)
            {
                float f = scroll > 0 ? 1.05f : 1f / 1.05f;
                editor.Scale(DialogueLayoutEditTarget.Panel, f);
            }
        }
    }

    private bool IsPointerOverDialogue(Vector2 mouse)
    {
        if (_panel.Visible && _panel.ContainsPoint(mouse) ||
            _avatarClip.Visible && _avatarClip.GetDimensions().ToRectangle().Contains(mouse.ToPoint()) ||
            _nextStepButton.Visible && _nextStepButton.ContainsPoint(mouse))
            return true;

        // The nameplate is decorative, but its rotated surface is still part of the dialogue UI.
        Vector2 namePoint = Vector2.Transform(mouse - _nameplateMotion.Pivot - _nameplateMotion.Translation,
            Matrix.CreateRotationZ(-_nameplateMotion.Rotation)) + _nameplateMotion.Pivot;
        if (_nameplateDecoration.Visible && _nameplateDecoration.ContainsPoint(namePoint))
            return true;
        foreach (OptionUIRefs option in _optionUIRefs)
            if (option.Container.Visible && option.Container.ContainsPoint(mouse))
                return true;
        foreach (LuxUIContainer history in _historyContainer.Children)
            if (history.Visible && history.ContainsPoint(mouse))
                return true;
        return false;
    }
}
