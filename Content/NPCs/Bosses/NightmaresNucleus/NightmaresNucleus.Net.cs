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
        writer.Write(_staticLaserInitialized);
        writer.Write((byte)_staticLaserState);
        writer.Write(_staticLaserTimer);
        writer.Write((byte)_staticLaserMode);
        writer.Write(_twoFrontsDirectionPromptSerial);
        writer.Write(_twoFrontsDirectionPromptSign);
        writer.Write(_specialLaserActive);
        writer.Write(_directorPhaseSerial);
        writer.Write((byte)_combatPhase);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int syncId = reader.ReadInt32();
        bool wasDecayed = reader.ReadBoolean();
        _laserOutroTicks = reader.ReadInt32();
        _staticLaserInitialized = reader.ReadBoolean();
        _staticLaserState = (StaticLaserState)reader.ReadByte();
        _staticLaserTimer = reader.ReadInt32();
        _staticLaserMode = reader.ReadByte();
        _twoFrontsDirectionPromptSerial = reader.ReadInt32();
        _twoFrontsDirectionPromptSign = reader.ReadSByte();
        _specialLaserActive = reader.ReadBoolean();
        _directorPhaseSerial = reader.ReadInt32();
        _combatPhase = reader.ReadByte();
        _rangedAttackSyncId = syncId;
        _rangedAttackWasDecayed = wasDecayed;

        if (Main.netMode == NetmodeID.MultiplayerClient
            && _twoFrontsDirectionPromptSerial != _lastTwoFrontsDirectionPromptSerial)
        {
            _lastTwoFrontsDirectionPromptSerial = _twoFrontsDirectionPromptSerial;
            ShowTwoFrontsDirectionPrompt();
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && _rangedAttackSyncId != _lastRangedAttackSyncId)
        {
            _lastRangedAttackSyncId = _rangedAttackSyncId;
            if (_rangedAttackWasDecayed)
                StartPupilFullAnimation();
            else
                StartPupilSnipeAnimation();
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && _directorPhaseSerial != _lastDirectorPhaseSerial)
        {
            _lastDirectorPhaseSerial = _directorPhaseSerial;
            ShowDirectorPhaseName((NucleusPhase)_combatPhase);
            if ((NucleusPhase)_combatPhase == NucleusPhase.BeforeAwakening)
                StartFinalTransitionVisual();
        }
    }
}
