using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using SubworldLibrary;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;
using Terraria.Utilities;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyagePlayer
{
    private const string PassageWorldKey = "OlympusPassageWorld";
    private const string PassageIdKey = "OlympusPassageId";
    private const string OutboundKey = "OlympusOutboundPassageId";
    private Guid _passageWorld;
    private long _pendingPassage;
    internal long OutboundPassage { get; private set; }
    internal long RecoverablePassage => Main.ActiveWorldFileData.UniqueId == _passageWorld ? _pendingPassage : 0;

    internal void RememberPassage(long id, bool returning)
    {
        if (!returning)
        {
            _passageWorld = Main.ActiveWorldFileData.UniqueId;
            OutboundPassage = id;
        }
        _pendingPassage = id;
    }

    internal void ConfirmPassage() => _pendingPassage = 0;

    public override void SaveData(TagCompound tag)
    {
        SaveBoatRecovery(tag);
        if (_passageWorld == Guid.Empty || OutboundPassage <= 0) return;
        tag[PassageWorldKey] = _passageWorld.ToString();
        tag[PassageIdKey] = _pendingPassage;
        tag[OutboundKey] = OutboundPassage;
    }

    public override void LoadData(TagCompound tag)
    {
        LoadBoatRecovery(tag);
        if (Guid.TryParse(tag.GetString(PassageWorldKey), out _passageWorld))
        {
            _pendingPassage = tag.GetLong(PassageIdKey);
            OutboundPassage = tag.GetLong(OutboundKey);
        }
    }
}
