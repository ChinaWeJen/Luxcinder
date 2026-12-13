using System.IO;
using System.Linq;
using System.Text;
using Luxcinder.Content.MainDialogueSystem.Core;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Content.MainDialogueSystem.Scripting;
using Luxcinder.Functions.Scripting.LuxScript;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class ParserTests
{
    [Fact]
    public void Parse_TriggerBlock_AllowsSpaceBeforeBrace()
    {
        string src = "npcTalk { say [a] \"hi\"; }";
        LuxScriptScript script = LuxScriptParser.Parse("<mem>", src);
        Assert.True(script.Entries.ContainsKey("npcTalk"));
    }

    [Fact]
    public void Parse_Say_AllowsSpaceBeforeTextIdBracket()
    {
        string src = "npcTalk { say [Rania.demo.accepted] \"ok\"; }";
        LuxScriptScript script = LuxScriptParser.Parse("<mem>", src);
        Assert.True(script.Entries.ContainsKey("npcTalk"));
    }

    [Fact]
    public void Parse_AndValidate_RaniaDemo()
    {
        string repoRoot = RepositoryTestPaths.Root;
        string path = Path.Combine(
            repoRoot,
            "Tools",
            "FlowTests",
            "Luxcinder.FlowScript.Tests",
            "Fixtures",
            "Rania.luxscript");
        Assert.True(File.Exists(path), $"Missing test asset: {path}");

        string text = File.ReadAllText(path, Encoding.UTF8);
        LuxScriptScript script = LuxScriptParser.Parse(path.Replace('\\', '/'), text);

        bool ok = LuxScriptValidator.TryValidate(script, out string? error, out var warnings);
        Assert.True(ok, error);
        Assert.NotNull(warnings);
    }

    [Fact]
    public void ParseAndValidate_AllRaniaDialogues()
    {
        string directory = Path.Combine(
            RepositoryTestPaths.Root,
            "Content",
            "DialogueSystem",
            "RaniaDialogue",
            "Dialogues");
        string[] paths = Directory.GetFiles(directory, "*.luxscript2", SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(paths);

        foreach (string path in paths)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            var lexer = new DialogueScriptLexer(text);
            var parser = new DialogueScriptParser(lexer.Tokenize());
            DialogueScript script = parser.ParseScript();

            Assert.True(
                parser.Errors.Count == 0,
                $"{Path.GetFileName(path)}:{Environment.NewLine}{string.Join(Environment.NewLine, parser.Errors)}");
            foreach (DialogueParagraph paragraph in script.ParagraphList)
            {
                foreach (DialogueOption option in paragraph.Options)
                {
                    if (!string.IsNullOrEmpty(option.TargetParagraph))
                    {
                        Assert.True(
                            script.GetParagraph(option.TargetParagraph) != null,
                            $"{Path.GetFileName(path)}: missing option target '{option.TargetParagraph}'.");
                    }
                }

                foreach (DialogueAction action in paragraph.Actions.Where(IsJump))
                {
                    if (!string.IsNullOrEmpty(action.Parameter))
                    {
                        Assert.True(
                            script.GetParagraph(action.Parameter) != null,
                            $"{Path.GetFileName(path)}: missing jump target '{action.Parameter}'.");
                    }
                }
            }
        }
    }

    private static bool IsJump(DialogueAction action) =>
        action.Type is DialogueActionType.Jump or DialogueActionType.JumpWithReturn;

    [Theory]
    [InlineData("Phase1_Meet", "答应找书", "暂缓找书", null, "Rania_Help")]
    [InlineData("Phase2_HelpDone", "答应搭建", "暂缓搭建", "Rania_Help", "Rania_Tower")]
    [InlineData("Phase3_TowerDone", "答应调查", "暂缓调查", "Rania_Tower", "Rania_ChaseFlash")]
    [InlineData("Phase4_BossKilled", "答应净化", "暂缓净化", "Rania_ChaseFlash", "Rania_Shimmer")]
    [InlineData("Phase5_Return", "给予吊坠", "暂缓归还", "Rania_Shimmer", null)]
    public void RaniaMissionActions_RequireThePlayersConfirmation(
        string scriptName, string confirm, string defer, string? completed, string? accepted)
    {
        string path = Path.Combine(RepositoryTestPaths.Root,
            "Content/DialogueSystem/RaniaDialogue/Dialogues", scriptName + ".luxscript2");
        var script = new DialogueScriptParser(new DialogueScriptLexer(File.ReadAllText(path)).Tokenize()).ParseScript();
        var actionLog = new List<string>();
        DialogueActionRegistry.OnCompleteMission = id => actionLog.Add("complete " + id);
        DialogueActionRegistry.OnAddMission = id => actionLog.Add("accept " + id);
        try
        {
            var state = new DialogueState(script);
            // Follow the first option until reaching the confirmation choice.
            for (int steps = 0; !state.CurrentParagraph.Options.Any(o => o.TargetParagraph == confirm); steps++)
            {
                Assert.True(steps < script.ParagraphList.Count, "The confirmation choice must be reachable.");
                Assert.True(state.CurrentParagraph.Options.Count > 0 ? state.SelectOption(0) : state.Continue());
            }
            Assert.Empty(actionLog);
            var choice = state.CurrentParagraph;
            Assert.True(state.SelectOption(choice.Options.FindIndex(o => o.TargetParagraph == defer)));
            Assert.False(state.Continue());
            Assert.Empty(actionLog);

            Assert.True(state.TryRestoreParagraph(choice.Name, -1));
            Assert.True(state.SelectOption(choice.Options.FindIndex(o => o.TargetParagraph == confirm)));
            Assert.Empty(actionLog);
            for (int steps = 0; ; steps++)
            {
                Assert.True(steps < script.ParagraphList.Count, "The confirmed dialogue must reach an ending.");
                if (!(state.CurrentParagraph.Options.Count > 0 ? state.SelectOption(0) : state.Continue()))
                    break;
            }

            var expected = new List<string>();
            if (completed != null) expected.Add("complete " + completed);
            if (accepted != null) expected.Add("accept " + accepted);
            Assert.Equal(expected, actionLog);
        }
        finally
        {
            DialogueActionRegistry.Clear();
        }
    }
}

