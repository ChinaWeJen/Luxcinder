using System.Buffers.Binary;
using System.IO;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class RaniaAssetTests
{
    [Fact]
    public void PortraitSheet_MatchesConfiguredFrameGrid()
    {
        string path = InRepo("Content", "DialogueSystem", "RaniaDialogue", "Assets", "UI", "RaniaBreathBoneAction.png");
        (int width, int height) = ReadPngSize(path);

        Assert.Equal(114 * 7, width);
        Assert.Equal(258 * 6, height);
        Assert.True(40 <= 7 * 6);
    }

    [Theory]
    [InlineData("DialoguePanel.png", 200, 58)]
    [InlineData("PlayerSelectionBox.png", 79, 42)]
    [InlineData("AvatarFrame.png", 310, 246)]
    [InlineData("DialogueBox.png", 852, 218)]
    [InlineData("NameBar.png", 362, 94)]
    [InlineData("OptionBox.png", 272, 66)]
    public void DialogueTexture_MatchesConfiguredPixelSize(string fileName, int expectedWidth, int expectedHeight)
    {
        string path = fileName is "AvatarFrame.png" or "DialogueBox.png" or "NameBar.png" or "OptionBox.png"
            ? InRepo("Content", "DialogueSystem", "RaniaDialogue", "Assets", "UI", fileName)
            : InRepo("Assets", "Textures", "UI", "Dialogue", fileName);

        Assert.Equal((expectedWidth, expectedHeight), ReadPngSize(path));
    }

    [Fact]
    public void RaniaAvatar_MatchesConfiguredFrameSize()
    {
        string path = InRepo("Content", "DialogueSystem", "RaniaDialogue", "Assets", "Avatar", "RaniaAvatar01.png");
        Assert.Equal((186, 248), ReadPngSize(path));
    }

    [Theory]
    [InlineData("RaniaTalk.ogg")]
    [InlineData("RaniaTalk2.ogg")]
    public void TypewriterVoiceAsset_Exists(string fileName)
    {
        string path = InRepo("Assets", "Sounds", "NPC", "Rania", fileName);

        Assert.True(File.Exists(path), $"Missing Rania voice asset: {path}");
        Assert.True(new FileInfo(path).Length > 0, $"Empty Rania voice asset: {path}");
    }

    private static string InRepo(params string[] parts)
    {
        string path = RepositoryTestPaths.Root;
        foreach (string part in parts)
            path = Path.Combine(path, part);
        return path;
    }

    private static (int Width, int Height) ReadPngSize(string path)
    {
        byte[] header = File.ReadAllBytes(path)[..24];
        Assert.Equal(0x89, header[0]);
        Assert.Equal((byte)'P', header[1]);
        Assert.Equal((byte)'N', header[2]);
        Assert.Equal((byte)'G', header[3]);

        int width = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4));
        return (width, height);
    }
}
