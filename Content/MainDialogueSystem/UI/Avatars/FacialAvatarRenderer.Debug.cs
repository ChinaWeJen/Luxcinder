#if !LUXCINDER_PRODUCTION
#nullable enable
using System;
using System.Globalization;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

internal sealed partial class FacialAvatarRenderer
{
    internal bool TryDebug(string action, string? argument, out string message)
    {
        switch (action.ToLowerInvariant())
        {
            case "status": break;
            case "once":
            case "double":
                _heldPose = null;
                if (!_blink.Play(action.Equals("double", StringComparison.OrdinalIgnoreCase)))
                { message = "The current expression has no blink profile."; return false; }
                break;
            case "step":
                _heldPose = null;
                if (!_blink.Step())
                { message = "The current expression has no blink profile."; return false; }
                break;
            case "pose":
                string? pose = string.Equals(argument, "Open", StringComparison.OrdinalIgnoreCase) ? "Open" : null;
                foreach (string key in Layout.EyePoses.Keys)
                    if (string.Equals(argument, key, StringComparison.OrdinalIgnoreCase)) pose = key;
                if (pose == null)
                { message = "Available poses: Open, " + string.Join(", ", Layout.EyePoses.Keys); return false; }
                _heldPose = pose; _blink.Paused = true;
                break;
            case "pause": _blink.Paused = true; break;
            case "resume":
            case "auto": _heldPose = null; _blink.Paused = false; break;
            case "speed":
                if (!float.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out float speed) ||
                    !float.IsFinite(speed) || speed < 0.1f || speed > 4f)
                { message = "Usage: /raniaface speed <0.1..4>. Only the blink clock changes."; return false; }
                _blink.SetSpeed(speed);
                break;
            case "seed":
                if (!uint.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint seed))
                { message = "Usage: /raniaface seed <unsigned integer>."; return false; }
                _heldPose = null; _blink.Reset(seed); _attention.Reset(seed ^ 0xA511E9B3u); _gaze.Reset();
                break;
            case "gaze":
                if (!Enum.TryParse(argument?.Replace("-", "").Replace("_", ""), true, out FacialAttentionDebugMode mode) || !Enum.IsDefined(mode))
                { message = "Usage: /raniaface gaze auto|focus|idle|up|upright|right|downright|down|downleft|left|upleft."; return false; }
                _attention.DebugMode = mode;
                break;
            case "masks":
                if (string.IsNullOrWhiteSpace(argument)) _showMasks = !_showMasks;
                else if (argument.Equals("on", StringComparison.OrdinalIgnoreCase)) _showMasks = true;
                else if (argument.Equals("off", StringComparison.OrdinalIgnoreCase)) _showMasks = false;
                else { message = "Usage: /raniaface masks [on|off]."; return false; }
                break;
            default:
                message = "Usage: /raniaface status|once|double|step|pose <name>|pause|resume|speed <n>|seed <n>|masks [on|off]|gaze <auto|focus|idle|eight-way direction>";
                return false;
        }
        _eyePose = ResolveEyePose();
        Upload();
        var state = _blink.Snapshot;
        var poseLayout = Layout.EyePoses.TryGetValue(_eyePose, out var value) ? value : null;
        var attention = _attention.Snapshot;
        message = FormattableString.Invariant(
            $"Face={_expression}; pose={_eyePose}; phase={state.Phase}; frame={state.FrameIndex + 1}; remaining={state.SecondsRemaining:0.000}s; paused={state.Paused}; speed={state.Speed:0.##}; rng={state.RandomState}; completed={state.CompletedBlinks}; masks={_showMasks}.") +
            " Eye mask=" + (poseLayout?.Mask.Texture ?? Layout.EyeWhite.Texture) +
            "; eyebrow offset Y=" + (poseLayout?.EyebrowOffsetY ?? 0).ToString(CultureInfo.InvariantCulture) + "px; " +
            FormattableString.Invariant($"gaze={attention.Mode}/{attention.Direction}; target=({attention.TargetX:0.##},{attention.TargetY:0.##}); move={attention.MoveDurationSeconds:0.000}s/{_gaze.MoveProgress:P0}; remaining={attention.SecondsRemaining:0.00}s; mouse interest={attention.MouseInterestSeconds:0.00}s; glance={attention.GlanceId}; gaze debug={attention.DebugMode}.");
        return true;
    }
}
#endif
