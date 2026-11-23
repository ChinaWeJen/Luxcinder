using System.Text.Json;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class FacialAvatarAttentionTests
{
    private static FacialAvatarAttentionSettings Settings(bool enabled = true, float blinkChance = 0) => new()
    {
        Enabled = enabled, IdleDelaySeconds = 0.2f,
        MinimumLookSeconds = 0.4f, MaximumLookSeconds = 0.4f,
        MinimumMoveSeconds = 0.12f, MaximumMoveSeconds = 0.12f,
        MinimumReturnSeconds = 0.16f, MaximumReturnSeconds = 0.16f,
        MinimumRestSeconds = 0.7f, MaximumRestSeconds = 0.7f,
        MinimumGazeAmount = 0.7f, MaximumGazeAmount = 1f,
        ShortFixationChance = 0, LongFixationChance = 0,
        BlinkWithGlanceChance = blinkChance, BlinkGlanceMinimumAmount = 0,
    };
    private static FacialAvatarLayout Portrait(int verticalLimit = 2) => new()
    {
        Eyes = new[] { new FacialAvatarEye { MaxOffsetY = verticalLimit }, new FacialAvatarEye { MaxOffsetY = verticalLimit } }
    };
    private static void Advance(FacialAvatarAttention attention, float seconds, bool speaking = false,
        bool inside = false, bool active = true, bool allowIdle = true, float x = 1, float y = 0)
    {
        while (seconds > 0.00001f)
        {
            float dt = Math.Min(seconds, 0.01f);
            attention.Update(dt, speaking, inside, active, allowIdle, x, y);
            seconds -= dt;
        }
    }

    [Fact]
    public void Speaking_OverridesTheSelectedGlanceAndContinuousPointerMovement()
    {
        var attention = new FacialAvatarAttention(Settings(), 17);
        Advance(attention, 0.25f);
        Assert.Equal(FacialAttentionMode.Moving, attention.Mode);
        Advance(attention, 1f, speaking: true, inside: true);
        Assert.Equal(FacialAttentionMode.Focused, attention.Mode);
        Assert.Equal((0f, 0f), (attention.TargetX, attention.TargetY));
        Advance(attention, 0.1f, inside: true);
        Assert.Equal(FacialAttentionMode.MouseTracking, attention.Mode);
        Assert.Equal((1f, 0f), (attention.TargetX, attention.TargetY));
    }

    [Fact]
    public void OneIdleCycle_HasExactlyOneLockedDirectionThenReturnsAndRests()
    {
        var attention = new FacialAvatarAttention(Settings(), 17);
        Advance(attention, 0.1f);
        Assert.Equal(FacialAttentionMode.IdleDelay, attention.Mode);
        Advance(attention, 0.15f);
        var direction = attention.Direction;
        var target = (attention.TargetX, attention.TargetY);
        Assert.NotEqual(FacialGazeDirection.Center, direction);
        Assert.Equal(FacialAttentionMode.Moving, attention.Mode);
        Advance(attention, 0.1f);
        Assert.Equal(FacialAttentionMode.Fixating, attention.Mode);
        Assert.Equal(direction, attention.Direction);
        Assert.Equal(target, (attention.TargetX, attention.TargetY));
        Advance(attention, 0.4f);
        Assert.Equal(FacialAttentionMode.Returning, attention.Mode);
        Assert.Equal((0f, 0f), (attention.TargetX, attention.TargetY));
        Advance(attention, 0.16f);
        Assert.Equal(FacialAttentionMode.Resting, attention.Mode);
        Assert.Equal(1, attention.Snapshot.CompletedCycles);
        Advance(attention, 0.5f);
        Assert.Equal(1, attention.Snapshot.GlanceId);
        Assert.Equal(FacialAttentionMode.Resting, attention.Mode);
    }

    [Fact]
    public void AllEightDirections_AppearWithoutForcedPairsOrExcessiveRecentRepeats()
    {
        var attention = new FacialAvatarAttention(Settings(), 29, Portrait());
        var seen = new HashSet<FacialGazeDirection>();
        int lastId = 0, repeats = 0, total = 0;
        var last = FacialGazeDirection.Center;
        for (int i = 0; i < 60000; i++)
        {
            attention.Update(0.02f, false, false);
            if (attention.Snapshot.GlanceId == lastId) continue;
            lastId = attention.Snapshot.GlanceId; total++;
            if (attention.Direction == last) repeats++;
            last = attention.Direction; seen.Add(last);
        }
        Assert.Equal(8, seen.Count);
        Assert.True(total > 500);
        Assert.True(repeats < total / 4);
    }

    [Fact]
    public void PointerNearPortrait_TakesPriorityOverAnIdleTransfer()
    {
        var attention = new FacialAvatarAttention(Settings(), 17);
        Advance(attention, 0.21f);
        var target = (attention.TargetX, attention.TargetY);
        Assert.Equal(FacialAttentionMode.Moving, attention.Mode);
        attention.Update(0.02f, false, true, pointerX: -target.TargetX, pointerY: -target.TargetY);
        Assert.Equal(FacialAttentionMode.MouseTracking, attention.Mode);
        Assert.Equal((-target.TargetX, -target.TargetY), (attention.TargetX, attention.TargetY));
    }

    [Fact]
    public void MouseTarget_UsesBothPointerAxesAndPreservesSmallOffsets()
    {
        var attention = new FacialAvatarAttention(Settings());
        attention.Update(0.01f, false, true, pointerX: 1f, pointerY: 0f);
        Assert.Equal(FacialGazeDirection.Right, attention.Direction);
        attention.Update(0.02f, false, true, pointerX: 0.8f, pointerY: -0.2f);
        Assert.Equal(FacialGazeDirection.Right, attention.Direction);
        Assert.Equal((0.8f, -0.2f), (attention.TargetX, attention.TargetY));
        attention.Update(0.02f, false, true, pointerX: -2f, pointerY: -2f);
        Assert.Equal(FacialGazeDirection.UpLeft, attention.Direction);
        Assert.Equal((-1f, -1f), (attention.TargetX, attention.TargetY));
        attention.Update(0.02f, false, true, pointerX: 0.25f);
        Assert.Equal((0.25f, 0f), (attention.TargetX, attention.TargetY));
    }

    [Fact]
    public void MouseSectorHysteresis_PreventsDirectionBoundaryFlicker()
    {
        float x = MathF.Cos(25f * MathF.PI / 180f), y = MathF.Sin(25f * MathF.PI / 180f);
        Assert.Equal(FacialGazeDirection.DownRight, FacialGazeDirections.Classify(x, y));
        Assert.Equal(FacialGazeDirection.Right,
            FacialGazeDirections.Classify(x, y, previous: FacialGazeDirection.Right, hysteresisDegrees: 8));
        Assert.Equal(FacialGazeDirection.DownRight,
            FacialGazeDirections.Classify(0.8f, 0.6f, previous: FacialGazeDirection.Right, hysteresisDegrees: 8));
        Assert.Equal(FacialGazeDirection.Center, FacialGazeDirections.Classify(0.01f, 0.01f));
    }

    [Fact]
    public void StationaryPointer_RemainsTrackedUntilItLeavesAndCanReturnImmediately()
    {
        var attention = new FacialAvatarAttention(Settings());
        Advance(attention, 10f, inside: true, x: -1f, y: 1f);
        Assert.Equal(FacialAttentionMode.MouseTracking, attention.Mode);
        Assert.Equal(FacialGazeDirection.DownLeft, attention.Direction);
        Advance(attention, 0.01f, x: -1f, y: 1f);
        Assert.Equal(FacialAttentionMode.IdleDelay, attention.Mode);
        Assert.Equal((0f, 0f), (attention.TargetX, attention.TargetY));
        Advance(attention, 0.01f, inside: true);
        Assert.Equal(FacialAttentionMode.MouseTracking, attention.Mode);
    }

    [Theory]
    [InlineData(true, true, 1f, FacialAttentionMode.Focused)]
    [InlineData(false, false, 1f, FacialAttentionMode.Neutral)]
    [InlineData(false, true, 0f, FacialAttentionMode.MouseTracking)]
    public void PointerNearCenterOrInterruptedTracking_TargetsNeutral(bool speaking, bool inside, float x,
        FacialAttentionMode expectedMode)
    {
        var attention = new FacialAvatarAttention(Settings());
        Advance(attention, 0.1f, inside: true, allowIdle: false);
        Assert.Equal(FacialAttentionMode.MouseTracking, attention.Mode);
        Advance(attention, 0.01f, speaking: speaking, inside: inside, allowIdle: false, x: x);
        Assert.Equal(expectedMode, attention.Mode);
        Assert.Equal((0f, 0f), (attention.TargetX, attention.TargetY));
    }

    [Fact]
    public void InactivePresentation_DoesNotConsumeRandomnessOrRunIdleCycles()
    {
        var attention = new FacialAvatarAttention(Settings());
        Advance(attention, 0.25f);
        uint random = attention.Snapshot.RandomState;
        Advance(attention, 20f, inside: true, active: false);
        Assert.Equal(FacialAttentionMode.Inactive, attention.Mode);
        Assert.Equal((0f, 0f), (attention.TargetX, attention.TargetY));
        Assert.Equal(random, attention.Snapshot.RandomState);
        attention.Update(0.01f, false, false);
        Assert.Equal(FacialAttentionMode.IdleDelay, attention.Mode);
        Assert.InRange(attention.Snapshot.SecondsRemaining, 0.18f, 0.2f);
    }

    [Fact]
    public void FixedSeedAndFrameRates_ReplayTheSameDirectionsAndPhaseDecisions()
    {
        var slow = new FacialAvatarAttention(Settings(), 42);
        var fast = new FacialAvatarAttention(Settings(), 42);
        for (int i = 0; i < 360; i++) slow.Update(1f / 30, false, false);
        for (int i = 0; i < 720; i++) fast.Update(1f / 60, false, false);
        Assert.Equal(slow.Mode, fast.Mode);
        Assert.Equal((slow.TargetX, slow.TargetY), (fast.TargetX, fast.TargetY));
        Assert.Equal(slow.Snapshot.RandomState, fast.Snapshot.RandomState);
        Assert.Equal(slow.Snapshot.CompletedCycles, fast.Snapshot.CompletedCycles);
        Assert.InRange(Math.Abs(slow.Snapshot.SecondsRemaining - fast.Snapshot.SecondsRemaining), 0f, 0.0002f);
        slow.Reset(42);
        var fresh = new FacialAvatarAttention(Settings(), 42);
        for (int i = 0; i < 600; i++)
        {
            bool speaking = i is >= 210 and < 260, pointer = i is >= 400 and < 470;
            slow.Update(1f / 60, speaking, pointer, pointerX: 1f);
            fresh.Update(1f / 60, speaking, pointer, pointerX: 1f);
            Assert.Equal(fresh.Snapshot, slow.Snapshot);
        }
    }

    [Fact]
    public void UnsupportedDirections_AreFilteredBeforeSelectingAnIdleTarget()
    {
        var attention = new FacialAvatarAttention(Settings(), 7, Portrait(verticalLimit: 0));
        int observed = 0, id = 0;
        for (int i = 0; i < 2000; i++)
        {
            attention.Update(0.02f, false, false);
            if (attention.Snapshot.GlanceId == id) continue;
            id = attention.Snapshot.GlanceId; observed++;
            Assert.True(attention.Direction is FacialGazeDirection.Left or FacialGazeDirection.Right);
        }
        Assert.True(observed > 10);
    }

    [Fact]
    public void FiniteGazeMotion_ReachesEveryTargetOnTimeWithoutOvershootOrDiagonalDoglegs()
    {
        var layout = Portrait();
        var gaze = new FacialAvatarGaze(layout);
        var endpoints = new HashSet<FacialEyeOffset>();
        for (int direction = 1; direction <= 8; direction++)
        {
            gaze.Reset();
            var vector = FacialGazeDirections.Vector((FacialGazeDirection)direction);
            var expected = FacialGazeDirections.PixelTarget(layout.Eyes[0], 2, vector.X * 0.7f, vector.Y * 0.7f);
            for (int frame = 0; frame < 12; frame++)
            {
                gaze.MoveNormalized(1f / 60, vector.X * 0.7f, vector.Y * 0.7f, 0.2f);
                var value = gaze.GetOffset(0);
                Assert.Equal(value, gaze.GetOffset(1));
                Assert.Equal(0, value.X % 2); Assert.Equal(0, value.Y % 2);
                Assert.InRange(value.X, Math.Min(0, expected.X), Math.Max(0, expected.X));
                Assert.InRange(value.Y, Math.Min(0, expected.Y), Math.Max(0, expected.Y));
                if (vector.X != 0 && vector.Y != 0) Assert.Equal(Math.Abs(value.X), Math.Abs(value.Y));
            }
            Assert.Equal(expected, gaze.GetOffset(0));
            Assert.Equal(1f, gaze.MoveProgress);
            Assert.NotEqual(default, expected);
            endpoints.Add(expected);
            for (int frame = 0; frame < 12; frame++) gaze.MoveNormalized(1f / 60, 0f, 0f, 0.2f);
            Assert.Equal(default, gaze.GetOffset(0));
        }
        Assert.Equal(8, endpoints.Count);
    }

    [Fact]
    public void EqualQuantizedTargets_DoNotRestartTheMoveAndSpeechCanInterrupt()
    {
        var gaze = new FacialAvatarGaze(Portrait());
        for (int i = 0; i < 12; i++) gaze.MoveNormalized(1f / 60, i % 2 == 0 ? 0.6f : 0.61f, 0f, 0.2f);
        Assert.Equal(1f, gaze.MoveProgress);
        Assert.Equal(new FacialEyeOffset(2, 0), gaze.GetOffset(0));
        gaze.MoveNormalized(0.05f, -1f, -1f, 0.22f);
        for (int i = 0; i < 10; i++) gaze.MoveNormalized(0.02f, 0f, 0f, 0.16f);
        Assert.Equal(default, gaze.GetOffset(0));
        Assert.Equal(default, gaze.GetOffset(1));
        var invalid = gaze.GetOffset(0);
        foreach (float dt in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            gaze.MoveNormalized(dt, 1f, 1f, 0.2f);
        Assert.Equal(invalid, gaze.GetOffset(0));
    }

    [Fact]
    public void FiniteGazeCurve_IsFrameRateIndependentAndKeepsACompletedFixationStill()
    {
        var slow = new FacialAvatarGaze(Portrait());
        var fast = new FacialAvatarGaze(Portrait());
        for (int i = 0; i < 3; i++) slow.MoveNormalized(1f / 30, 1f, -1f, 0.2f);
        for (int i = 0; i < 6; i++) fast.MoveNormalized(1f / 60, 1f, -1f, 0.2f);
        Assert.Equal(slow.GetOffset(0), fast.GetOffset(0));
        Assert.InRange(Math.Abs(slow.MoveProgress - fast.MoveProgress), 0f, 0.00001f);
        for (int i = 0; i < 600; i++)
        {
            slow.MoveNormalized(1f / 60, 1f, -1f, 0.2f);
            fast.MoveNormalized(1f / 60, 1f, -1f, 0.2f);
            Assert.Equal(slow.GetOffset(0), fast.GetOffset(0));
        }
        Assert.Equal(new FacialEyeOffset(2, -2), slow.GetOffset(0));
        Assert.Equal(1f, slow.MoveProgress);
    }

    [Fact]
    public void GlanceBlinkRequest_IsOneShotAndCanceledBySpeech()
    {
        var attention = new FacialAvatarAttention(Settings(blinkChance: 1));
        Advance(attention, 0.25f);
        Assert.True(attention.ConsumeBlinkRequest());
        Assert.False(attention.ConsumeBlinkRequest());
        attention.Reset(1); Advance(attention, 0.25f);
        attention.Update(0.01f, true, false);
        Assert.False(attention.ConsumeBlinkRequest());
    }

    [Fact]
    public void LegacyExpressionAndDebugControls_PreserveTheirPriorities()
    {
        var legacy = new FacialAvatarAttention(Settings(enabled: false));
        Advance(legacy, 4f, speaking: true, inside: true);
        Assert.Equal(FacialAttentionMode.MouseTracking, legacy.Mode);
        Advance(legacy, 4f);
        Assert.Equal(FacialAttentionMode.Neutral, legacy.Mode);
        var attention = new FacialAvatarAttention(Settings());
        Advance(attention, 4f, allowIdle: false);
        Assert.Equal(FacialAttentionMode.Neutral, attention.Mode);
        foreach (var debug in Enum.GetValues<FacialAttentionDebugMode>())
        {
            if (!Enum.TryParse(debug.ToString(), out FacialGazeDirection direction)) continue;
            attention.DebugMode = debug;
            attention.Update(0.1f, true, true, true);
            Assert.Equal(direction, attention.Direction);
        }
        attention.DebugMode = FacialAttentionDebugMode.Focus;
        attention.Update(0.1f, false, true, true);
        Assert.Equal(FacialAttentionMode.Focused, attention.Mode);
        attention.Reset();
        Assert.Equal(FacialAttentionDebugMode.Auto, attention.DebugMode);
        var expression = JsonSerializer.Deserialize<FacialAvatarExpression>(
            "{\"FocusGaze\":true,\"AllowIdleGaze\":false}")!;
        Assert.True(expression.FocusGaze); Assert.False(expression.AllowIdleGaze);
    }

    [Fact]
    public void InvalidTimingAndProbabilitiesFailLoadingWithoutAdvancingInvalidFrames()
    {
        var attention = new FacialAvatarAttention(Settings());
        Advance(attention, 0.25f);
        var before = attention.Snapshot;
        foreach (float dt in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            attention.Update(dt, true, true, true);
        Assert.Equal(before, attention.Snapshot);
        foreach (var settings in new[]
        {
            new FacialAvatarAttentionSettings { IdleDelaySeconds = -1f },
            new FacialAvatarAttentionSettings { MinimumLookSeconds = float.NaN },
            new FacialAvatarAttentionSettings { MaximumRestSeconds = 0.1f },
            new FacialAvatarAttentionSettings { MaximumGazeAmount = 1.1f },
            new FacialAvatarAttentionSettings { FocusMoveSeconds = 0f },
            new FacialAvatarAttentionSettings { MouseResponse = float.NaN },
            new FacialAvatarAttentionSettings { ShortFixationChance = 0.8f, LongFixationChance = 0.8f },
            new FacialAvatarAttentionSettings { DirectionWeights = new() { Up = -1f } },
        })
            Assert.Throws<InvalidOperationException>(() => new FacialAvatarAttention(settings));
    }
}
