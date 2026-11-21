using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.NightmareNebula;

/// <summary>Artist-editable asset placement. Positions and displayed sizes use arena-local tiles.</summary>
internal sealed class NightmareBackdropDefinition
{
    internal const string FilePath = "Assets/Textures/NightmareArena/Backdrop/Composition.json";
    public int Version { get; set; } = 1;
    public List<NightmareBackdropLayer> Layers { get; set; } = new();

    internal static NightmareBackdropDefinition Parse(byte[] json)
    {
        ReadOnlySpan<byte> source = json;
        if (source.Length >= 3 && source[0] == 0xEF && source[1] == 0xBB && source[2] == 0xBF) source = source[3..];
        var result = JsonSerializer.Deserialize<NightmareBackdropDefinition>(source, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        }) ?? throw new InvalidDataException("Nightmare backdrop composition is empty.");
        if (result.Version != 1 || result.Layers == null || result.Layers.Count > 64)
            throw new InvalidDataException("Nightmare backdrop requires version 1 and at most 64 layers.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (NightmareBackdropLayer layer in result.Layers)
        {
            if (layer == null || string.IsNullOrWhiteSpace(layer.Id) || !names.Add(layer.Id))
                throw new InvalidDataException("Nightmare backdrop layers require unique nonempty IDs.");
            if (!float.IsFinite(layer.X) || !float.IsFinite(layer.Y) || !float.IsFinite(layer.Width) || !float.IsFinite(layer.Height) ||
                !float.IsFinite(layer.Opacity) || layer.X < 0 || layer.Y < 0 || layer.Width <= 0 || layer.Height <= 0 ||
                layer.X + layer.Width > 200.001f || layer.Y + layer.Height > 104.001f || layer.Opacity < 0 || layer.Opacity > 1)
                throw new InvalidDataException($"Nightmare backdrop layer '{layer.Id}' has invalid bounds or opacity (arena: 200 x 104 tiles).");
            string asset = layer.Asset?.Replace('\\', '/');
            if (asset?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true)
                asset = asset[..^4];
            if (string.IsNullOrWhiteSpace(asset) || !asset.StartsWith("Assets/Textures/NightmareArena/", StringComparison.Ordinal) ||
                asset.Contains("..", StringComparison.Ordinal) || asset.Contains(':'))
                throw new InvalidDataException($"Nightmare backdrop layer '{layer.Id}' requires an asset under Assets/Textures/NightmareArena/.");
            layer.Asset = asset;
        }
        return result;
    }
}

internal sealed class NightmareBackdropLayer
{
    public string Id { get; set; }
    public string Asset { get; set; }
    public bool Enabled { get; set; } = true;
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; } = 200f;
    public float Height { get; set; } = 104f;
    public float Opacity { get; set; } = .9f;
    public bool Pulse { get; set; }

    internal Vector2 WorldOffset(bool mirrored) => new((mirrored ? 200f - X - Width : X) * 16f, Y * 16f);
    internal Vector2 DisplaySize => new(Width * 16f, Height * 16f);
}
