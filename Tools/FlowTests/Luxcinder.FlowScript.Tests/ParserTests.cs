using System;
using System.IO;
using System.Text;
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
        string src = "npcTalk { say [Siay.demo.accepted] \"ok\"; }";
        LuxScriptScript script = LuxScriptParser.Parse("<mem>", src);
        Assert.True(script.Entries.ContainsKey("npcTalk"));
    }

    [Fact]
    public void Parse_AndValidate_SiayDemo()
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(
            repoRoot,
            "Tools",
            "FlowTests",
            "Luxcinder.FlowScript.Tests",
            "Fixtures",
            "Siay.luxscript");
        Assert.True(File.Exists(path), $"Missing test asset: {path}");

        string text = File.ReadAllText(path, Encoding.UTF8);
        LuxScriptScript script = LuxScriptParser.Parse(path.Replace('\\', '/'), text);

        bool ok = LuxScriptValidator.TryValidate(script, out string? error, out var warnings);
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

