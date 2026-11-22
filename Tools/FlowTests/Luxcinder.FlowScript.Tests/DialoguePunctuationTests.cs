using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialoguePunctuationTests
{
    private static DialogueTypewriterSettings Settings(int endCharacters = 0) => new(
        enablePunctuationPauses: true, commaPauseSeconds: 0.14f, ellipsisPauseSeconds: 0.26f,
        commaSlowCharacters: 4, commaSlowSpeedScale: 0.6f,
        sentenceEndSlowCharacters: endCharacters, sentenceEndSlowSpeedScale: 0.65f);

    [Theory]
    [InlineData('，')]
    [InlineData(',')]
    public void Comma_SlowsFollowingGraphemesThenGraduallyRecovers(char comma)
    {
        var plan = DialoguePunctuationPlan.Parse($"起{comma}甲乙丙丁戊");
        var scales = Enumerable.Range(2, 5).Select(i => plan.GetSpeedScale(i, Settings())).ToArray();
        Assert.Equal(0.6f, scales[0], 5);
        Assert.True(scales[0] < scales[1] && scales[1] < scales[2] && scales[2] < scales[3]);
        Assert.Equal(1f, scales[3]);
        Assert.Equal(1f, scales[4]);
        Assert.Equal(1f, plan.GetSpeedScale(0, Settings()));
    }

    [Theory]
    [InlineData('。')]
    [InlineData('.')]
    public void Period_SlowsOnlyTheLastFourLettersBeforeIt(char period)
    {
        var plan = DialoguePunctuationPlan.Parse($"甲乙丙丁戊{period}后");
        var settings = Settings(4);
        Assert.Equal(1f, plan.GetSpeedScale(0, settings));
        for (int i = 1; i < 4; i++)
            Assert.True(plan.GetSpeedScale(i, settings) > plan.GetSpeedScale(i + 1, settings));
        Assert.Equal(0.65f, plan.GetSpeedScale(4, settings), 5);
        Assert.Equal(1f, plan.GetSpeedScale(6, settings));
    }

    [Fact]
    public void DecimalAndEllipsis_DoNotActAsSentenceEndingPeriods()
    {
        const string text = "数值1.25...继续";
        var plan = DialoguePunctuationPlan.Parse(text);
        for (int i = 0; i < plan.ElementCount; i++)
            Assert.Equal(1f, plan.GetSpeedScale(i, Settings(4)));
        Assert.Equal(0f, plan.GetPauseSeconds(text.IndexOf("...", StringComparison.Ordinal), Settings()));
        Assert.Equal(0.26f, plan.GetPauseSeconds(text.LastIndexOf('.'), Settings()), 5);
    }

    [Theory]
    [InlineData("！", 4, 1)]
    [InlineData("!！", 8, 2)]
    [InlineData("！！！", 10, 3)]
    [InlineData("!!!!", 10, 3)]
    public void Exclamations_ExpandTheShakeRangeWithCount(string marks, int affectedLetters, int level)
    {
        var plan = DialoguePunctuationPlan.Parse("甲乙丙丁戊己庚辛壬癸" + marks);
        Assert.Equal(affectedLetters,
            Enumerable.Range(0, 10).Count(i => plan.GetGlyph(i).ShakeCount == level));
        Assert.All(Enumerable.Range(10, marks.Length), i => Assert.Equal(level, plan.GetGlyph(i).ShakeCount));
    }

    [Theory]
    [InlineData("？", 6, 1)]
    [InlineData("?？", 10, 2)]
    [InlineData("???", 10, 2)]
    public void Questions_FloatTheNearbyPhraseOrWholeSentence(string marks, int affectedLetters, int level)
    {
        var plan = DialoguePunctuationPlan.Parse("甲乙丙丁戊己庚辛壬癸" + marks);
        Assert.Equal(affectedLetters,
            Enumerable.Range(0, 10).Count(i => plan.GetGlyph(i).FloatCount == level));
    }

    [Fact]
    public void WholeSentence_StopsAtThePreviousSentenceAndIncludesItsCommas()
    {
        var plan = DialoguePunctuationPlan.Parse("前句。甲乙，丙丁！！！后句。");
        Assert.Equal(0, plan.GetGlyph(0).ShakeCount);
        for (int i = 3; i < 8; i++) Assert.Equal(3, plan.GetGlyph(i).ShakeCount);
        Assert.Equal(0, plan.GetGlyph(11).ShakeCount);
        Assert.True(plan.GetGlyph(3).ShakeOrder < plan.GetGlyph(7).ShakeOrder);
    }

    [Fact]
    public void MixedExclamationsAndQuestions_ShareTheSentenceWithoutCrossingAPeriod()
    {
        var plan = DialoguePunctuationPlan.Parse("前句。甲乙！！！？？");
        Assert.Equal(0, plan.GetGlyph(0).FloatCount);
        foreach (int index in new[] { 3, 4 })
        {
            Assert.Equal(3, plan.GetGlyph(index).ShakeCount);
            Assert.Equal(2, plan.GetGlyph(index).FloatCount);
        }
        var empty = DialoguePunctuationPlan.Parse("前句。！！！");
        Assert.Equal(0, empty.GetGlyph(0).ShakeCount);
    }

    [Fact]
    public void MarkupAndCombinedCharacters_KeepTheirVisibleGraphemeIndices()
    {
        var colored = DialoguePunctuationPlan.Parse("前[c/FFAA00:甲乙丙丁！！]后[i:1]");
        var plain = DialoguePunctuationPlan.Parse("前甲乙丙丁！！后[i:1]");
        Assert.Equal(plain.ElementCount, colored.ElementCount);
        for (int i = 0; i < plain.ElementCount; i++)
            Assert.Equal(plain.GetGlyph(i), colored.GetGlyph(i));
        var combined = DialoguePunctuationPlan.Parse("e\u0301😀甲乙！");
        Assert.Equal(5, combined.ElementCount);
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(1, combined.GetGlyph(i).ShakeCount));
    }

    [Fact]
    public void Emphasis_ActivatesOnlyAfterTheMarkAndDoesNotMoveUnrelatedSentences()
    {
        var plan = DialoguePunctuationPlan.Parse("之前。甲乙丙丁！");
        var motion = new DialoguePunctuationMotion();
        motion.Reset(plan);
        motion.Update(1f, 7);
        Assert.Equal(default, motion.Sample(5));
        motion.Update(0.01f, plan.ElementCount);
        Assert.Equal(default, motion.Sample(5));
        motion.Update(0.3f, plan.ElementCount);
        Assert.NotEqual(default, motion.Sample(5));
        Assert.Equal(default, motion.Sample(0));
    }

    [Fact]
    public void Float_IsGentleAndTripleExclamationUsesDifferentLetterPhases()
    {
        var motion = new DialoguePunctuationMotion();
        motion.Reset(DialoguePunctuationPlan.Parse("甲乙丙丁？？"));
        motion.Complete();
        motion.Update(1f, 6);
        var before = motion.Sample(1);
        motion.Update(1f / 60f, 6);
        var after = motion.Sample(1);
        Assert.InRange(MathF.Abs(after.YInLineHeights - before.YInLineHeights), 0f, 0.002f);
        Assert.InRange(MathF.Abs(after.YInLineHeights), 0f, 0.033f);
        motion.Reset(DialoguePunctuationPlan.Parse("甲乙丙丁！！！"));
        motion.Complete();
        motion.Update(0.65f, 7);
        Assert.NotEqual(motion.Sample(0), motion.Sample(1));
        Assert.NotEqual(default, motion.Sample(3));
    }

    [Fact]
    public void Motion_MatchesAcrossFrameRatesAndClearsOnParagraphReset()
    {
        var plan = DialoguePunctuationPlan.Parse("甲乙丙丁！！");
        var slow = new DialoguePunctuationMotion();
        var fast = new DialoguePunctuationMotion();
        foreach (var motion in new[] { slow, fast }) { motion.Reset(plan); motion.Complete(); }
        for (int i = 0; i < 15; i++) slow.Update(1f / 30f, plan.ElementCount);
        for (int i = 0; i < 72; i++) fast.Update(1f / 144f, plan.ElementCount);
        Assert.Equal(slow.Sample(2).XInLineHeights, fast.Sample(2).XInLineHeights, 5);
        Assert.Equal(slow.Sample(2).YInLineHeights, fast.Sample(2).YInLineHeights, 5);
        slow.Reset(DialoguePunctuationPlan.Parse("普通对白"));
        slow.Complete(); slow.Update(1f, 4);
        Assert.Equal(default, slow.Sample(2));
    }

    [Fact]
    public void DoubleExclamation_ShakesSlightlyMoreThanSingleExclamation()
    {
        var single = new DialoguePunctuationMotion();
        var doubleMark = new DialoguePunctuationMotion();
        single.Reset(DialoguePunctuationPlan.Parse("甲乙丙丁戊！"));
        doubleMark.Reset(DialoguePunctuationPlan.Parse("甲乙丙丁戊！！"));
        single.Complete(); doubleMark.Complete();
        single.Update(0.6f, 6); doubleMark.Update(0.6f, 7);
        var a = single.Sample(4); var b = doubleMark.Sample(4);
        float first = MathF.Abs(a.XInLineHeights) + MathF.Abs(a.YInLineHeights);
        float second = MathF.Abs(b.XInLineHeights) + MathF.Abs(b.YInLineHeights);
        Assert.InRange(second / first, 1.35f, 1.45f);
    }

    [Fact]
    public void Session_TimingIncludingPausesIsIndependentOfFrameRateAndSkipResetsIt()
    {
        var slow = new DialogueTypewriterSession();
        var fast = new DialogueTypewriterSession();
        foreach (var session in new[] { slow, fast }) session.Reset("开始，甲乙丙丁。下一句，继续慢慢说话。");
        for (int i = 0; i < 60; i++) slow.Update(1f / 30f, 12f, Settings(4));
        for (int i = 0; i < 288; i++) fast.Update(1f / 144f, 12f, Settings(4));
        Assert.Equal(slow.DisplayedTextElements, fast.DisplayedTextElements);
        Assert.True(slow.DisplayedTextElements > 4 && !slow.IsComplete);
        slow.Skip();
        Assert.True(slow.IsComplete);
        slow.Reset("甲乙");
        slow.Update(0.1f, 10f, Settings(4));
        Assert.Equal("甲", slow.VisibleText);
    }
}
