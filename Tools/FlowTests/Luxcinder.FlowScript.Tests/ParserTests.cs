using System.Text;
using Luxcinder.Functions.Flow.Scripting;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class ParserTests
{
    [Fact]
    public void Parse_TriggerBlock_AllowsSpaceBeforeBrace()
    {
        string src = "npcTalk { say [a] \"hi\"; }";
        LuxFlowV2Script script = LuxFlowV2Parser.Parse("<mem>", src);
        Assert.True(script.Entries.ContainsKey("npcTalk"));
    }

    [Fact]
    public void Parse_Say_AllowsSpaceBeforeTextIdBracket()
    {
        string src = """
                     npcTalk {
                       say [Siay.demo.accepted] "ok";
                     }
                     """;
        LuxFlowV2Script script = LuxFlowV2Parser.Parse("<mem>", src);
        Assert.True(script.Entries.ContainsKey("npcTalk"));
    }

    [Fact]
    public void Parse_AndValidate_SiayDemo()
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, "Assets", "Flow", "Scripts", "NPC", "Siay", "siay_demo.luxflow");
        Assert.True(File.Exists(path), $"Missing test asset: {path}");

        string text = File.ReadAllText(path, Encoding.UTF8);
        LuxFlowV2Script script = LuxFlowV2Parser.Parse(path, text);

        bool ok = LuxFlowV2Validator.TryValidate(script, LuxFlowV2ValidationProfile.Empty, out string? error, out var warnings);
        Assert.True(ok, error);
        Assert.NotNull(warnings);
    }

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(dir))
        {
            string marker = Path.Combine(dir, "tmodproject.json");
            if (File.Exists(marker))
                return dir;

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("Failed to locate repo root (tmodproject.json not found).");
    }
}

