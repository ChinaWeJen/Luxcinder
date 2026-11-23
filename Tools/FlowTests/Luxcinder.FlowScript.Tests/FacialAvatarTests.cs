using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class FacialAvatarTests
{
    private static string Root => Path.Combine(RepositoryTestPaths.Root,
        "Content/DialogueSystem/RaniaDialogue/Assets/Avatar/Rania");
    private static FacialAvatarLayout Layout() => JsonSerializer.Deserialize<FacialAvatarLayout>(
        File.ReadAllText(Path.Combine(Root, "FaceLayout.json")))!;
    private static FacialAvatarImage Part(string name) => ReadPng(Path.Combine(Root, name + ".png"));
    private static FacialAvatarImage Reference() => ReadPng(Path.Combine(Root, "../RaniaAvatar01.png"));

    [Theory]
    [InlineData("Default", "NormalMood")]
    [InlineData("Angry", "NormalMood")]
    [InlineData("Sad", "NormalMood")]
    [InlineData("GoodMood", "GoodMood")]
    public void RaniaSpeakingMouth_ReplacesOnlyTheMouthAndRestoresTheExpression(string expression, string mood)
    {
        var layout = Layout();
        var face = layout.Expressions[expression];
        var restingPart = layout.Mouths[face.Mouth];
        var speakingPart = layout.Mouths[Assert.IsType<string>(face.SpeakingMouth)];
        Assert.Equal($"Rania_{mood}_Mouth", restingPart.Texture);
        Assert.Equal($"Rania_{mood}_Mouth2", speakingPart.Texture);
        layout.Expressions.Add("Silent", new FacialAvatarExpression { Eyebrow = face.Eyebrow, Mouth = face.Mouth });
        var composer = new FacialAvatarComposer(layout, Part);
        var closedMouth = Part(restingPart.Texture);
        var openMouth = Part(speakingPart.Texture);
        var faceBase = Part(layout.Base.Texture);

        composer.Compose(expression, default, default, "Half");
        var resting = (uint[])composer.Pixels.Clone();
        var expected = (uint[])resting.Clone();
        for (int y = 0; y < closedMouth.Height; y++)
        {
            int index = (restingPart.Y + y) * layout.Width + restingPart.X;
            Array.Copy(faceBase.Pixels, index, expected, index, closedMouth.Width);
        }
        for (int y = 0; y < openMouth.Height; y++)
            for (int x = 0; x < openMouth.Width; x++)
            {
                int index = (speakingPart.Y + y) * layout.Width + speakingPart.X + x;
                uint pixel = openMouth.Pixels[y * openMouth.Width + x];
                if (pixel >> 24 != 0)
                    expected[index] = pixel;
            }

        composer.Compose(expression, default, default, "Half", mouthOpen: true);
        Assert.Equal(expected, composer.Pixels);
        composer.Compose(expression, default, default, "Half");
        Assert.Equal(resting, composer.Pixels);

        composer.Compose("Silent", default, default, "Half", mouthOpen: true);
        Assert.Equal(resting, composer.Pixels);
    }

    private static uint[] CorrectedReference()
    {
        uint[] expected = Reference().Pixels;
        var skin = Part("Rania_CharacterBaseLayer");
        // These thirteen 2x2 cells were iris pixels outside the authored right-eye contour.
        foreach (var (x, y) in new[] { (126, 104), (128, 104), (124, 106), (126, 106),
            (122, 108), (124, 108), (122, 110), (122, 112), (122, 114), (122, 116),
            (122, 118), (124, 120), (126, 122) })
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int index = (y + dy) * skin.Width + x + dx;
                    expected[index] = skin.Pixels[index];
                }
        return expected;
    }

    [Fact]
    public void EyeOpening_UsesOnlyTheAuthoredWhiteAlphaWithoutExpandingToTheIris()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        var white = Part(layout.EyeWhite.Texture);
        for (int eye = 0; eye < 2; eye++)
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                {
                    var crop = layout.Eyes[eye].WhiteSource;
                    int sx = x - layout.EyeWhite.X, sy = y - layout.EyeWhite.Y;
                    bool expected = sx >= crop.X && sx < crop.X + crop.Width &&
                        sy >= crop.Y && sy < crop.Y + crop.Height &&
                        (white.Pixels[sy * white.Width + sx] >> 24) != 0;
                    Assert.Equal(expected, composer.IsInEyeOpening(eye, x, y));
                }
    }

    [Fact]
    public void RightInnerEyeCorner_NeverPaintsWhiteOrIrisOverTheFace()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        var skin = Part(layout.Base.Texture);
        foreach (var offset in new[] { new FacialEyeOffset(0, 0), new(-6, -4), new(-6, 4), new(6, -4), new(6, 4) })
        {
            composer.Compose("Default", offset, offset);
            foreach (var (x, y) in new[] { (122, 112), (122, 116), (124, 120), (126, 104) })
                Assert.Equal(skin.Pixels[y * layout.Width + x], composer.Pixels[y * layout.Width + x]);
        }
    }

    [Fact]
    public void NeutralComposition_PreservesReferenceExceptTheExplicitRightEyeContourCorrection()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        composer.Compose("Default", default, default);
        Assert.Equal(CorrectedReference(), composer.Pixels);
    }

    [Fact]
    public void EveryGazeExtreme_PreservesAllPixelsOutsideTheEyeOpenings()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        uint[] neutral = CorrectedReference();
        bool anyMoved = false;
        for (int dx = -4; dx <= 4; dx += 2)
            for (int dy = -2; dy <= 2; dy += 2)
            {
                composer.Compose("Default", new(dx, dy), new(dx, dy));
                for (int y = 0; y < layout.Height; y++)
                    for (int x = 0; x < layout.Width; x++)
                    {
                        int i = y * layout.Width + x;
                        if (!composer.IsInEyeOpening(0, x, y) && !composer.IsInEyeOpening(1, x, y))
                            Assert.Equal(neutral[i], composer.Pixels[i]);
                        else
                            anyMoved |= neutral[i] != composer.Pixels[i];
                    }
            }
        Assert.True(anyMoved);
    }

    [Fact]
    public void EyebrowAndMouthVariants_ReplaceTheOriginalPartsWithoutBakedInFeatures()
    {
        var layout = Layout();
        layout.Eyebrows.Add("Blank", new FacialAvatarPart { Texture = "BlankEyebrow", X = 56, Y = 88 });
        layout.Mouths.Add("Blank", new FacialAvatarPart { Texture = "BlankMouth", X = 100, Y = 144 });
        layout.Expressions.Add("Blank", new FacialAvatarExpression { Eyebrow = "Blank", Mouth = "Blank" });
        var composer = new FacialAvatarComposer(layout, name => name switch
        {
            "BlankEyebrow" => new(94, 10, new uint[94 * 10]),
            "BlankMouth" => new(16, 6, new uint[16 * 6]),
            _ => Part(name),
        });
        uint[] original = CorrectedReference();
        composer.Compose("Blank", default, default);
        Assert.NotEqual(original[88 * layout.Width + 70], composer.Pixels[88 * layout.Width + 70]);
        Assert.NotEqual(original[144 * layout.Width + 106], composer.Pixels[144 * layout.Width + 106]);
        Assert.Equal(original[30 * layout.Width + 90], composer.Pixels[30 * layout.Width + 90]);
        composer.Compose("Default", default, default);
        Assert.Equal(original, composer.Pixels);
        composer.Compose("Unknown", default, default);
        Assert.Equal(original, composer.Pixels);
    }

    [Fact]
    public void Gaze_ClampsSnapsAndReturnsMoreSlowlyThanItFollows()
    {
        var gaze = new FacialAvatarGaze(Layout());
        gaze.Update(0.2f, true, 10000f, 10000f);
        Assert.Equal(new FacialEyeOffset(6, 4), gaze.GetOffset(0));
        Assert.Equal(new FacialEyeOffset(5, 3), gaze.GetOffset(1));
        gaze.Update(0.05f, false, 0f, 0f);
        Assert.True(gaze.GetOffset(0).X > 0);
        for (int i = 0; i < 120; i++) gaze.Update(1f / 60f, false, 0f, 0f);
        Assert.Equal(default, gaze.GetOffset(0));
        Assert.Equal(default, gaze.GetOffset(1));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void RaniaGaze_ReturnsThroughVisibleIntermediateOffsets(bool speaking, bool pointerInside)
    {
        const float dt = 1f / 60f;
        var layout = Layout();
        var attention = new FacialAvatarAttention(layout.Attention, layout: layout);
        var gaze = new FacialAvatarGaze(layout);

        void Update(bool isSpeaking, bool inside, float pointerX)
        {
            attention.Update(dt, isSpeaking, inside, pointerX: pointerX);
            if (attention.Mode == FacialAttentionMode.MouseTracking)
                gaze.UpdateNormalized(dt, attention.TargetX, attention.TargetY, MathF.Log(10f) / attention.MoveDurationSeconds);
            else
                gaze.MoveNormalized(dt, attention.TargetX, attention.TargetY, attention.MoveDurationSeconds);
        }

        for (int i = 0; i < 18; i++) Update(false, true, 1f);
        Assert.Equal(new FacialEyeOffset(6, 0), gaze.GetOffset(0));
        Assert.Equal(new FacialEyeOffset(5, 0), gaze.GetOffset(1));

        var leftOffsets = new HashSet<int>();
        var rightOffsets = new HashSet<int>();
        for (int i = 0; i < 21; i++)
        {
            var left = gaze.GetOffset(0);
            var right = gaze.GetOffset(1);
            Update(speaking, pointerInside, 0f);
            Assert.InRange(left.X - gaze.GetOffset(0).X, 0, 1);
            Assert.InRange(right.X - gaze.GetOffset(1).X, 0, 1);
            leftOffsets.Add(gaze.GetOffset(0).X);
            rightOffsets.Add(gaze.GetOffset(1).X);
        }

        Assert.Contains(1, leftOffsets);
        Assert.Contains(1, rightOffsets);
        Assert.Equal(default, gaze.GetOffset(0));
        Assert.Equal(default, gaze.GetOffset(1));
    }

    [Fact]
    public void Gaze_BothEyesUseTheirOwnCentersAndHysteresisPreventsBoundaryJitter()
    {
        var gaze = new FacialAvatarGaze(Layout());
        gaze.Update(1f, true, 154f, 113f);
        Assert.Equal(2, gaze.GetOffset(0).X);
        Assert.Equal(0, gaze.GetOffset(1).X);
        // The rounding boundary between positions 1 and 2 lies near pointer X=146.
        for (int i = 0; i < 100; i++)
        {
            gaze.Update(1f / 60f, true, 145f + (i % 2), 113f);
            Assert.Equal(2, gaze.GetOffset(0).X);
        }
        gaze.Reset();
        Assert.Equal(default, gaze.GetOffset(0));
    }

    [Fact]
    public void Gaze_IsFrameRateIndependentAndIgnoresInvalidElapsedTime()
    {
        var slow = new FacialAvatarGaze(Layout()); var fast = new FacialAvatarGaze(Layout());
        for (int i = 0; i < 9; i++) slow.Update(1f / 30f, true, -100f, -100f);
        for (int i = 0; i < 30; i++) fast.Update(0.01f, true, -100f, -100f);
        for (int i = 0; i < 2; i++) Assert.Equal(slow.GetOffset(i), fast.GetOffset(i));
        foreach (float dt in new[] { float.NaN, float.PositiveInfinity, -1f, 0f })
            slow.Update(dt, false, 0f, 0f);
        Assert.Equal(fast.GetOffset(0), slow.GetOffset(0));
    }

    [Fact]
    public void RepeatedPoses_DoNotReloadAnyTextureOrAllocateANewCanvas()
    {
        int reads = 0;
        var composer = new FacialAvatarComposer(Layout(), name => { reads++; return Part(name); });
        int initialReads = reads;
        uint[] canvas = composer.Pixels;
        for (int i = 0; i < 30; i++) composer.Compose("Default", new(i % 5 - 2, 0), default);
        Assert.Equal(initialReads, reads);
        Assert.Same(canvas, composer.Pixels);
    }

    [Fact]
    public void EveryBlinkMask_IsASubsetOfTheAuthoredEyeOpeningAndShrinksToEmpty()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        int previous = int.MaxValue;
        foreach (string pose in new[] { "Open", "Half", "Narrow", "Closed" })
        {
            int count = 0;
            for (int eye = 0; eye < 2; eye++)
                for (int y = 0; y < layout.Height; y++)
                    for (int x = 0; x < layout.Width; x++)
                        if (composer.IsInEyeOpening(eye, x, y, pose))
                        { Assert.True(composer.IsInEyeOpening(eye, x, y)); count++; }
            Assert.True(count < previous);
            previous = count;
        }
        Assert.Equal(0, previous);
    }

    [Fact]
    public void ClosedEyes_HideAllGazePositionsWithoutMovingMouth()
    {
        var layout = Layout();
        var composer = new FacialAvatarComposer(layout, Part);
        composer.Compose("Default", default, default, "Closed");
        var closed = composer.Pixels.ToArray();
        foreach (var offset in new[] { new FacialEyeOffset(-6, -4), new(-6, 4), new(6, -4), new(6, 4) })
        {
            composer.Compose("Default", offset, offset, "Closed");
            Assert.Equal(closed, composer.Pixels);
        }
        uint[] neutral = CorrectedReference();
        var part = layout.Mouths["Default"];
        var image = Part(part.Texture);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                int index = (part.Y + y) * layout.Width + part.X + x;
                if ((image.Pixels[y * image.Width + x] >> 24) != 0)
                    Assert.Equal(neutral[index], closed[index]);
            }
        composer.Compose("Default", default, default);
        Assert.Equal(neutral, composer.Pixels);
    }

    [Fact]
    public void MovingIris_IsClippedToEachPoseMaskIncludingTheRightInnerCorner()
    {
        var layout = Layout();
        const uint red = 0xFF0000FFu;
        var composer = new FacialAvatarComposer(layout, name =>
        {
            var image = Part(name);
            return name == layout.Iris.Texture
                ? new FacialAvatarImage(image.Width, image.Height, Enumerable.Repeat(red, image.Pixels.Length).ToArray())
                : image;
        });
        var limits = layout.Eyes[0];
        foreach (string pose in new[] { "Open", "Half", "Narrow", "Closed" })
            for (int dx = -limits.MaxOffsetX; dx <= limits.MaxOffsetX; dx += layout.GazeStep)
                for (int dy = -limits.MaxOffsetY; dy <= limits.MaxOffsetY; dy += layout.GazeStep)
                {
                    composer.Compose("Default", new(dx, dy), new(dx, dy), pose);
                    for (int y = 0; y < layout.Height; y++)
                        for (int x = 0; x < layout.Width; x++)
                            if (composer.Pixels[y * layout.Width + x] == red)
                                Assert.True(composer.IsInEyeOpening(0, x, y, pose) ||
                                    composer.IsInEyeOpening(1, x, y, pose));
                }
    }

    [Fact]
    public void BlinkPosesAndMaskDebug_ReuseTheCanvasAndNeverReloadSourceTextures()
    {
        var layout = Layout();
        int reads = 0;
        var composer = new FacialAvatarComposer(layout, name => { reads++; return Part(name); });
        int initial = reads;
        uint[] canvas = composer.Pixels;
        foreach (string pose in new[] { "Half", "Narrow", "Closed", "Narrow", "Half", "Open" })
        {
            composer.Compose("Default", default, default, pose, true);
            composer.Compose("Default", default, default, pose);
            Assert.Same(canvas, composer.Pixels);
        }
        Assert.Equal(initial, reads);
        Assert.Equal(CorrectedReference(), composer.Pixels);
    }

    [Fact]
    public void ExpressionCanHoldClosedEyesAndInvalidSequenceReferencesFailEarly()
    {
        var layout = Layout();
        layout.Expressions.Add("Rest", new FacialAvatarExpression { EyePose = "Closed", AllowBlink = false });
        var composer = new FacialAvatarComposer(layout, Part);
        composer.Compose("Rest", default, default);
        var closed = composer.Pixels.ToArray();
        composer.Compose("Default", default, default, "Closed");
        Assert.Equal(closed, composer.Pixels);
        layout.Blinks.Add("Broken", new FacialAvatarBlinkProfile
        { Frames = new[] { new FacialAvatarBlinkFrame { Pose = "Missing" } } });
        Assert.Throws<InvalidOperationException>(() => layout.Validate());
    }

    [Fact]
    public void BlinkArt_RemainsOnTheSameTwoPixelGridAsTheOriginalPortrait()
    {
        foreach (var pose in Layout().EyePoses.Values)
            foreach (var part in new[] { pose.Mask, pose.Eyelash })
            {
                var image = Part(part.Texture);
                Assert.Equal(0, part.X % 2); Assert.Equal(0, part.Y % 2);
                for (int y = 0; y < image.Height; y += 2)
                    for (int x = 0; x < image.Width; x += 2)
                    {
                        uint pixel = image.Pixels[y * image.Width + x];
                        Assert.Equal(pixel, image.Pixels[y * image.Width + x + 1]);
                        Assert.Equal(pixel, image.Pixels[(y + 1) * image.Width + x]);
                        Assert.Equal(pixel, image.Pixels[(y + 1) * image.Width + x + 1]);
                    }
            }
    }

    [Fact]
    public void LegacyLayoutWithoutBlinkDefinitions_KeepsItsOriginalOpenEyeRendering()
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(Layout()))!;
        json.AsObject().Remove("EyePoses"); json.AsObject().Remove("Blinks"); json.AsObject().Remove("Attention");
        var layout = JsonSerializer.Deserialize<FacialAvatarLayout>(json.ToJsonString())!;
        var composer = new FacialAvatarComposer(layout, Part);
        composer.Compose("Default", default, default);
        Assert.Equal(CorrectedReference(), composer.Pixels);
        Assert.Empty(layout.Blinks); Assert.Empty(layout.EyePoses);
        Assert.False(layout.Attention.Enabled);
    }

    [Theory]
    [InlineData("Default", "Rania_Eyebrow")]
    [InlineData("Angry", "Eyebrow_Angry")]
    [InlineData("Sad", "Eyebrow_Sad")]
    public void BlinkEyebrows_FollowLidsAndRestoreWithoutLeavingOldPixels(string expression, string texture)
    {
        var layout = Layout();
        var eyebrow = layout.Eyebrows[layout.Expressions[expression].Eyebrow];
        Assert.Equal(texture, eyebrow.Texture);
        layout.Eyebrows.Add("Blank", new FacialAvatarPart { Texture = "BlankEyebrow", X = 56, Y = 88 });
        layout.Expressions.Add("NoBrow", new FacialAvatarExpression { Eyebrow = "Blank" });
        var composer = new FacialAvatarComposer(layout, name => name == "BlankEyebrow"
            ? new FacialAvatarImage(94, 10, new uint[940]) : Part(name));
        foreach (var (pose, offset) in new[] { ("Open", 0), ("Half", 2), ("Narrow", 4),
            ("Closed", 6), ("Narrow", 4), ("Half", 2), ("Open", 0) })
        {
            if (pose != "Open") Assert.Equal(offset, layout.EyePoses[pose].EyebrowOffsetY);
            composer.Compose("NoBrow", default, default, pose);
            uint[] expected = composer.Pixels.ToArray();
            void Overlay(FacialAvatarPart part, int shift)
            {
                var image = Part(part.Texture);
                for (int y = 0; y < image.Height; y++)
                    for (int x = 0; x < image.Width; x++)
                    {
                        uint pixel = image.Pixels[y * image.Width + x];
                        if ((pixel >> 24) != 0)
                            expected[(part.Y + y + shift) * layout.Width + part.X + x] = pixel;
                    }
            }
            Overlay(eyebrow, offset);
            Overlay(layout.Foreground, 0);
            composer.Compose(expression, default, default, pose);
            Assert.Equal(expected, composer.Pixels);
        }
        composer.Compose("Default", default, default);
        Assert.Equal(CorrectedReference(), composer.Pixels);
    }

    [Fact]
    public void ReplacementEyebrows_UseTheSameRelativeBlinkMotion()
    {
        var layout = Layout();
        const uint marker = 0xFFFF00FFu;
        layout.Eyebrows.Add("Marker", new FacialAvatarPart { Texture = "Marker", X = 56, Y = 88 });
        layout.Expressions.Add("Marker", new FacialAvatarExpression { Eyebrow = "Marker" });
        var composer = new FacialAvatarComposer(layout, name => name == "Marker"
            ? new FacialAvatarImage(2, 2, Enumerable.Repeat(marker, 4).ToArray()) : Part(name));
        foreach (var (pose, offset) in new[] { ("Open", 0), ("Half", 2), ("Narrow", 4), ("Closed", 6), ("Open", 0) })
        {
            composer.Compose("Marker", default, default, pose);
            Assert.Equal(4, composer.Pixels.Count(pixel => pixel == marker));
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    Assert.Equal(marker, composer.Pixels[(88 + offset + y) * layout.Width + 56 + x]);
        }
    }

    [Fact]
    public void EyebrowOffsets_RejectBrokenPixelGridAndOutOfCanvasMovement()
    {
        var layout = Layout();
        var original = layout.EyePoses["Closed"];
        layout.EyePoses["Invalid"] = new FacialAvatarEyePose
        { Mask = original.Mask, Eyelash = original.Eyelash, EyebrowOffsetY = 1 };
        Assert.Throws<InvalidOperationException>(() => layout.Validate());
        foreach (int offset in new[] { -layout.Height, layout.Height })
        {
            layout.EyePoses["Invalid"] = new FacialAvatarEyePose
            { Mask = original.Mask, Eyelash = original.Eyelash, EyebrowOffsetY = offset };
            Assert.Throws<InvalidOperationException>(() => new FacialAvatarComposer(layout, Part));
        }
    }

    private static FacialAvatarImage ReadPng(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, reader.ReadBytes(8));
        using var compressed = new MemoryStream();
        int width = 0, height = 0;
        while (stream.Position < stream.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(reader.ReadBytes(4));
            string type = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
            byte[] data = reader.ReadBytes(length); reader.ReadUInt32();
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(0, 4));
                height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(4, 4));
                Assert.Equal(8, data[8]); Assert.Equal(6, data[9]); Assert.Equal(0, data[12]);
            }
            if (type == "IDAT") compressed.Write(data);
            if (type == "IEND") break;
        }
        compressed.Position = 0;
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        int stride = width * 4;
        var raw = new byte[(stride + 1) * height]; zlib.ReadExactly(raw);
        var rgba = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];
            for (int x = 0; x < stride; x++)
            {
                int left = x >= 4 ? rgba[y * stride + x - 4] : 0;
                int up = y > 0 ? rgba[(y - 1) * stride + x] : 0;
                int corner = y > 0 && x >= 4 ? rgba[(y - 1) * stride + x - 4] : 0;
                int value = filter switch
                {
                    0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner),
                    _ => throw new InvalidDataException("Unsupported PNG filter."),
                };
                rgba[y * stride + x] = unchecked((byte)(raw[y * (stride + 1) + x + 1] + value));
            }
        }
        var pixels = new uint[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = BinaryPrimitives.ReadUInt32LittleEndian(rgba.AsSpan(i * 4, 4));
        return new FacialAvatarImage(width, height, pixels);
    }

    private static int Paeth(int left, int up, int corner)
    {
        int p = left + up - corner;
        int a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }
}
