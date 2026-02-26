using System.IO;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_rangedAttackSyncId);
        writer.Write(_rangedAttackWasDecayed);
        writer.Write(_laserOutroTicks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int syncId = reader.ReadInt32();
        bool wasDecayed = reader.ReadBoolean();
        _laserOutroTicks = reader.ReadInt32();
        _rangedAttackSyncId = syncId;
        _rangedAttackWasDecayed = wasDecayed;

        if (Main.netMode == NetmodeID.MultiplayerClient && _rangedAttackSyncId != _lastRangedAttackSyncId)
        {
            _lastRangedAttackSyncId = _rangedAttackSyncId;
            if (_rangedAttackWasDecayed)
                StartPupilFullAnimation();
            else
                StartPupilSnipeAnimation();
        }
    }
}
