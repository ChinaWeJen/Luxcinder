using System.IO;
using System.Linq;
using System.Text;
using Luxcinder.Functions.Features.Dialogue.Core;
using Luxcinder.Functions.Features.Dialogue.Scripting;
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
            "NPCs",
            "TownNPCs",
            "Rania",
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
}

