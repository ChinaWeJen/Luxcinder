using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class FacialAvatarBlinkTests
{
    [Fact]
    public void GlanceBlink_DoesNotInterruptAnExistingBlinkOrOverrideDisabledOrPausedAnimation()
    {
        var blink = new FacialAvatarBlink(Profile());
        Assert.False(blink.TryPlayGlanceBlink(false));
        Assert.True(blink.TryPlayGlanceBlink(true));
        blink.Update(0.05f);
        var before = blink.Snapshot;
        Assert.False(blink.TryPlayGlanceBlink(true));
        Assert.Equal(before, blink.Snapshot);
        blink.Reset(); blink.Paused = true;
        Assert.False(blink.TryPlayGlanceBlink(true));
        Assert.False(new FacialAvatarBlink(Profile(enabled: false)).TryPlayGlanceBlink(true));
        Assert.False(new FacialAvatarBlink(null).TryPlayGlanceBlink(true));
    }

    private static FacialAvatarBlinkProfile Profile(bool enabled = true, float chance = 0) => new()
    {
        Enabled = enabled, MinimumIntervalSeconds = 0.4f, MaximumIntervalSeconds = 0.8f,
        DoubleBlinkChance = chance, DoubleBlinkGapSeconds = 0.1f,
        Frames = new[]
        {
            new FacialAvatarBlinkFrame { Pose = "Half", Seconds = 0.04f },
            new FacialAvatarBlinkFrame { Pose = "Closed", Seconds = 0.06f },
            new FacialAvatarBlinkFrame { Pose = "Half", Seconds = 0.05f },
        }
    };

    [Fact]
    public void ForcedBlink_ClosesHoldsReopensAndReturnsToWaiting()
    {
        var blink = new FacialAvatarBlink(Profile(), 42);
        Assert.True(blink.Play());
        Assert.Equal("Half", blink.Pose);
        blink.Update(0.045f); Assert.Equal("Closed", blink.Pose);
        blink.Update(0.06f); Assert.Equal("Half", blink.Pose);
        blink.Update(0.05f);
        Assert.Equal("Open", blink.Pose);
        Assert.Equal(FacialBlinkPhase.Waiting, blink.Snapshot.Phase);
        Assert.Equal(1, blink.Snapshot.CompletedBlinks);
        Assert.InRange(blink.Snapshot.SecondsRemaining, 0.39f, 0.8f);
    }

    [Fact]
    public void ForcedDoubleBlink_HasOneOpenGapAndExactlyTwoCycles()
    {
        var blink = new FacialAvatarBlink(Profile(), 42);
        blink.Play(true); blink.Update(0.155f);
        Assert.Equal(FacialBlinkPhase.DoubleBlinkGap, blink.Snapshot.Phase);
        Assert.Equal("Open", blink.Pose);
        blink.Update(0.1f);
        Assert.Equal(FacialBlinkPhase.Blinking, blink.Snapshot.Phase);
        blink.Update(0.15f);
        Assert.Equal(FacialBlinkPhase.Waiting, blink.Snapshot.Phase);
        Assert.Equal(2, blink.Snapshot.CompletedBlinks);
    }

    [Fact]
    public void PauseAndInactiveClock_FreezeTheExactPoseAndResumeWithoutSkipping()
    {
        var blink = new FacialAvatarBlink(Profile());
        blink.Play(); blink.Update(0.05f);
        var state = blink.Snapshot;
        blink.Update(1f, false);
        Assert.Equal(state, blink.Snapshot);
        blink.Paused = true;
        var paused = blink.Snapshot;
        blink.Update(1f);
        Assert.Equal(paused, blink.Snapshot);
        blink.Paused = false; blink.Update(0.06f);
        Assert.Equal("Half", blink.Pose);
    }

    [Fact]
    public void FixedSeed_ReplaysAutomaticTimingAndDoubleBlinkDecisions()
    {
        var first = new FacialAvatarBlink(Profile(chance: 0.6f), 813);
        var second = new FacialAvatarBlink(Profile(chance: 0.6f), 813);
        for (int i = 0; i < 1800; i++)
        {
            first.Update(1f / 60); second.Update(1f / 60);
            Assert.Equal(first.Snapshot, second.Snapshot);
        }
        Assert.True(first.Snapshot.CompletedBlinks > 20);
    }

    [Fact]
    public void AutomaticSequence_IsIndependentOfOrdinaryFrameRate()
    {
        var first = new FacialAvatarBlink(Profile(chance: 0.35f), 62);
        var second = new FacialAvatarBlink(Profile(chance: 0.35f), 62);
        for (int i = 0; i < 360; i++) first.Update(1f / 30);
        for (int i = 0; i < 720; i++) second.Update(1f / 60);
        Assert.Equal(first.Snapshot.Phase, second.Snapshot.Phase);
        Assert.Equal(first.Pose, second.Pose);
        Assert.Equal(first.Snapshot.RandomState, second.Snapshot.RandomState);
        Assert.Equal(first.Snapshot.CompletedBlinks, second.Snapshot.CompletedBlinks);
        Assert.InRange(Math.Abs(first.Snapshot.SecondsRemaining - second.Snapshot.SecondsRemaining), 0, 0.0001f);
    }

    [Fact]
    public void DisabledAuto_StillAllowsManualPlayAndSingleFrameInspection()
    {
        var blink = new FacialAvatarBlink(Profile(enabled: false));
        for (int i = 0; i < 120; i++) blink.Update(0.1f);
        Assert.Equal(0, blink.Snapshot.CompletedBlinks);
        Assert.Equal("Open", blink.Pose);
        Assert.True(blink.Step()); Assert.Equal("Half", blink.Pose);
        Assert.True(blink.Paused);
        blink.Step(); Assert.Equal("Closed", blink.Pose);
        blink.Update(0.2f); Assert.Equal("Closed", blink.Pose);
        blink.Step(); Assert.Equal("Half", blink.Pose);
        blink.Step(); Assert.Equal("Open", blink.Pose);
        blink.Play(); blink.Update(0.2f);
        Assert.Equal("Open", blink.Pose);
        Assert.Equal(2, blink.Snapshot.CompletedBlinks);
    }

    [Fact]
    public void DebugSpeedAndSeedReset_AreLocalAndReproducible()
    {
        var blink = new FacialAvatarBlink(Profile(), 981);
        var fresh = new FacialAvatarBlink(Profile(), 981);
        blink.SetSpeed(0.25f); blink.Play();
        blink.Update(0.08f); Assert.Equal("Half", blink.Pose);
        blink.Paused = true; blink.Reset(981);
        Assert.Equal(fresh.Snapshot, blink.Snapshot);
        var state = blink.Snapshot;
        foreach (float dt in new[] { 0f, -1f, float.NaN, float.PositiveInfinity }) blink.Update(dt);
        Assert.Equal(state, blink.Snapshot);
    }

    [Fact]
    public void Suspension_DoesNotReplayManyMissedBlinks()
    {
        var blink = new FacialAvatarBlink(Profile());
        blink.Play(); blink.Update(100000f);
        Assert.Equal(1, blink.Snapshot.CompletedBlinks);
        Assert.Equal("Open", blink.Pose);
    }

    [Fact]
    public void InvalidProfilesAreRejectedAndMissingProfileStaysOpen()
    {
        Assert.Throws<InvalidOperationException>(() => new FacialAvatarBlink(new()));
        Assert.Throws<InvalidOperationException>(() => new FacialAvatarBlink(new()
        { MinimumIntervalSeconds = float.NaN, Frames = Profile().Frames }));
        var blink = new FacialAvatarBlink(null);
        Assert.False(blink.Play()); Assert.False(blink.Step());
        blink.Update(1f);
        Assert.Equal("Open", blink.Pose);
        foreach (float speed in new[] { 0f, 4.1f, float.NaN })
            Assert.Throws<ArgumentOutOfRangeException>(() => blink.SetSpeed(speed));
    }
}
