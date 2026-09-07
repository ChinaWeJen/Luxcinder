using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Players;

public sealed class RaniaMemoryPlayer : ModPlayer
{
    private const string SaveKey = "reconstructedRaniaMemories";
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

    public override void OnEnterWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            LuxNet.SyncMemoryPlayerToServer(Mod, _reconstructedIds);
    }

    public bool HasReconstructed(string id)
        => !string.IsNullOrWhiteSpace(id) && _reconstructedIds.Contains(id);

    public bool MarkReconstructed(string id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && _reconstructedIds.Add(id);

    internal void ReplaceReconstructed(IEnumerable<string> ids)
    {
        _reconstructedIds.Clear();
        foreach (string id in ids)
        {
            if (!string.IsNullOrWhiteSpace(id) && id.Length <= LuxNet.MaxMemoryExchangeIdLength)
                _reconstructedIds.Add(id);
        }
    }
}
