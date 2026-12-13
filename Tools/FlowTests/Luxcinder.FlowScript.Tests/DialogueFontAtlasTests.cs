using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueFontAtlasTests
{
    [Theory]
    [InlineData("DialogueOrangeAtlas", "OrangeFont.ttf", "Outline")]
    [InlineData("DialoguePixelAtlas", "Pixel11px.ttf", "NativePixelContours")]
    public void AtlasMatchesTheRequestedFontAndCoversDialogueGlyphs(string atlasName, string source, string rendering)
    {
        string directory=Path.Combine(RepositoryTestPaths.Root,"Assets/Textures/Font");
        using var document=JsonDocument.Parse(File.ReadAllText(Path.Combine(directory,atlasName+".json")));
        var root=document.RootElement;
        string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(directory,source))))
            .ToLowerInvariant();
        Assert.Equal(hash,root.GetProperty("SourceSha256").GetString());
        Assert.Equal(source,root.GetProperty("Source").GetString());
        Assert.Equal(rendering,root.GetProperty("Rendering").GetString());
        Assert.Equal(11,root.GetProperty("PixelSize").GetInt32());
        Assert.Equal(4,root.GetProperty("RasterScale").GetInt32());
        int width=root.GetProperty("Width").GetInt32(), height=root.GetProperty("Height").GetInt32();
        var codes=new HashSet<char>();
        foreach (var glyph in root.GetProperty("Glyphs").EnumerateArray())
        {
            Assert.True(codes.Add((char)glyph[0].GetInt32()));
            Assert.True(glyph[1].GetInt32()+glyph[3].GetInt32() <= width);
            Assert.True(glyph[2].GetInt32()+glyph[4].GetInt32() <= height);
            Assert.True(glyph[7].GetSingle() >= 0f);
        }
        foreach (char character in "你好！勇者，你可以保护我吗？冉妮娅选项ABC123 .?!")
            Assert.Contains(character,codes);
        foreach (string path in Directory.EnumerateFiles(Path.Combine(RepositoryTestPaths.Root,
            "Content/DialogueSystem/RaniaDialogue"), "*.luxscript2", SearchOption.AllDirectories))
            foreach (string line in File.ReadLines(path))
                if (line.TrimStart().StartsWith("zh:"))
                    foreach (char character in line.Trim()[3..].Trim())
                        Assert.Contains(character, codes);
    }

    [Theory]
    [InlineData("DialogueOrangeAtlas")]
    [InlineData("DialoguePixelAtlas")]
    public void FontAndFallbackCoverAllRaniaDialogueLanguages(string atlasName)
    {
        string directory = Path.Combine(RepositoryTestPaths.Root, "Assets/Textures/Font");
        var codes = new HashSet<char>();
        foreach (string name in new[] { atlasName, "DialogueCjkFallbackAtlas" })
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, name + ".json")));
            foreach (var glyph in document.RootElement.GetProperty("Glyphs").EnumerateArray())
                codes.Add((char)glyph[0].GetInt32());
        }

        string scripts = Path.Combine(RepositoryTestPaths.Root, "Content/DialogueSystem/RaniaDialogue/Dialogues");
        string[] prefixes = { "zh:", "en:", "zh-Hant:", "ja-JP:" };
        foreach (string path in Directory.EnumerateFiles(scripts, "*.luxscript2"))
        {
            foreach (string line in File.ReadLines(path))
            {
                string content = line.TrimStart();
                string? prefix = Array.Find(prefixes, p => content.StartsWith(p, StringComparison.Ordinal));
                if (prefix == null)
                    continue;
                foreach (char character in content[prefix.Length..].Trim())
                    Assert.True(codes.Contains(character), $"{Path.GetFileName(path)} ({prefix}) lacks '{character}' in {atlasName} and fallback.");
            }
        }
    }
}
