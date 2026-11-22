using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.NightmareNebula;

/// <summary>World lighting and soft cavity coverage, independent of camera and authored PNG edges.</summary>
internal sealed class NightmareEnvironmentMap
{
    internal const int Width = 200, Height = 104;
    internal Color[] Light { get; } = new Color[Width * Height];
    internal Color[] Mask { get; } = new Color[Width * Height];
    private readonly int[] _distance = new int[Width * Height];

    internal void Update(Func<int, int, Color> lighting, Func<int, int, bool> cavity, NebulaFlowField field = null)
    {
        bool hasBeamLight = field?.HasBeamLight == true;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                bool open = cavity(x, y);
                Color light = lighting(x, y);
                // RGB is tile lighting; alpha is the violet scattering strength in fog.
                light.A = open && hasBeamLight ? (byte)(field.SampleBeamLight(new Vector2(x + .5f, y + .5f)) * 255f) : (byte)0;
                Light[i] = light;
                _distance[i] = open ? Math.Min(Math.Min(x, Width - 1 - x), Math.Min(y, Height - 1 - y)) + 1 : 0;
            }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (x > 0)
                    _distance[i] = Math.Min(_distance[i], _distance[i - 1] + 1);
                if (y > 0)
                    _distance[i] = Math.Min(_distance[i], _distance[i - Width] + 1);
            }
        for (int y = Height - 1; y >= 0; y--)
            for (int x = Width - 1; x >= 0; x--)
            {
                int i = y * Width + x;
                if (x + 1 < Width)
                    _distance[i] = Math.Min(_distance[i], _distance[i + 1] + 1);
                if (y + 1 < Height)
                    _distance[i] = Math.Min(_distance[i], _distance[i + Width] + 1);
                float fade = Math.Clamp((_distance[i] - 1) / 4f, 0, 1);
                fade = fade * fade * (3 - 2 * fade);
                Mask[i] = new Color(fade, fade, fade, fade);
            }
    }
}
