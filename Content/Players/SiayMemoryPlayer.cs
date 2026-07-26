using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Players;

public sealed class SiayMemoryPlayer : ModPlayer
{
    private const string SaveKey = "reconstructedSiayMemories";
    private readonly HashSet<string> _reconstructedIds = new(StringComparer.Ordinal);

    public override void SaveData(TagCompound tag)
    {
        if (_reconstructedIds.Count > 0)
            tag[SaveKey] = _reconstructedIds.OrderBy(static id => id, StringComparer.Ordinal).ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        _reconstructedIds.Clear();
        foreach (string id in tag.GetList<string>(SaveKey))
        {
            if (!string.IsNullOrWhiteSpace(id) && id.Length <= 128)
                _reconstructedIds.Add(id);
        }
    }

    public bool HasReconstructed(string id)
        => !string.IsNullOrWhiteSpace(id) && _reconstructedIds.Contains(id);

    public bool MarkReconstructed(string id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && _reconstructedIds.Add(id);
}
